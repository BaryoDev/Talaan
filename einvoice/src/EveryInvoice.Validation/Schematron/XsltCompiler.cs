using System.Text;
using EveryInvoice.Validation.Xdm;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Validation.Schematron;

/// <summary>Compiles the XSLT that rule files carry inside functions and variables: param, variable, sequence,
/// value-of, text, choose, if, for-each. Anything else is refused when the rule file is loaded, not skipped.</summary>
internal static class XsltCompiler
{
    /// <summary>Compiles the children of <paramref name="parent"/> that follow its parameters.</summary>
    public static Expr Body(XdmNode parent, StaticContext context) => Constructor(parent.FirstChild, context);

    private static Expr Constructor(XdmNode? node, StaticContext context)
    {
        var parts = new List<Expr>();
        for (XdmNode? n = node; n is not null; n = n.NextSibling)
        {
            if (n.Kind is NodeKind.Comment or NodeKind.ProcessingInstruction) continue;
            if (n.Kind == NodeKind.Text)
            {
                if (Casting.Trim(n.StringValue).Length != 0) parts.Add(new Literal(XdmDocument.CreateText(n.StringValue)));
                continue;
            }
            if (n.Name.Namespace != Namespaces.Xslt) throw Unsupported(n);
            switch (n.Name.Local)
            {
                case "param":
                    continue;
                case "variable":
                {
                    Expr value = VariableValue(n, context);
                    int mark = context.LocalMark;
                    int slot = context.DeclareLocal(VariableKey(n, context), value.Number, value.AtMostOne);
                    parts.Add(new LetExpr(slot, value, Constructor(n.NextSibling, context)));
                    context.ReleaseLocals(mark);
                    return Join(parts);
                }
                default:
                    parts.Add(Instruction(n, context));
                    break;
            }
        }
        return Join(parts);
    }

    private static Expr Join(List<Expr> parts) => parts.Count switch
    {
        0 => new Literal(XdmValue.Empty),
        1 => parts[0],
        _ => new SequenceExpr(parts.ToArray()),
    };

    private static Expr Instruction(XdmNode n, StaticContext context)
    {
        switch (n.Name.Local)
        {
            case "sequence":
            case "copy-of":
                return Select(n, context) ?? Body(n, context);
            case "value-of":
            {
                string? separator = Attribute(n, "separator");
                Expr value = Select(n, context) ?? Body(n, context);
                return new TextNodeExpr(value, separator ?? (Attribute(n, "select") is null ? "" : " "));
            }
            case "text":
                return new Literal(XdmDocument.CreateText(n.StringValue));
            case "if":
                return new IfExpr(Parse(n, "test", context), Body(n, context), new Literal(XdmValue.Empty));
            case "choose":
            {
                var branches = new List<XdmNode>();
                for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
                    if (k.Kind == NodeKind.Element) branches.Add(k);
                Expr result = new Literal(XdmValue.Empty);
                for (int i = branches.Count - 1; i >= 0; i--)
                {
                    result = branches[i].Name.Local switch
                    {
                        "otherwise" => Body(branches[i], context),
                        "when" => new IfExpr(Parse(branches[i], "test", context), Body(branches[i], context), result),
                        _ => throw Unsupported(branches[i]),
                    };
                }
                return result;
            }
            case "for-each":
                return new ForEachExpr(Parse(n, "select", context), Body(n, context));
            case "message":
                return new Literal(XdmValue.Empty);
            default:
                throw Unsupported(n);
        }
    }

    /// <summary>The value of xsl:variable, xsl:param default or sch:let with a body: select, typed body, or a
    /// temporary tree.</summary>
    public static Expr VariableValue(XdmNode n, StaticContext context, string selectName = "select")
    {
        string? type = Attribute(n, "as");
        Expr? select = Attribute(n, selectName) is null ? null : Parse(n, selectName, context);
        Expr value = select ?? Body(n, context);
        if (type is not null) return new ConvertExpr(value, Parser.ParseSequenceType(type, context), "variable $" + Attribute(n, "name"));
        return select ?? new TextTreeExpr(value);
    }

