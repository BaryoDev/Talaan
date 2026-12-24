using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

internal enum NodeTestKind : byte { AnyNode, Element, Attribute, Text, Comment, ProcessingInstruction, Document, Namespace }

/// <summary>A name test or kind test.</summary>
internal sealed class NodeTest
{
    public static readonly NodeTest AnyNode = new(NodeTestKind.AnyNode);

    public readonly NodeTestKind Kind;
    /// <summary>The exact name to match, or null for any name or a partial wildcard.</summary>
    public readonly XName? Name;
    private readonly string? _anyNamespaceLocal;
    private readonly string? _anyLocalNamespace;
    private readonly NodeTest? _documentElement;

    public NodeTest(NodeTestKind kind, XName? name = null, string? anyNamespaceLocal = null, string? anyLocalNamespace = null, NodeTest? documentElement = null)
    {
        Kind = kind;
        Name = name;
        _anyNamespaceLocal = anyNamespaceLocal;
        _anyLocalNamespace = anyLocalNamespace;
        _documentElement = documentElement;
    }

    public bool IsAnyElement => Kind == NodeTestKind.Element && Name is null && _anyNamespaceLocal is null && _anyLocalNamespace is null;

    public bool Matches(XdmNode n)
    {
        switch (Kind)
        {
            case NodeTestKind.AnyNode: return true;
            case NodeTestKind.Element: return n.Kind == NodeKind.Element && NameMatches(n.Name);
            case NodeTestKind.Attribute: return n.Kind == NodeKind.Attribute && NameMatches(n.Name);
            case NodeTestKind.Text: return n.Kind == NodeKind.Text;
            case NodeTestKind.Comment: return n.Kind == NodeKind.Comment;
            case NodeTestKind.ProcessingInstruction: return n.Kind == NodeKind.ProcessingInstruction && NameMatches(n.Name);
            case NodeTestKind.Namespace: return n.Kind == NodeKind.Namespace && NameMatches(n.Name);
            default:
                if (n.Kind != NodeKind.Document) return false;
                if (_documentElement is null) return true;
                XdmNode? element = null;
                for (XdmNode? c = n.FirstChild; c is not null; c = c.NextSibling)
                {
                    if (c.Kind == NodeKind.Text || (c.Kind == NodeKind.Element && element is not null)) return false;
                    if (c.Kind == NodeKind.Element) element = c;
                }
                return element is not null && _documentElement.Matches(element);
        }
    }

    private bool NameMatches(XName name)
    {
        if (Name is not null) return Name.Matches(name);
        if (_anyNamespaceLocal is not null) return name.Local == _anyNamespaceLocal;
        return _anyLocalNamespace is null || name.Namespace == _anyLocalNamespace;
    }
}

/// <summary>A sequence type such as xs:string?, element(cbc:ID)* or item()+.</summary>
internal sealed class SequenceType
{
    public static readonly SequenceType AnyItems = new(null, null, true, true, false);

    /// <summary>The atomic type, or null for node tests, item() and empty-sequence().</summary>
    public readonly AtomicType? Atomic;
    private readonly NodeTest? _node;
    public readonly bool AllowsEmpty;
    public readonly bool AllowsMany;
    public readonly bool IsEmptySequence;

    public SequenceType(AtomicType? atomic, NodeTest? node, bool allowsEmpty, bool allowsMany, bool isEmptySequence)
    {
        Atomic = atomic;
        _node = node;
        AllowsEmpty = allowsEmpty;
        AllowsMany = allowsMany;
        IsEmptySequence = isEmptySequence;
    }

    public bool IsAnything => Atomic is null && _node is null && AllowsEmpty && AllowsMany;

    private bool ItemMatches(Item item)
    {
        if (Atomic is not null) return item is AtomicValue a && a.Type.IsSubtypeOf(Atomic);
        return _node is null || (item is XdmNode n && _node.Matches(n));
    }

    public bool Matches(XdmValue value)
    {
        int n = value.Count;
        if (IsEmptySequence) return n == 0;
        if (n == 0) return AllowsEmpty;
        if (n > 1 && !AllowsMany) return false;
        for (int i = 0; i < n; i++)
            if (!ItemMatches(value[i])) return false;
        return true;
    }

    /// <summary>The function conversion rules: atomize, cast untyped values, promote numbers and URIs, then check.</summary>
    public XdmValue Convert(XdmValue value, string role)
    {
        if (IsAnything) return value;
        if (Atomic is null)
        {
            if (!Matches(value)) throw Mismatch(role);
            return value;
        }
        int n = value.Count;
        if (n == 0) return AllowsEmpty ? value : throw Mismatch(role);
        if (n > 1 && !AllowsMany) throw Mismatch(role);
        if (n == 1) return ConvertItem(value[0], role);
        var result = new SequenceBuilder();
        for (int i = 0; i < n; i++) result.Add(ConvertItem(value[i], role));
        return result.ToValue();
    }

    private AtomicValue ConvertItem(Item item, string role)
    {
        AtomicType target = Atomic!;
        AtomicValue a = Expr.Atomize(item);
        if (a.Type.IsSubtypeOf(target)) return a;
        if (a.Primitive == Primitive.Untyped) return Casting.Cast(a, target);
        switch (target.Primitive)
        {
            case Primitive.Double when a is NumericItem n: return new DoubleItem(n.ToDouble());
            case Primitive.Float when a is DecimalItem or IntegerItem: return new FloatItem((float)((NumericItem)a).ToDouble());
            case Primitive.String when a.Primitive == Primitive.AnyUri && ReferenceEquals(target, AtomicType.String): return new StringItem(a.StringValue);
        }
        throw Mismatch(role);
    }

    private XPathException Mismatch(string role) => new("XPTY0004", "The " + role + " does not have the required type " + this + ".");

    public override string ToString()
    {
        if (IsEmptySequence) return "empty-sequence()";
        string item = Atomic?.ToString() ?? (_node is null ? "item()" : _node.Kind.ToString().ToLowerInvariant() + "()");
        return item + (AllowsMany ? AllowsEmpty ? "*" : "+" : AllowsEmpty ? "?" : "");
    }
}
