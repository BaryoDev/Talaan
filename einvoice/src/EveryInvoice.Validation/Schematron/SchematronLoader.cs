using System.Text;
using System.Xml;
using EveryInvoice.Validation.Xdm;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Validation.Schematron;

/// <summary>Reads a Schematron file, resolves includes, abstract patterns, abstract rules and phases, and compiles
/// what is left.</summary>
internal sealed class SchematronLoader
{
    private const int MaxIncludes = 200;

    private readonly Func<string, Stream> _open;
    private readonly Dictionary<string, XdmDocument> _files = new();
    private readonly Dictionary<XdmDocument, string> _paths = new();
    private int _includes;

    private readonly Dictionary<string, string> _namespaces = new();
    private readonly Dictionary<string, GlobalDeclaration> _globals = new();
    private readonly Dictionary<string, FunctionDeclaration> _functions = new();
    private readonly Dictionary<string, XdmNode> _diagnostics = new();
    private readonly Dictionary<string, XdmNode> _abstractRules = new();
    private int _globalCount;

    public SchematronLoader(Func<string, Stream> open) => _open = open;

    // ---- files ----

    private XdmDocument Read(string path)
    {
        if (_files.TryGetValue(path, out XdmDocument? known)) return known;
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true };
        using XmlReader reader = XmlReader.Create(_open(path), settings);
        XdmDocument document = XdmDocument.Load(reader);
        _files.Add(path, document);
        _paths.Add(document, path);
        return document;
    }

    /// <summary>Resolves a relative reference against the file it stands in.</summary>
    internal static string Combine(string basePath, string relative)
    {
        relative = relative.Replace('\\', '/');
        int slash = basePath.Replace('\\', '/').LastIndexOf('/');
        if (relative.StartsWith("/", StringComparison.Ordinal) || slash < 0 && !relative.Contains("..")) return Strip(relative);
        string folder = slash < 0 ? "" : basePath.Substring(0, slash);
        while (true)
        {
            if (relative.StartsWith("./", StringComparison.Ordinal)) { relative = relative.Substring(2); continue; }
            if (!relative.StartsWith("../", StringComparison.Ordinal) || folder.Length == 0) break;
            relative = relative.Substring(3);
            int up = folder.Replace('\\', '/').LastIndexOf('/');
            folder = up < 0 ? "" : folder.Substring(0, up);
        }
        return folder.Length == 0 && slash != 0 ? relative : folder + "/" + relative;
    }

    private static string Strip(string relative) => relative.StartsWith("./", StringComparison.Ordinal) ? relative.Substring(2) : relative;

    private XdmNode Included(XdmNode reference, string href)
    {
        if (++_includes > MaxIncludes) throw new XPathException("XTSE0165", "Too many includes; does a file include itself?");
        int hash = href.IndexOf('#');
        string path = Combine(_paths[reference.Document], hash < 0 ? href : href.Substring(0, hash));
        XdmDocument document = Read(path);
        if (hash < 0) return document.DocumentElement!;
        string id = href.Substring(hash + 1);
        foreach (XdmNode e in document.Elements)
            foreach (XdmNode a in e.Attributes)
                if (a.Name.Local == "id" && a.StringValue == id) return e;
        throw new XPathException("XTSE0165", "There is no element with id " + id + " in " + path + ".");
    }

    // ---- structure ----

    private static bool Is(XdmNode n, string name) => n.Kind == NodeKind.Element && n.Name.Local == name && n.Name.Namespace == Namespaces.Schematron;
    private static string? Attribute(XdmNode n, string name) => XsltCompiler.Attribute(n, name);

    /// <summary>Child elements with includes and extends/@href replaced by what they refer to.</summary>
    private IEnumerable<XdmNode> Children(XdmNode parent)
    {
        for (XdmNode? n = parent.FirstChild; n is not null; n = n.NextSibling)
        {
            if (n.Kind != NodeKind.Element) continue;
            if (Attribute(n, "href") is { } href && (Is(n, "include") || Is(n, "extends")))
            {
                XdmNode target = Included(n, href);
                if (Is(n, "include"))
                {
                    yield return target;
                }
                else if (target.Name.Matches(parent.Name))
                {
                    foreach (XdmNode k in Children(target)) yield return k;
                }
                continue;
            }
            yield return n;
        }
    }

    /// <summary>The children of a rule, with abstract rules written in.</summary>
    private List<XdmNode> RuleContent(XdmNode rule)
    {
        var result = new List<XdmNode>();
        AddRuleContent(rule, result, 0);
        return result;
    }

    private void AddRuleContent(XdmNode rule, List<XdmNode> result, int depth)
    {
        if (depth > 50) throw new XPathException("XTSE0010", "Abstract rules extend each other in a circle.");
        foreach (XdmNode n in Children(rule))
        {
            if (Is(n, "extends") && Attribute(n, "rule") is { } id)
            {
                if (!_abstractRules.TryGetValue(id, out XdmNode? target)) throw new XPathException("XTSE0010", "There is no abstract rule " + id + ".");
                AddRuleContent(target, result, depth + 1);
            }
            else
            {
                result.Add(n);
            }
        }
    }

    private sealed class PatternSource
    {
        public string? Id;
        public readonly List<XdmNode> Rules = new();
        public readonly List<XdmNode> Lets = new();
        /// <summary>Parameters of the abstract pattern, longest name first.</summary>
        public List<KeyValuePair<string, string>> Parameters = new();
        public StaticContext Context = null!;
    }

    public SchematronSchema Load(string href, string? phase)
    {
        XdmNode schema = Read(href).DocumentElement!;
        if (!Is(schema, "schema")) throw new XPathException("XTSE0010", href + " is not an ISO Schematron file.");
        string binding = Attribute(schema, "queryBinding") ?? "xslt";
        if (binding is not ("xslt2" or "xpath2" or "xslt3" or "xpath3" or "xpath31"))
            throw new XPathException("XTSE0010", "The query binding " + binding + " is not supported.");

        List<XdmNode> top = Children(schema).ToList();
        var lets = new List<XdmNode>();
        var functions = new List<XdmNode>();
        var abstractPatterns = new Dictionary<string, XdmNode>();
        var patterns = new List<XdmNode>();
        var phases = new Dictionary<string, XdmNode>();
        foreach (XdmNode n in top)
        {
            if (n.Name.Namespace == Namespaces.Xslt)
            {
                switch (n.Name.Local)
                {
                    case "function": functions.Add(n); break;
                    case "variable" or "param": lets.Add(n); break;
                    case "output" or "decimal-format": break;
                    default: throw new XPathException("XTSE0010", "The element " + n.QualifiedName + " in line " + n.Line + " is not supported inside a rule file.");
                }
                continue;
            }
            if (n.Name.Namespace != Namespaces.Schematron) continue;
            switch (n.Name.Local)
            {
                case "ns": _namespaces[Attribute(n, "prefix") ?? ""] = Attribute(n, "uri") ?? ""; break;
                case "let": lets.Add(n); break;
                case "phase": phases[Attribute(n, "id") ?? ""] = n; break;
                case "diagnostics": AddDiagnostics(n); break;
                case "rules":
                    foreach (XdmNode r in Children(n)) AddAbstractRule(r);
                    break;
                case "pattern":
                    if (Attribute(n, "documents") is not null) throw new XPathException("XTSE0010", "Patterns with a documents attribute are not supported.");
                    if (Attribute(n, "abstract") == "true") abstractPatterns[Attribute(n, "id") ?? ""] = n;
                    else patterns.Add(n);
                    break;
            }
        }

        phase ??= Attribute(schema, "defaultPhase") ?? "#ALL";
        if (phase == "#DEFAULT") phase = Attribute(schema, "defaultPhase") ?? "#ALL";
        HashSet<string>? active = null;
        if (phase != "#ALL")
        {
            if (!phases.TryGetValue(phase, out XdmNode? p)) throw new XPathException("XTSE0010", "There is no phase " + phase + ".");
            active = new HashSet<string>();
            foreach (XdmNode n in Children(p))
            {
                if (Is(n, "active")) active.Add(Attribute(n, "pattern") ?? "");
                else if (Is(n, "let")) lets.Add(n);
            }
        }

        var sources = new List<PatternSource>();
        foreach (XdmNode n in patterns)
        {
            var source = new PatternSource { Id = Attribute(n, "id") };
            if (active is not null && (source.Id is null || !active.Contains(source.Id))) continue;
            XdmNode content = n;
            if (Attribute(n, "is-a") is { } isA)
            {
                if (!abstractPatterns.TryGetValue(isA, out XdmNode? target)) throw new XPathException("XTSE0010", "There is no abstract pattern " + isA + ".");
                content = target;
                foreach (XdmNode k in Children(n))
                    if (Is(k, "param")) source.Parameters.Add(new("$" + Attribute(k, "name"), Attribute(k, "value") ?? ""));
                source.Parameters = source.Parameters.OrderByDescending(static p => p.Key.Length).ToList();
            }
            foreach (XdmNode k in Children(content))
            {
                if (Is(k, "rule") && Attribute(k, "abstract") == "true") AddAbstractRule(k);
                else if (Is(k, "rule")) source.Rules.Add(k);
                else if (Is(k, "let")) source.Lets.Add(k);
                else if (Is(k, "diagnostics")) AddDiagnostics(k);
            }
            sources.Add(source);
        }

        Func<string, string?> prefixes = p => _namespaces.TryGetValue(p, out string? uri) ? uri : p.Length == 0 ? "" : null;
        var pending = new List<Action>();

        foreach (XdmNode n in lets) DeclareGlobal(n, null, pending, new StaticContext(prefixes, _globals, _functions));
        foreach (PatternSource s in sources)
        {
            // Pattern variables are global in the official compilers, so other patterns can see them; the pattern
            // itself sees its own first.
            Dictionary<string, GlobalDeclaration> own = s.Lets.Count == 0 ? _globals : new Dictionary<string, GlobalDeclaration>();
            s.Context = new StaticContext(prefixes, own, _functions);
            foreach (XdmNode n in s.Lets) own[XsltCompiler.VariableKey(n, s.Context)] = DeclareGlobal(n, s, pending, s.Context);
        }
        foreach (PatternSource s in sources)
        {
            if (s.Lets.Count == 0) continue;
            Dictionary<string, GlobalDeclaration> own = s.Context.Globals;
            foreach (KeyValuePair<string, GlobalDeclaration> g in _globals)
                if (!own.ContainsKey(g.Key)) own.Add(g.Key, g.Value);
        }
        foreach (XdmNode n in functions) DeclareFunction(n, prefixes, pending);
        foreach (Action compile in pending) compile();

        var compiled = new List<CompiledPattern>();
        foreach (PatternSource s in sources)
        {
            var rules = new CompiledRule[s.Rules.Count];
            for (int i = 0; i < rules.Length; i++) rules[i] = CompileRule(s.Rules[i], s);
            if (rules.Length != 0) compiled.Add(new CompiledPattern(rules));
        }
        return new SchematronSchema(compiled.ToArray(), _globalCount, uri => ReadData(href, uri));
    }

    private XdmDocument ReadData(string href, string uri)
    {
        lock (_files)
        {
            try
            {
                return Read(Combine(href, uri));
            }
            catch (Exception e) when (e is IOException or XmlException or UnauthorizedAccessException)
            {
                throw new XPathException("FODC0002", "The document " + Casting.Shorten(uri) + " is not available: " + e.Message);
            }
        }
    }

    private void AddAbstractRule(XdmNode n)
    {
        if (Is(n, "rule") && Attribute(n, "id") is { } id) _abstractRules[id] = n;
    }

    private void AddDiagnostics(XdmNode n)
    {
        foreach (XdmNode d in Children(n))
            if (Is(d, "diagnostic") && Attribute(d, "id") is { } id) _diagnostics[id] = d;
    }

    // ---- compilation ----


    private static string Substitute(string s, PatternSource? pattern)
    {
        if (pattern is null || s.IndexOf('$') < 0) return s;
        // One after the other, longest name first: a value may itself mention a shorter parameter.
        foreach (KeyValuePair<string, string> p in pattern.Parameters) s = s.Replace(p.Key, p.Value);
        return s;
    }

    private static T At<T>(XdmNode n, Func<T> compile)
    {
        try
        {
            return compile();
        }
        catch (XPathException e)
        {
            throw new XPathException(e.Code, e.Message + " (" + n.QualifiedName + (Attribute(n, "id") is { } id ? " " + id : "") + ", line " + n.Line + ")");
        }
    }

    private GlobalDeclaration DeclareGlobal(XdmNode n, PatternSource? pattern, List<Action> pending, StaticContext context)
    {
        string key = XsltCompiler.VariableKey(n, context);
        var declaration = new GlobalDeclaration(_globalCount++, key);
        if (pattern is null) _globals[key] = declaration;
        else if (!_globals.ContainsKey(key)) _globals.Add(key, declaration);
        pending.Add(() => At(n, () =>
        {
            StaticContext scope = context.NewScope();
            declaration.Value = VariableValue(n, pattern, scope);
            declaration.SlotCount = scope.SlotCount;
            return 0;
        }));
        return declaration;
    }

    private static Expr VariableValue(XdmNode n, PatternSource? pattern, StaticContext context)
    {
        if (!Is(n, "let")) return XsltCompiler.VariableValue(n, context);
        if (Attribute(n, "value") is not { } value) return XsltCompiler.VariableValue(n, context, "value");
        Expr e = Parser.Parse(Substitute(value, pattern), context);
        return Attribute(n, "as") is { } type
            ? new ConvertExpr(e, Parser.ParseSequenceType(type, context), "variable $" + Attribute(n, "name"))
            : e;
    }

    private void DeclareFunction(XdmNode n, Func<string, string?> prefixes, List<Action> pending)
    {
        // The official compilers put every sch:ns on the stylesheet, where declarations on the function hide them.
        // An unprefixed name in an expression has no namespace, whatever xmlns says.
        StaticContext scope = new(p => p.Length == 0 ? "" : n.LookupNamespace(p) ?? prefixes(p), _globals, _functions);
        At(n, () =>
        {
            string qualified = Casting.Trim(Attribute(n, "name") ?? "");
            if (qualified.IndexOf(':') < 0) throw new XPathException("XTSE0740", "A function name needs a prefix.");
            XName name = XsltCompiler.Name(qualified, scope);
            var types = new List<SequenceType>();
            for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
            {
                if (k.Kind != NodeKind.Element || k.Name.Local != "param" || k.Name.Namespace != Namespaces.Xslt) continue;
                SequenceType type = Attribute(k, "as") is { } t ? Parser.ParseSequenceType(t, scope) : SequenceType.AnyItems;
                types.Add(type);
                scope.DeclareLocal(XsltCompiler.VariableKey(k, scope), type.Atomic?.StaticNumber ?? StaticNumber.Unknown, !type.AllowsMany);
            }
            SequenceType result = Attribute(n, "as") is { } r ? Parser.ParseSequenceType(r, scope) : SequenceType.AnyItems;
            var f = new FunctionDeclaration(name, types.ToArray(), result);
            _functions[StaticContext.FunctionKey(name, types.Count)] = f;
            pending.Add(() => At(n, () =>
            {
                f.Body = XsltCompiler.Body(n, scope);
                f.SlotCount = scope.SlotCount;
                return 0;
            }));
            return 0;
        });
    }

    private CompiledRule CompileRule(XdmNode rule, PatternSource pattern)
    {
        string context = Attribute(rule, "context") ?? throw new XPathException("XTSE0010", "The rule in line " + rule.Line + " has no context.");
        StaticContext contextScope = pattern.Context.NewScope();
        Expr match = At(rule, () => Parser.ParsePattern(Substitute(context, pattern), contextScope));

        StaticContext scope = pattern.Context.NewScope();
        var variables = new List<KeyValuePair<int, Expr>>();
        var assertions = new List<CompiledAssertion>();
        List<XdmNode> content = RuleContent(rule);
        foreach (XdmNode n in content)
        {
            if (!(Is(n, "let") || (n.Name.Namespace == Namespaces.Xslt && n.Name.Local == "variable"))) continue;
            Expr value = At(n, () => VariableValue(n, pattern, scope));
            variables.Add(new(scope.DeclareLocal(XsltCompiler.VariableKey(n, scope), value.Number, value.AtMostOne), value));
        }
        string? ruleSubject = Attribute(rule, "subject");
        foreach (XdmNode n in content)
        {
            bool report = Is(n, "report");
            if (!report && !Is(n, "assert")) continue;
            assertions.Add(At(n, () =>
            {
                string test = Substitute(Attribute(n, "test") ?? throw new XPathException("XTSE0010", "The test is missing."), pattern);
                string? subject = Attribute(n, "subject") ?? ruleSubject;
                var diagnostics = new List<Message>();
                if (Attribute(n, "diagnostics") is { } ids)
                    foreach (string id in Casting.NormalizeSpace(ids).Split(' '))
                        if (_diagnostics.TryGetValue(id, out XdmNode? d)) diagnostics.Add(CompileMessage(d, pattern, scope));
                return new CompiledAssertion(report, Parser.Parse(test, scope), test,
                    Attribute(n, "id"), Attribute(n, "flag"), Attribute(n, "role"),
                    CompileMessage(n, pattern, scope), diagnostics.ToArray(),
                    subject is null ? null : Parser.Parse(subject, scope));
            }));
        }
        return new CompiledRule(match, contextScope.SlotCount, variables.ToArray(), assertions.ToArray(), scope.SlotCount);
    }

    private static Message CompileMessage(XdmNode n, PatternSource pattern, StaticContext scope)
    {
        var parts = new List<object>();
        var text = new StringBuilder();
        AddMessage(n, pattern, scope, parts, text);
        if (parts.Count == 0) parts.Add("");
        return new Message(parts.ToArray());
    }

    private static void AddMessage(XdmNode parent, PatternSource pattern, StaticContext scope, List<object> parts, StringBuilder text)
    {
        for (XdmNode? n = parent.FirstChild; n is not null; n = n.NextSibling)
        {
            if (n.Kind == NodeKind.Text) { text.Append(n.StringValue); continue; }
            if (n.Kind != NodeKind.Element) continue;
            AddText(parts, text);
            Expr? value = null;
            if (n.Name.Local == "value-of") value = Parser.Parse(Substitute(Attribute(n, "select") ?? "()", pattern), scope);
            else if (Is(n, "name")) value = Parser.Parse(Attribute(n, "path") is { } path ? Substitute(path, pattern) : "name()", scope);
            if (value is null)
            {
                AddMessage(n, pattern, scope, parts, text);
                continue;
            }
            parts.Add(value);
        }
        AddText(parts, text);
    }

    // The official files pass through XSLT, which drops text of white space only between two tags.
    private static void AddText(List<object> parts, StringBuilder text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is ' ' or '\t' or '\r' or '\n') continue;
            parts.Add(text.ToString());
            break;
        }
        text.Clear();
    }
}