    /// <summary>The expanded name of a variable or parameter, as text.</summary>
    public static string VariableKey(XdmNode n, StaticContext context) =>
        Name(Casting.Trim(Attribute(n, "name") ?? throw Missing(n, "name")), context).ToString();

    public static XName Name(string name, StaticContext context)
    {
        int colon = name.IndexOf(':');
        return colon < 0 ? new XName("", name) : new XName(context.ResolvePrefix(name.Substring(0, colon)), name.Substring(colon + 1));
    }

    private static Expr? Select(XdmNode n, StaticContext context) => Attribute(n, "select") is null ? null : Parse(n, "select", context);

    private static Expr Parse(XdmNode n, string attribute, StaticContext context) =>
        Parser.Parse(Attribute(n, attribute) ?? throw Missing(n, attribute), context);

    public static string? Attribute(XdmNode n, string name)
    {
        foreach (XdmNode a in n.Attributes)
            if (a.Name.Local == name && a.Name.Namespace.Length == 0) return a.StringValue;
        return null;
    }

    private static XPathException Missing(XdmNode n, string attribute) =>
        new("XTSE0010", "The element " + n.QualifiedName + " in line " + n.Line + " needs the attribute " + attribute + ".");

    private static XPathException Unsupported(XdmNode n) =>
        new("XTSE0010", "The element " + n.QualifiedName + " in line " + n.Line + " is not supported inside a rule file.");
}

/// <summary>xsl:value-of: a new text node with the joined string values.</summary>
internal sealed class TextNodeExpr : Expr
{
    private readonly Expr _value;
    private readonly string _separator;

    public TextNodeExpr(Expr value, string separator)
    {
        _value = value;
        _separator = separator;
    }

    public override ValueKind Kind => ValueKind.Nodes;
    public override XdmValue Eval(Context c) => XdmDocument.CreateText(Join(_value.Eval(c), _separator));

    public static string Join(XdmValue v, string separator)
    {
        if (v.Count == 1) return v[0].StringValue;
        var sb = new StringBuilder();
        for (int i = 0, n = v.Count; i < n; i++)
        {
            if (i != 0) sb.Append(separator);
            sb.Append(v[i].StringValue);
        }
        return sb.ToString();
    }
}

/// <summary>The value of a variable with a body and no type: a document node around the text.</summary>
internal sealed class TextTreeExpr : Expr
{
    private readonly Expr _body;

    public TextTreeExpr(Expr body) => _body = body;

    public override bool AtMostOne => true;

    public override XdmValue Eval(Context c)
    {
        XdmValue v = _body.Eval(c);
        var sb = new StringBuilder();
        bool afterValue = false;
        for (int i = 0, n = v.Count; i < n; i++)
        {
            bool isValue = v[i] is not XdmNode;
            if (!isValue && ((XdmNode)v[i]).Kind is not (NodeKind.Text or NodeKind.Document))
                throw new XPathException("XTSE0010", "Copying elements into a variable is not supported.");
            if (afterValue && isValue) sb.Append(' ');
            sb.Append(v[i].StringValue);
            afterValue = isValue;
        }
        return XdmDocument.CreateTextTree(sb.ToString());
    }
}

/// <summary>xsl:for-each: a map that also sets current().</summary>
internal sealed class ForEachExpr : Expr
{
    private readonly Expr _select, _body;

    public ForEachExpr(Expr select, Expr body)
    {
        _select = select;
        _body = body;
    }

    public override XdmValue Eval(Context c)
    {
        XdmValue items = _select.Eval(c);
        int n = items.Count;
        var inner = new Context(c.Env, null, c.Slots) { Size = n };
        var result = new SequenceBuilder();
        for (int i = 0; i < n; i++)
        {
            c.Env.Spend(1);
            inner.Item = inner.Current = items[i];
            inner.Position = i + 1;
            result.AddRange(_body.Eval(inner));
        }
        return result.ToValue();
    }
}
