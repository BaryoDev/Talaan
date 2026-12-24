using System.Text;
using System.Threading;
using System.Xml;

namespace EveryInvoice.Validation.Xdm;

/// <summary>A light, read-only, document-ordered node tree.</summary>
internal sealed class XdmDocument
{
    /// <summary>Elements nested deeper than this are refused.</summary>
    public const int MaxDepth = 1000;

    /// <summary>Documents with more nodes than this are refused.</summary>
    public const int MaxNodes = 5_000_000;

    private static int s_sequence;
    private static readonly XdmNode[] None = Array.Empty<XdmNode>();

    public readonly int Sequence = Interlocked.Increment(ref s_sequence);
    public readonly XdmNode Root;
    public string? BaseUri { get; private set; }

    /// <summary>All elements in document order.</summary>
    public XdmNode[] Elements { get; private set; } = None;

    private Dictionary<XName, XdmNode[]>? _byName;

    private XdmDocument() => Root = new XdmNode(this, NodeKind.Document, XdmNode.NoName, "", null);

    public XdmNode? DocumentElement
    {
        get
        {
            for (XdmNode? n = Root.FirstChild; n is not null; n = n.NextSibling)
                if (n.Kind == NodeKind.Element) return n;
            return null;
        }
    }

    /// <summary>A text node without a parent, as made by XSLT value constructors.</summary>
    public static XdmNode CreateText(string value) => new(new XdmDocument(), NodeKind.Text, XdmNode.NoName, "", value);

    /// <summary>A document node whose only content is the given text: the value of an XSLT variable with a body.</summary>
    public static XdmNode CreateTextTree(string value)
    {
        var doc = new XdmDocument();
        if (value.Length != 0)
        {
            Append(doc.Root, new XdmNode(doc, NodeKind.Text, XdmNode.NoName, "", value) { Order = 1, LastDescendantOrder = 1 });
            doc.Root.LastDescendantOrder = 1;
        }
        return doc.Root;
    }

    /// <summary>Reads the whole document. The reader decides about entities and DTDs; both are refused here as well.</summary>
    public static XdmDocument Load(XmlReader reader)
    {
        var doc = new XdmDocument { BaseUri = string.IsNullOrEmpty(reader.BaseURI) ? null : reader.BaseURI };
        new Loader(doc, reader).Run();
        return doc;
    }

    private sealed class Loader
    {
        private readonly XdmDocument _doc;
        private readonly XmlReader _reader;
        private readonly IXmlLineInfo? _lineInfo;
        private readonly Dictionary<XName, XName> _names = new();
        private readonly List<XdmNode> _elements = new();
        private readonly List<XdmNode> _attributes = new();
        private readonly List<string> _declarations = new();
        private XdmNode _current;
        private int _order = 1;
        private int _depth;
        private string? _text;
        private StringBuilder? _textBuilder;
        private int _textLine;

        public Loader(XdmDocument doc, XmlReader reader)
        {
            _doc = doc;
            _reader = reader;
            _lineInfo = reader is IXmlLineInfo info && info.HasLineInfo() ? info : null;
            _current = doc.Root;
        }

        private int Line => _lineInfo?.LineNumber ?? 0;

        public void Run()
        {
            while (_reader.Read())
            {
                if (_order > MaxNodes) throw new XmlException("The document has more than " + MaxNodes + " nodes.");
                switch (_reader.NodeType)
                {
                    case XmlNodeType.Element:
                        FlushText();
                        StartElement();
                        break;
                    case XmlNodeType.EndElement:
                        FlushText();
                        _current.LastDescendantOrder = _order - 1;
                        _current = _current.Parent!;
                        _depth--;
                        break;
                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                    case XmlNodeType.Whitespace:
                    case XmlNodeType.SignificantWhitespace:
                        AddText(_reader.Value);
                        break;
                    case XmlNodeType.Comment:
                        FlushText();
                        AppendLeaf(NodeKind.Comment, XdmNode.NoName, _reader.Value, Line);
                        break;
                    case XmlNodeType.ProcessingInstruction:
                        FlushText();
                        AppendLeaf(NodeKind.ProcessingInstruction, Intern("", _reader.LocalName), _reader.Value, Line);
                        break;
                    case XmlNodeType.DocumentType:
                    case XmlNodeType.EntityReference:
                        throw new XmlException("Document type declarations and entity references are not accepted.");
                }
            }
            if (_elements.Count == 0) throw new XmlException("The document has no element.");
            _doc.Root.LastDescendantOrder = _order - 1;
            _doc.Elements = _elements.ToArray();
        }

