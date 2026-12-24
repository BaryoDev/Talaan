using System.Text;

namespace EveryInvoice.Validation.Xdm;

internal enum NodeKind : byte { Document, Element, Attribute, Text, Comment, ProcessingInstruction, Namespace }

/// <summary>A read-only node. Order numbers follow document order (an element, then its attributes, then its
/// content), and <see cref="LastDescendantOrder"/> closes the subtree, so that axis tests are integer comparisons.</summary>
internal sealed class XdmNode : Item
{
    public static readonly XName NoName = new("", "");
    private static readonly XdmNode[] NoNodes = Array.Empty<XdmNode>();

    public readonly NodeKind Kind;
    public readonly XName Name;
    public readonly string Prefix;
    public readonly XdmDocument Document;
    public XdmNode? Parent;
    public XdmNode? FirstChild;
    public XdmNode? LastChild;
    public XdmNode? NextSibling;
    public XdmNode? PreviousSibling;
    public XdmNode[] Attributes = NoNodes;
    /// <summary>Namespace declarations on this element: prefix, uri pairs. Null when there are none.</summary>
    public string[]? NamespaceDeclarations;
    public int Order;
    public int LastDescendantOrder;
    public int Line;
    public int ChildCount;

    /// <summary>Above this number of children, looking one up by name goes through an index.</summary>
    private const int Wide = 32;

    private Dictionary<XName, XdmNode[]>? _childrenByName;

    // Own value of text-like nodes; for elements the value of their only text node once asked for.
    private string? _value;

    public XdmNode(XdmDocument document, NodeKind kind, XName name, string prefix, string? value)
    {
        Document = document;
        Kind = kind;
        Name = name;
        Prefix = prefix;
        _value = value;
    }

    public override string StringValue => _value ?? ComputeValue();

    public bool IsWide => ChildCount > Wide;

    /// <summary>The child elements with this name. Keeps an index, so only for wide parents: an invoice with
    /// thousands of lines is otherwise walked once per line.</summary>
    public XdmNode[] ChildrenNamed(XName name) =>
        (_childrenByName ??= XdmDocument.GroupByName(ChildElements())).TryGetValue(name, out XdmNode[]? nodes) ? nodes : NoNodes;

    private IEnumerable<XdmNode> ChildElements()
    {
        for (XdmNode? n = FirstChild; n is not null; n = n.NextSibling)
            if (n.Kind == NodeKind.Element) yield return n;
    }

    public string QualifiedName => Prefix.Length == 0 ? Name.Local : Prefix + ":" + Name.Local;

    // The joined text of an element with several text nodes is not kept: on a deeply nested document every
    // ancestor would hold its own copy.
    private string ComputeValue()
    {
        if (FirstChild is null) return _value = "";
        XdmNode? only = null;
        StringBuilder? sb = null;
        for (XdmNode? n = FirstChild; n is not null; n = n.NextInSubtree(this))
        {
            if (n.Kind != NodeKind.Text) continue;
            if (only is null) { only = n; continue; }
            sb ??= new StringBuilder(only._value);
            sb.Append(n._value);
        }
        if (sb is not null) return sb.ToString();
        return _value = only?._value ?? "";
    }

    /// <summary>The next node after this one in a depth-first walk that stays below <paramref name="top"/>.</summary>
    public XdmNode? NextInSubtree(XdmNode top)
    {
        if (FirstChild is not null) return FirstChild;
        XdmNode? n = this;
        while (n is not null && !ReferenceEquals(n, top))
        {
            if (n.NextSibling is not null) return n.NextSibling;
            n = n.Parent;
        }
        return null;
    }

    public XdmNode Root
    {
        get
        {
            XdmNode n = this;
            while (n.Parent is not null) n = n.Parent;
            return n;
        }
    }

    public static int CompareOrder(XdmNode a, XdmNode b)
    {
        if (ReferenceEquals(a, b)) return 0;
        int c = ReferenceEquals(a.Document, b.Document) ? 0 : a.Document.Sequence.CompareTo(b.Document.Sequence);
        if (c != 0) return c;
        c = a.Order.CompareTo(b.Order);
        // Namespace nodes are made on demand and share the order of their element.
        if (c != 0) return c;
        c = (a.Kind == NodeKind.Namespace).CompareTo(b.Kind == NodeKind.Namespace);
        return c != 0 ? c : string.CompareOrdinal(a.Name.Local, b.Name.Local);
    }

    public string? LookupNamespace(string prefix)
    {
        if (prefix == "xml") return "http://www.w3.org/XML/1998/namespace";
        for (XdmNode? n = this; n is not null; n = n.Parent)
        {
            string[]? d = n.NamespaceDeclarations;
            if (d is null) continue;
            for (int i = 0; i < d.Length; i += 2)
                if (d[i] == prefix) return d[i + 1].Length == 0 && prefix.Length != 0 ? null : d[i + 1];
        }
        return prefix.Length == 0 ? "" : null;
    }

    /// <summary>In-scope namespaces, nearest declaration first, without undeclared ones.</summary>
    public List<KeyValuePair<string, string>> InScopeNamespaces()
    {
        var result = new List<KeyValuePair<string, string>> { new("xml", "http://www.w3.org/XML/1998/namespace") };
        var seen = new HashSet<string> { "xml" };
        for (XdmNode? n = this; n is not null; n = n.Parent)
        {
            string[]? d = n.NamespaceDeclarations;
            if (d is null) continue;
            for (int i = 0; i < d.Length; i += 2)
                if (seen.Add(d[i]) && d[i + 1].Length != 0) result.Add(new(d[i], d[i + 1]));
        }
        return result;
    }
}
