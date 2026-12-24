using System.Globalization;
using System.Numerics;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>Recursive-descent parser that compiles XPath 2.0 (and the plain 3.x operators ||, !, => and let, which
/// Saxon accepts in the same files) straight into <see cref="Expr"/> trees.</summary>
internal sealed class Parser
{
    private const int MaxNesting = 400;

    private readonly string _source;
    private readonly List<Token> _tokens;
    private readonly StaticContext _context;
    private int _i;
    private int _depth;
    // Whether position() or last() occurred in the predicate being read.
    private bool _usesPosition;
    /// <summary>Whether the expression read a local variable or current() since this was last cleared.</summary>
    private bool _usesLocals;
    // At the start of a match pattern, where a relative path may match at any depth.
    private bool _patternStart;

    private Parser(string source, StaticContext context)
    {
        _source = source;
        _context = context;
        _tokens = new Lexer(source).ReadAll();
    }

    public static Expr Parse(string source, StaticContext context)
    {
        var p = new Parser(source, context);
        Expr e = p.ParseExpr();
        p.ExpectEnd();
        return e;
    }

    /// <summary>Compiles an XSLT match pattern into an expression that, evaluated at the document node, returns
    /// every matching node. By definition a node matches a pattern when it is in that set.</summary>
    public static Expr ParsePattern(string source, StaticContext context)
    {
        var p = new Parser(source, context) { _patternStart = true };
        Expr e = p.ParseUnion();
        p.ExpectEnd();
        MarkErrorsAsNoMatch(e);
        return e;
    }

    public static SequenceType ParseSequenceType(string source, StaticContext context)
    {
        var p = new Parser(source, context);
        SequenceType t = p.ReadSequenceType();
        p.ExpectEnd();
        return t;
    }

    private static void MarkErrorsAsNoMatch(Expr e)
    {
        switch (e)
        {
            case PathExpr path:
                MarkErrorsAsNoMatch(path.Left);
                MarkErrorsAsNoMatch(path.Right);
                break;
            case SetExpr set:
                foreach (Expr o in set.Operands) MarkErrorsAsNoMatch(o);
                break;
            case StepExpr step:
                foreach (Predicate p in step.Predicates) p.ErrorIsFalse = true;
                break;
            case FilterExpr filter:
                MarkErrorsAsNoMatch(filter.Base);
                filter.Predicate.ErrorIsFalse = true;
                break;
        }
    }

    // ---- tokens ----

    private Token Peek => _tokens[_i];
    private Token PeekAt(int offset) => _i + offset < _tokens.Count ? _tokens[_i + offset] : _tokens[_tokens.Count - 1];

    private bool IsSymbol(string s) => Peek.Kind == TokenKind.Symbol && Peek.Text == s;
    private bool IsSymbolAt(int offset, string s) => PeekAt(offset) is { Kind: TokenKind.Symbol } t && t.Text == s;
    private bool IsWord(string s) => IsWordAt(0, s);
    private bool IsWordAt(int offset, string s) => PeekAt(offset) is { Kind: TokenKind.Name, Prefix: null, Uri: null } t && t.Text == s;

    private bool Accept(string symbol)
    {
        if (!IsSymbol(symbol)) return false;
        _i++;
        return true;
    }

    private bool AcceptWord(string word)
    {
        if (!IsWord(word)) return false;
        _i++;
        return true;
    }

    private void Expect(string symbol)
    {
        if (!Accept(symbol)) throw Error("Expected " + symbol);
    }

    private void ExpectWord(string word)
    {
        if (!AcceptWord(word)) throw Error("Expected \"" + word + "\"");
    }

    private void ExpectEnd()
    {
        if (Peek.Kind != TokenKind.End) throw Error("Unexpected \"" + Peek.Text + "\"");
    }

    private XPathException Error(string why) =>
        new("XPST0003", why + " at position " + (Peek.Position + 1) + " of: " + _source.Trim());

    // ---- expressions ----

    private Expr ParseExpr()
    {
        Expr first = ParseSingle();
        if (!IsSymbol(",")) return first;
        var items = new List<Expr> { first };
        while (Accept(",")) items.Add(ParseSingle());
        return Fold(new SequenceExpr(items.ToArray()), items);
    }

    // A list of literals becomes one literal.
    private static Expr Fold(SequenceExpr e, List<Expr> items)
    {
        var all = new SequenceBuilder();
        foreach (Expr i in items)
        {
            if (i is not Literal l) return e;
            all.AddRange(l.Value);
        }
        return new Literal(all.ToValue());
    }

    private Expr ParseSingle()
    {
        if (++_depth > MaxNesting) throw Error("The expression is nested too deeply");
        Env.EnsureStack();
        Expr e = ParseSingleCore();
        _depth--;
        return e;
    }

    private Expr ParseSingleCore()
    {
        if (Peek.Kind == TokenKind.Name && Peek.Prefix is null)
        {
            if (PeekAt(1).Kind == TokenKind.Variable)
            {
                switch (Peek.Text)
                {
                    case "for": _i++; return ParseFor();
                    case "let": _i++; return ParseLet();
                    case "some": _i++; return ParseQuantified(false);
                    case "every": _i++; return ParseQuantified(true);
                }
            }
            if (IsWord("if") && IsSymbolAt(1, "("))
            {
                _i += 2;
                Expr condition = ParseExpr();
                Expect(")");
                ExpectWord("then");
                Expr then = ParseSingle();
                ExpectWord("else");
                return new IfExpr(condition, then, ParseSingle());
            }
        }
        return ParseOr();
    }

    private string VariableName()
    {
        Token t = Peek;
        if (t.Kind != TokenKind.Variable) throw Error("Expected a variable");
        _i++;
        return VariableKey(t).ToString();
    }

    private XName VariableKey(Token t) => new(t.Uri ?? (t.Prefix is null ? "" : _context.ResolvePrefix(t.Prefix)), t.Text);

    private Expr ParseFor()
    {
        string name = VariableName();
        ExpectWord("in");
        Expr input = ParseSingle();
        int mark = _context.LocalMark;
        int slot = _context.DeclareLocal(name, input.Number, true);
        Expr body;
        if (Accept(","))
        {
            body = ParseFor();
        }
        else
        {
            ExpectWord("return");
            body = ParseSingle();
        }
        _context.ReleaseLocals(mark);
        return new ForExpr(slot, input, body);
    }

    private Expr ParseLet()
    {
        string name = VariableName();
        Expect(":=");
        Expr value = ParseSingle();
        int mark = _context.LocalMark;
        int slot = _context.DeclareLocal(name, value.Number, value.AtMostOne);
        Expr body;
        if (Accept(","))
        {
            body = ParseLet();
        }
        else
        {
            ExpectWord("return");
            body = ParseSingle();
        }
        _context.ReleaseLocals(mark);
        return new LetExpr(slot, value, body);
    }

    private Expr ParseQuantified(bool every)
    {
        string name = VariableName();
        ExpectWord("in");
        Expr input = ParseSingle();
        int mark = _context.LocalMark;
        int slot = _context.DeclareLocal(name, input.Number, true);
        Expr condition;
        if (Accept(","))
        {
            condition = ParseQuantified(every);
        }
        else
        {
            ExpectWord("satisfies");
            condition = ParseSingle();
        }
        _context.ReleaseLocals(mark);
        return new QuantifiedExpr(slot, input, condition, every);
    }

    private Expr ParseOr()
    {
        Expr first = ParseAnd();
        if (!IsWord("or")) return first;
        var all = new List<Expr> { first };
        while (AcceptWord("or")) all.Add(ParseAnd());
        return new OrExpr(all.ToArray());
    }

    private Expr ParseAnd()
    {
        Expr first = ParseComparison();
        if (!IsWord("and")) return first;
        var all = new List<Expr> { first };
        while (AcceptWord("and")) all.Add(ParseComparison());
        return new AndExpr(all.ToArray());
    }

    private Expr ParseComparison()
    {
        Expr left = ParseConcat();
        Token t = Peek;
        if (t.Kind == TokenKind.Symbol)
        {
            CompareOp? general = t.Text switch
            {
                "=" => CompareOp.Eq,
                "!=" => CompareOp.Ne,
                "<" => CompareOp.Lt,
                "<=" => CompareOp.Le,
                ">" => CompareOp.Gt,
                ">=" => CompareOp.Ge,
                _ => null,
            };
            if (general is { } op)
            {
                _i++;
                return new GeneralComparison(left, ParseConcat(), op);
            }
            if (t.Text is "<<" or ">>")
            {
                _i++;
                return new NodeComparison(left, ParseConcat(), t.Text == "<<" ? NodeCompareOp.Precedes : NodeCompareOp.Follows);
            }
        }
        else if (t.Kind == TokenKind.Name && t.Prefix is null && t.Uri is null)
        {
            CompareOp? value = t.Text switch
            {
                "eq" => CompareOp.Eq,
                "ne" => CompareOp.Ne,
                "lt" => CompareOp.Lt,
                "le" => CompareOp.Le,
                "gt" => CompareOp.Gt,
                "ge" => CompareOp.Ge,
                _ => null,
            };
            if (value is { } op)
            {
                _i++;
                return new ValueComparison(left, ParseConcat(), op);
            }
            if (t.Text == "is")
            {
                _i++;
                return new NodeComparison(left, ParseConcat(), NodeCompareOp.Is);
            }
        }
        return left;
    }

    private Expr ParseConcat()
    {
        Expr left = ParseRange();
        while (Accept("||")) left = new ConcatExpr(left, ParseRange());
        return left;
    }

    private Expr ParseRange()
    {
        Expr left = ParseAdditive();
        return AcceptWord("to") ? new RangeExpr(left, ParseAdditive()) : left;
    }

    private Expr ParseAdditive()
    {
        Expr left = ParseMultiplicative();
        while (true)
        {
            if (Accept("+")) left = new ArithmeticExpr(left, ParseMultiplicative(), ArithmeticOp.Add);
            else if (Accept("-")) left = new ArithmeticExpr(left, ParseMultiplicative(), ArithmeticOp.Subtract);
            else return left;
        }
    }

    private Expr ParseMultiplicative()
    {
        Expr left = ParseUnion();
        while (true)
        {
            if (Accept("*")) left = new ArithmeticExpr(left, ParseUnion(), ArithmeticOp.Multiply);
            else if (AcceptWord("div")) left = new ArithmeticExpr(left, ParseUnion(), ArithmeticOp.Divide);
            else if (AcceptWord("idiv")) left = new ArithmeticExpr(left, ParseUnion(), ArithmeticOp.IntegerDivide);
            else if (AcceptWord("mod")) left = new ArithmeticExpr(left, ParseUnion(), ArithmeticOp.Modulo);
            else return left;
        }
    }

    private Expr ParseUnion()
    {
        bool pattern = _patternStart;
        Expr first = ParseIntersect();
        if (!IsSymbol("|") && !IsWord("union")) return first;
        var all = new List<Expr> { first };
        while (Accept("|") || AcceptWord("union"))
        {
            _patternStart = pattern;
            all.Add(ParseIntersect());
        }
        return new SetExpr(all.ToArray(), SetOp.Union);
    }

    private Expr ParseIntersect()
    {
        bool pattern = _patternStart;
        Expr left = ParseInstanceOf();
        while (true)
        {
            SetOp op;
            if (AcceptWord("intersect")) op = SetOp.Intersect;
            else if (AcceptWord("except")) op = SetOp.Except;
            else return left;
            _patternStart = pattern;
            left = new SetExpr(new[] { left, ParseInstanceOf() }, op);
        }
    }

    private Expr ParseInstanceOf()
    {
        Expr e = ParseTreat();
        if (!IsWord("instance") || !IsWordAt(1, "of")) return e;
        _i += 2;
        return new InstanceOfExpr(e, ReadSequenceType());
    }

    private Expr ParseTreat()
    {
        Expr e = ParseCastable();
        if (!IsWord("treat") || !IsWordAt(1, "as")) return e;
        _i += 2;
        return new TreatExpr(e, ReadSequenceType());
    }

    private Expr ParseCastable()
    {
        Expr e = ParseCast();
        if (!IsWord("castable") || !IsWordAt(1, "as")) return e;
        _i += 2;
        AtomicType type = ReadSingleType(out bool optional);
        return new CastableExpr(e, type, optional, _context.Prefixes);
    }

    private Expr ParseCast()
    {
        Expr e = ParseArrow();
        if (!IsWord("cast") || !IsWordAt(1, "as")) return e;
        _i += 2;
        AtomicType type = ReadSingleType(out bool optional);
        return new CastExpr(e, type, optional, _context.Prefixes);
    }

    private Expr ParseArrow()
    {
        Expr e = ParseUnary();
        while (Accept("=>"))
        {
            Token t = Peek;
            if (t.Kind != TokenKind.Name) throw Error("Expected a function name");
            _i++;
            Expect("(");
            e = Call(t, ReadArguments(e));
        }
        return e;
    }

    private Expr ParseUnary()
    {
        bool any = false, negate = false;
        while (true)
        {
            if (Accept("-")) negate = !negate;
            else if (!Accept("+")) break;
            any = true;
        }
        Expr e = ParseSimpleMap();
        if (!any) return e;
        if (e is Literal { Value: NumericItem n }) return negate ? new Literal(Arithmetic.Negate(n)) : e;
        return new UnaryExpr(e, negate);
    }

    private Expr ParseSimpleMap()
    {
        Expr e = ParsePath();
        while (Accept("!")) e = new SimpleMapExpr(e, ParsePath());
        return e;
    }

    // ---- paths ----

    private static readonly NodeTest AnyElement = new(NodeTestKind.Element);
    private static readonly Predicate[] NoPredicates = Array.Empty<Predicate>();

    private bool StartsStep()
    {
        Token t = Peek;
        return t.Kind switch
        {
            TokenKind.End => false,
            TokenKind.Symbol => t.Text is "*" or "@" or "." or ".." or "(",
            _ => true,
        };
    }

    private Expr ParsePath()
    {
        bool pattern = _patternStart, absolute = !pattern && Peek.Kind == TokenKind.Symbol && Peek.Text is "/" or "//";
        if (!absolute) return ParseSteps(pattern);
        bool outer = _usesLocals;
        _usesLocals = false;
        Expr path = ParseSteps(false);
        if (!_usesLocals && path is PathExpr) path = new AbsolutePathExpr(path);
        _usesLocals |= outer;
        return path;
    }

    private Expr ParseSteps(bool pattern)
    {
        _patternStart = false;
        Expr left;
        if (Accept("/"))
        {
            left = new RootExpr();
            if (!StartsStep()) return left;
            left = new PathExpr(left, ParseStep(false));
        }
        else if (Accept("//"))
        {
            left = Descend(new RootExpr(), ParseStep(false));
        }
        else
        {
            Token first = Peek;
            left = ParseStep(pattern);
            // $v, (...) and function calls say themselves where they start; a relative step may match anywhere.
            if (pattern && left is StepExpr && !(first.Kind == TokenKind.Symbol && first.Text == "(")) left = Descend(new RootExpr(), left);
        }
        while (true)
        {
            if (Accept("/")) left = new PathExpr(left, ParseStep(false));
            else if (Accept("//")) left = Descend(left, ParseStep(false));
            else return left;
        }
    }

    // left//step. When positions do not matter, the two axis steps become one, which can use the name index.
    private static Expr Descend(Expr left, Expr step)
    {
        if (step is StepExpr { Axis: Axis.Child, HasOnlyPlainPredicates: true } s)
            return new PathExpr(left, new StepExpr(Axis.Descendant, s.NodeTest, s.Predicates));
        // Only elements have attributes.
        NodeTest test = step is StepExpr { Axis: Axis.Attribute } ? AnyElement : NodeTest.AnyNode;
        return new PathExpr(new PathExpr(left, new StepExpr(Axis.DescendantOrSelf, test, NoPredicates)), step);
    }

    private Expr ParseStep(bool patternStart)
    {
        Token t = Peek;
        if (t.Kind == TokenKind.Symbol)
        {
            switch (t.Text)
            {
                case "@":
                    _i++;
                    return AxisStep(Axis.Attribute);
                case "..":
                    _i++;
                    return new StepExpr(Axis.Parent, NodeTest.AnyNode, ReadPredicates());
                case "*":
                    return AxisStep(Axis.Child);
            }
        }
        else if (t.Kind == TokenKind.Name)
        {
            if (IsSymbolAt(1, "::"))
            {
                if (t.Prefix is not null) throw Error("Bad axis name");
                Axis axis = t.Text switch
                {
                    "child" => Axis.Child,
                    "descendant" => Axis.Descendant,
                    "attribute" => Axis.Attribute,
                    "self" => Axis.Self,
                    "descendant-or-self" => Axis.DescendantOrSelf,
                    "following-sibling" => Axis.FollowingSibling,
                    "following" => Axis.Following,
                    "namespace" => Axis.Namespace,
                    "parent" => Axis.Parent,
                    "ancestor" => Axis.Ancestor,
                    "preceding-sibling" => Axis.PrecedingSibling,
                    "preceding" => Axis.Preceding,
                    "ancestor-or-self" => Axis.AncestorOrSelf,
                    _ => throw Error("Unknown axis " + t.Text),
                };
                _i += 2;
                return AxisStep(axis);
            }
            if (!IsSymbolAt(1, "(")) return AxisStep(Axis.Child);
            if (t.Prefix is null && t.Uri is null && IsKindTest(t.Text))
                return AxisStep(t.Text == "attribute" ? Axis.Attribute : Axis.Child);
        }
        Expr e = ParsePrimary(patternStart);
        while (IsSymbol("[")) e = new FilterExpr(e, ReadPredicate());
        return e;
    }

    private static bool IsKindTest(string name) => name is "node" or "text" or "comment" or "processing-instruction"
        or "element" or "attribute" or "document-node" or "namespace-node" or "schema-element" or "schema-attribute";

    private Expr AxisStep(Axis axis) => new StepExpr(axis, ReadNodeTest(axis), ReadPredicates());

    private NodeTest ReadNodeTest(Axis axis)
    {
        NodeTestKind principal = axis switch
        {
            Axis.Attribute => NodeTestKind.Attribute,
            Axis.Namespace => NodeTestKind.Namespace,
            _ => NodeTestKind.Element,
        };
        if (Accept("*")) return principal == NodeTestKind.Element ? AnyElement : new NodeTest(principal);
        Token t = Peek;
        if (t.Kind != TokenKind.Name) throw Error("Expected a node test");
        if (t.Prefix is null && t.Uri is null && IsSymbolAt(1, "(") && IsKindTest(t.Text)) return ReadKindTest();
        _i++;
        return NameTest(t, principal);
    }

    private NodeTest NameTest(Token t, NodeTestKind kind)
    {
        if (t.Prefix == "*") return new NodeTest(kind, anyNamespaceLocal: t.Text);
        string ns = t.Uri ?? (t.Prefix is null ? "" : _context.ResolvePrefix(t.Prefix));
        return t.Text == "*" ? new NodeTest(kind, anyLocalNamespace: ns) : new NodeTest(kind, new XName(ns, t.Text));
    }

    private NodeTest ReadKindTest()
    {
        string kind = Peek.Text;
        _i += 2;
        NodeTest result;
        switch (kind)
        {
            case "node": result = NodeTest.AnyNode; break;
            case "text": result = new NodeTest(NodeTestKind.Text); break;
            case "comment": result = new NodeTest(NodeTestKind.Comment); break;
            case "namespace-node": result = new NodeTest(NodeTestKind.Namespace); break;
            case "processing-instruction":
                if (Peek.Kind is TokenKind.Name or TokenKind.String)
                {
                    result = new NodeTest(NodeTestKind.ProcessingInstruction, new XName("", Casting.NormalizeSpace(Peek.Text)));
                    _i++;
                }
                else
                {
                    result = new NodeTest(NodeTestKind.ProcessingInstruction);
                }
                break;
            case "element":
            case "attribute":
            {
                NodeTestKind k = kind == "element" ? NodeTestKind.Element : NodeTestKind.Attribute;
                result = new NodeTest(k);
                if (IsSymbol(")")) break;
                if (!Accept("*"))
                {
                    Token name = Peek;
                    if (name.Kind != TokenKind.Name) throw Error("Expected a name");
                    _i++;
                    result = NameTest(name, k);
                }
                // Without a schema every element is xs:untyped, so a type adds nothing.
                if (Accept(",")) { _i++; Accept("?"); }
                break;
            }
            case "document-node":
                result = new NodeTest(NodeTestKind.Document, documentElement: IsWord("element") && IsSymbolAt(1, "(") ? ReadKindTest() : null);
                break;
            default:
                throw new XPathException("XPST0008", kind + "() needs a schema, which is not supported.");
        }
        Expect(")");
        return result;
    }

    private Predicate[] ReadPredicates()
    {
        if (!IsSymbol("[")) return NoPredicates;
        var list = new List<Predicate>();
        while (IsSymbol("[")) list.Add(ReadPredicate());
        return list.ToArray();
    }

    private Predicate ReadPredicate()
    {
        Expect("[");
        bool outer = _usesPosition;
        _usesPosition = false;
        Expr condition = ParseExpr();
        Expect("]");
        var p = new Predicate(condition, _usesPosition);
        _usesPosition = outer;
        return p;
    }

    private Expr ParsePrimary(bool patternStart)
    {
        Token t = Peek;
        switch (t.Kind)
        {
            case TokenKind.String:
                _i++;
                return new Literal(new StringItem(t.Text));
            case TokenKind.Integer:
                _i++;
                return new Literal(IntegerItem.Of(BigInteger.Parse(t.Text, NumberStyles.None, CultureInfo.InvariantCulture)));
            case TokenKind.Decimal:
                _i++;
                BigDecimal.TryParse(t.Text, out BigDecimal d);
                return new Literal(new DecimalItem(d));
            case TokenKind.Double:
                _i++;
                return new Literal(new DoubleItem(NumberFormat.ParseDouble(t.Text)));
            case TokenKind.Variable:
                _i++;
                Expr variable = _context.Variable(VariableKey(t));
                _usesLocals |= variable is LocalVariable;
                return variable;
            case TokenKind.Symbol when t.Text == ".":
                _i++;
                return new ContextItemExpr();
            case TokenKind.Symbol when t.Text == "(":
            {
                _i++;
                if (Accept(")")) return new Literal(XdmValue.Empty);
                _patternStart = patternStart;
                Expr e = patternStart ? ParseUnion() : ParseExpr();
                _patternStart = false;
                Expect(")");
                return e;
            }
            case TokenKind.Name when IsSymbolAt(1, "("):
                _i += 2;
                return Call(t, ReadArguments(null));
        }
        throw Error(t.Kind == TokenKind.End ? "The expression ends too early" : "Unexpected \"" + t.Text + "\"");
    }

    // After "(".
    private Expr[] ReadArguments(Expr? first)
    {
        var args = new List<Expr>();
        if (first is not null) args.Add(first);
        if (Accept(")")) return args.ToArray();
        do args.Add(ParseSingle()); while (Accept(","));
        Expect(")");
        return args.ToArray();
    }

    private Expr Call(Token t, Expr[] args)
    {
        if (t.Prefix == "*" || t.Text == "*") throw Error("Bad function name");
        string ns = t.Uri ?? (t.Prefix is null ? Namespaces.Functions : _context.ResolvePrefix(t.Prefix));
        if (ns == Namespaces.Functions && t.Text is "position" or "last") _usesPosition = true;
        if (ns == Namespaces.Functions && t.Text == "current") _usesLocals = true;
        return _context.Call(new XName(ns, t.Text), args);
    }

    // ---- types ----

    private AtomicType ReadAtomicType()
    {
        Token t = Peek;
        if (t.Kind != TokenKind.Name) throw Error("Expected a type");
        string ns = t.Uri ?? (t.Prefix is null ? "" : _context.ResolvePrefix(t.Prefix));
        if (ns != Namespaces.Schema || !AtomicType.TryGet(t.Text, out AtomicType? type))
            throw new XPathException("XPST0051", "Unknown type " + (t.Prefix is null ? "" : t.Prefix + ":") + t.Text + ".");
        _i++;
        return type;
    }

    private AtomicType ReadSingleType(out bool optional)
    {
        AtomicType type = ReadAtomicType();
        if (type.Primitive is Primitive.AnyAtomic or Primitive.Notation) throw new XPathException("XPST0080", "Cannot cast to " + type + ".");
        optional = Accept("?");
        return type;
    }

    private SequenceType ReadSequenceType()
    {
        AtomicType? atomic = null;
        NodeTest? node = null;
        if (Peek.Kind == TokenKind.Name && Peek.Prefix is null && IsSymbolAt(1, "("))
        {
            if (IsWord("empty-sequence"))
            {
                _i += 2;
                Expect(")");
                return new SequenceType(null, null, true, false, true);
            }
            if (IsWord("item"))
            {
                _i += 2;
                Expect(")");
            }
            else
            {
                node = ReadKindTest();
            }
        }
        else
        {
            atomic = ReadAtomicType();
        }
        bool empty = false, many = false;
        if (Accept("?")) empty = true;
        else if (Accept("*")) empty = many = true;
        else if (Accept("+")) many = true;
        return new SequenceType(atomic, node, empty, many, false);
    }
}