        private void StartElement()
        {
            if (++_depth > MaxDepth) throw new XmlException("Elements are nested more than " + MaxDepth + " levels deep.");
            var element = new XdmNode(_doc, NodeKind.Element, Intern(Namespace(_reader.NamespaceURI), _reader.LocalName), _reader.Prefix, null)
            {
                Order = _order++,
                Line = Line,
            };
            Append(_current, element);
            _elements.Add(element);
            bool empty = _reader.IsEmptyElement;
            if (_reader.HasAttributes) ReadAttributes(element);
            if (empty)
            {
                element.LastDescendantOrder = _order - 1;
                _depth--;
            }
            else
            {
                _current = element;
            }
        }

        private void ReadAttributes(XdmNode element)
        {
            _attributes.Clear();
            _declarations.Clear();
            while (_reader.MoveToNextAttribute())
            {
                if (_reader.NamespaceURI == "http://www.w3.org/2000/xmlns/")
                {
                    _declarations.Add(_reader.Prefix.Length == 0 ? "" : _reader.LocalName);
                    _declarations.Add(Namespace(_reader.Value));
                    continue;
                }
                _attributes.Add(new XdmNode(_doc, NodeKind.Attribute, Intern(Namespace(_reader.NamespaceURI), _reader.LocalName), _reader.Prefix, _reader.Value)
                {
                    Parent = element,
                    Order = _order,
                    LastDescendantOrder = _order,
                    Line = Line,
                });
                _order++;
            }
            _reader.MoveToElement();
            if (_attributes.Count != 0) element.Attributes = _attributes.ToArray();
            if (_declarations.Count != 0) element.NamespaceDeclarations = _declarations.ToArray();
        }

        // Saxon drops white space around a namespace when it builds its tree. The schema check does not.
        private static string Namespace(string uri) =>
            uri.Length > 0 && (uri[0] <= ' ' || uri[uri.Length - 1] <= ' ') ? uri.Trim(' ', '\t', '\r', '\n') : uri;

        private void AddText(string value)
        {
            if (_text is null)
            {
                _text = value;
                _textLine = Line;
                return;
            }
            _textBuilder ??= new StringBuilder(_text);
            _textBuilder.Append(value);
        }

        private void FlushText()
        {
            if (_text is null) return;
            string value = _textBuilder is null ? _text : _textBuilder.ToString();
            _text = null;
            _textBuilder = null;
            // Outside the document element there can only be white space, which is not part of the data model.
            if (value.Length != 0 && _current.Kind != NodeKind.Document) AppendLeaf(NodeKind.Text, XdmNode.NoName, value, _textLine);
        }

        private void AppendLeaf(NodeKind kind, XName name, string value, int line)
        {
            Append(_current, new XdmNode(_doc, kind, name, "", value) { Order = _order, LastDescendantOrder = _order, Line = line });
            _order++;
        }

        private XName Intern(string ns, string local)
        {
            var name = new XName(ns, local);
            if (_names.TryGetValue(name, out XName? known)) return known;
            _names.Add(name, name);
            return name;
        }
    }

    private static void Append(XdmNode parent, XdmNode child)
    {
        child.Parent = parent;
        parent.ChildCount++;
        if (parent.LastChild is null)
        {
            parent.FirstChild = child;
        }
        else
        {
            parent.LastChild.NextSibling = child;
            child.PreviousSibling = parent.LastChild;
        }
        parent.LastChild = child;
    }

    /// <summary>All elements with this name, in document order.</summary>
    public XdmNode[] ElementsNamed(XName name)
    {
        Dictionary<XName, XdmNode[]> index = _byName ??= GroupByName(Elements);
        return index.TryGetValue(name, out XdmNode[]? nodes) ? nodes : None;
    }

    internal static Dictionary<XName, XdmNode[]> GroupByName(IEnumerable<XdmNode> elements)
    {
        var lists = new Dictionary<XName, List<XdmNode>>();
        foreach (XdmNode e in elements)
        {
            if (!lists.TryGetValue(e.Name, out List<XdmNode>? list)) lists.Add(e.Name, list = new List<XdmNode>());
            list.Add(e);
        }
        var index = new Dictionary<XName, XdmNode[]>(lists.Count);
        foreach (KeyValuePair<XName, List<XdmNode>> pair in lists) index.Add(pair.Key, pair.Value.ToArray());
        return index;
    }

    /// <summary>The part of an ordered node array that lies strictly below <paramref name="top"/>.</summary>
    public static void SubtreeRange(XdmNode[] ordered, XdmNode top, out int start, out int end)
    {
        if (top.Parent is null)
        {
            start = 0;
            end = ordered.Length;
            return;
        }
        start = LowerBound(ordered, top.Order + 1);
        end = LowerBound(ordered, top.LastDescendantOrder + 1);
    }

    /// <summary>The first index in the ordered array whose node has at least this order number.</summary>
    public static int LowerBound(XdmNode[] ordered, int order)
    {
        int lo = 0, hi = ordered.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (ordered[mid].Order < order) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
}
