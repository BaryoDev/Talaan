using System.Text;
using EveryInvoice.Validation.Xdm;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Validation.Schematron;

/// <summary>A compiled ISO Schematron rule file with queryBinding xslt2. Immutable; one instance serves any number
/// of threads.</summary>
internal sealed class SchematronSchema
{
    private readonly CompiledPattern[] _patterns;
    private readonly int _globalCount;
    private readonly Func<string, XdmDocument> _loadDocument;

    internal SchematronSchema(CompiledPattern[] patterns, int globalCount, Func<string, XdmDocument> loadDocument)
    {
        _patterns = patterns;
        _globalCount = globalCount;
        _loadDocument = loadDocument;
    }

    /// <summary>Loads and compiles a rule file. Throws <see cref="XPathException"/> for anything in it that this
    /// engine does not support, so that no rule is dropped silently.</summary>
    /// <param name="href">Path of the main file, relative to whatever <paramref name="open"/> uses as root.</param>
    /// <param name="open">Opens a file by such a path; relative includes arrive resolved against the including file.</param>
    /// <param name="phase">A phase id, #ALL, or null for the default phase of the file.</param>
    public static SchematronSchema Load(string href, Func<string, Stream> open, string? phase = null) =>
        new SchematronLoader(open).Load(href, phase);

    public SchematronReport Validate(XdmDocument document) =>
        Validate(document, Env.DefaultBudget + (long)Env.BudgetPerNode * document.Root.LastDescendantOrder, null);

    internal SchematronReport Validate(XdmDocument document, long budget, DateTimeOffset? now)
    {
        var findings = new List<SchematronFinding>();
        var env = new Env(document.Root, _globalCount, budget, now) { LoadDocument = _loadDocument };
        try
        {
            // For each node order number: the last pattern in which a rule took that node, plus one.
            var takenBy = new int[document.Root.LastDescendantOrder + 1];
            var fired = new List<FiredRule>();
            for (int i = 0; i < _patterns.Length; i++)
            {
                fired.Clear();
                _patterns[i].FindRules(env, takenBy, i + 1, fired);
                foreach (FiredRule f in fired) f.Rule.Check(f.Node, env, findings);
            }
        }
        catch (XPathException e)
        {
            return new SchematronReport(findings, e.ToString()) { Steps = budget - env.Budget };
        }
        return new SchematronReport(findings, null) { Steps = budget - env.Budget };
    }
}

internal readonly struct FiredRule
{
    public readonly XdmNode Node;
    public readonly CompiledRule Rule;

    public FiredRule(XdmNode node, CompiledRule rule)
    {
        Node = node;
        Rule = rule;
    }
}

internal sealed class CompiledPattern
{
    private readonly CompiledRule[] _rules;

    public CompiledPattern(CompiledRule[] rules) => _rules = rules;

    /// <summary>Gives every node to the first rule whose context matches it and returns the pairs in document order.</summary>
    public void FindRules(Env env, int[] takenBy, int stamp, List<FiredRule> fired)
    {
        bool ordered = true;
        int last = -1;
        foreach (CompiledRule rule in _rules)
        {
            XdmValue nodes = rule.Match(env);
            for (int i = 0, n = nodes.Count; i < n; i++)
            {
                if (nodes[i] is not XdmNode node || takenBy[node.Order] == stamp) continue;
                takenBy[node.Order] = stamp;
                fired.Add(new FiredRule(node, rule));
                ordered &= node.Order > last;
                last = node.Order;
            }
        }
        if (!ordered) fired.Sort(static (a, b) => a.Node.Order.CompareTo(b.Node.Order));
    }
}

internal sealed class CompiledRule
{
    private readonly Expr _context;
    private readonly int _contextSlots;
    private readonly KeyValuePair<int, Expr>[] _variables;
    private readonly CompiledAssertion[] _assertions;
    private readonly int _slots;

    public CompiledRule(Expr context, int contextSlots, KeyValuePair<int, Expr>[] variables, CompiledAssertion[] assertions, int slots)
    {
        _context = context;
        _contextSlots = contextSlots;
        _variables = variables;
        _assertions = assertions;
        _slots = slots;
    }

    public XdmValue Match(Env env) => _context.Eval(new Context(env, env.Root, new XdmValue?[_contextSlots]));

    public void Check(XdmNode node, Env env, List<SchematronFinding> findings)
    {
        var slots = _slots == 0 ? Array.Empty<XdmValue?>() : new XdmValue?[_slots];
        var context = new Context(env, node, slots);
        Context? snapshot = _variables.Length == 0 ? null : context.Snapshot();
        foreach (KeyValuePair<int, Expr> v in _variables) slots[v.Key] = new LazyValue(v.Value, snapshot!);
        foreach (CompiledAssertion a in _assertions)
            if (a.Test.Test(context) == a.IsReport) findings.Add(a.Report(context));
    }
}

internal sealed class CompiledAssertion
{
    public readonly Expr Test;
    public readonly bool IsReport;
    private readonly string? _id, _flag, _role;
    private readonly string _test;
    private readonly Message _message;
    private readonly Message[] _diagnostics;
    private readonly Expr? _subject;

    public CompiledAssertion(bool isReport, Expr test, string testText, string? id, string? flag, string? role, Message message, Message[] diagnostics, Expr? subject)
    {
        IsReport = isReport;
        Test = test;
        _test = testText;
        _id = id;
        _flag = flag;
        _role = role;
        _message = message;
        _diagnostics = diagnostics;
        _subject = subject;
    }

    public SchematronFinding Report(Context c)
    {
        XdmNode node = _subject is null ? (XdmNode)c.Item!
            : _subject.Eval(c) is XdmNode n ? n : throw new XPathException("XPTY0004", "The subject of a rule must be one node.");
        var finding = new SchematronFinding(_id, _flag, _role, IsReport, LocationPath.Of(node), _message.Text(c), _test, node.Line > 0 ? node.Line : null);
        return _diagnostics.Length == 0 ? finding : finding with { Diagnostics = Array.ConvertAll(_diagnostics, d => d.Text(c)) };
    }
}

/// <summary>Message text with value-of and name parts.</summary>
internal sealed class Message
{
    private readonly object[] _parts;

    public Message(object[] parts) => _parts = parts;

    public string Text(Context c)
    {
        if (_parts.Length == 1 && _parts[0] is string only) return only;
        var sb = new StringBuilder();
        foreach (object part in _parts)
        {
            if (part is string s) sb.Append(s);
            else sb.Append(TextNodeExpr.Join(((Expr)part).Eval(c), " "));
        }
        return sb.ToString();
    }
}
