using System.Text;
using System.Xml;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>Raised when the input is not an XML document this library is willing to read.</summary>
internal sealed class UnreadableDocumentException : Exception
{
    public UnreadableDocumentException(string message, int? line = null, Exception? inner = null)
        : base(message, inner) => Line = line;

    public int? Line { get; }
}

/// <summary>
/// The bytes or text of one invoice. It can be read several times. DTDs and external entities are
/// never processed, and size and nesting are limited, because invoices come from strangers.
/// </summary>
internal sealed class InvoiceDocument
{
    /// <summary>Largest input. Real invoices with attachments stay well below this.</summary>
    public const int MaxBytes = 200 * 1024 * 1024;

    /// <summary>Deepest element nesting. The deepest official element path has about 15 levels.</summary>
    public const int MaxDepth = 256;

    /// <summary>
    /// Most nodes (elements, attributes, texts). An invoice with 20,000 lines has about two million.
    /// Without this limit a file of tiny elements would need far more memory than its size.
    /// </summary>
    public const int MaxNodes = XdmDocument.MaxNodes;

    private readonly byte[]? _bytes;
    private readonly string? _text;
    private readonly bool _isXml11;

    public string RootName { get; private set; } = "";
    public string RootNamespace { get; private set; } = "";

    /// <summary>
    /// The declared profile (BT-24): cbc:CustomizationID in UBL, the guideline id in CII.
    /// </summary>
    public string? ProfileId { get; private set; }

    /// <summary>True when <see cref="ProfileId"/> had white space around it, which is cut off there.</summary>
    public bool ProfileIdWasTrimmed { get; private set; }

    /// <summary>The original bytes, or null when the caller passed text.</summary>
    public byte[]? Bytes { get; private set; }

    private readonly Lazy<XdmDocument> _tree;

    /// <summary>The document as a node tree for the rule engine, built on first use.</summary>
    public XdmDocument Tree => _tree.Value;

    private InvoiceDocument(byte[]? bytes, string? text, bool isXml11 = false)
    {
        _bytes = bytes;
        _text = text;
        _isXml11 = isXml11;
        _tree = new Lazy<XdmDocument>(() =>
        {
            try
            {
                using var reader = OpenReader();
                return XdmDocument.Load(reader);
            }
            catch (XmlException e)
            {
                throw new UnreadableDocumentException(e.Message, e.LineNumber > 0 ? e.LineNumber : null, e);
            }
        });
    }

    public static InvoiceDocument Read(Stream stream)
    {
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (copy.Length + read > MaxBytes)
                throw new UnreadableDocumentException("The file is larger than the limit of 200 MB.");
            copy.Write(buffer, 0, read);
        }
        return FromBytes(copy.ToArray());
    }

    public static InvoiceDocument FromBytes(byte[] bytes)
    {
        string? text;
        try
        {
            text = LegacyEncodings.DecodeIfNeeded(bytes);
        }
        catch (DecoderFallbackException e)
        {
            throw WrongEncoding(e);
        }
        var document = text is null ? new InvoiceDocument(bytes, null) : FromDecoded(text);
        document = Scan(document, bytes);
        document.Bytes = bytes;
        return document;
    }

    public static InvoiceDocument FromText(string text)
    {
        if (text.Length > MaxBytes) throw new UnreadableDocumentException("The text is larger than the limit.");
        return Scan(FromDecoded(text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text), null);
    }

    private static InvoiceDocument FromDecoded(string text)
    {
        var readable = LegacyEncodings.WithoutVersion11(text, out var isXml11);
        return new InvoiceDocument(null, readable, isXml11);
    }

    private static UnreadableDocumentException WrongEncoding(Exception e) =>
        new("The text encoding of the file cannot be read: " + e.Message, 1, e);

    public XmlReader OpenReader()
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes,
            CloseInput = true,
            // Only concerns references such as &#1;. Characters in the text are always checked.
            CheckCharacters = !_isXml11,
        };
        return _text is not null
            ? XmlReader.Create(new StringReader(_text), settings)
            : XmlReader.Create(new MemoryStream(_bytes!, false), settings);
    }

    private static InvoiceDocument Scan(InvoiceDocument document, byte[]? bytes)
    {
        try
        {
            return Scan(document);
        }
        catch (UnreadableDocumentException e) when (e.InnerException is XmlException && e.Message.Contains("xml:space"))
        {
            // All bytes that get here as they are, are UTF-8 or UTF-16 with a mark or a declaration.
            var text = document._text;
            if (text is null)
            {
                try
                {
                    using var reader = new StreamReader(new MemoryStream(bytes!, false), LegacyEncodings.UnicodeOf(bytes!), true);
                    text = reader.ReadToEnd();
                }
                catch (DecoderFallbackException wrong)
                {
                    throw WrongEncoding(wrong);
                }
            }
            return Scan(new InvoiceDocument(null, LegacyEncodings.WithKnownSpaceValues(text), document._isXml11));
        }
    }

    private static void RefuseRemovedPrefix(XmlReader reader)
    {
        var used = reader.NamespaceURI == LegacyEncodings.RemovedPrefix;
        while (!used && reader.MoveToNextAttribute()) used = reader.NamespaceURI == LegacyEncodings.RemovedPrefix;
        var name = reader.Name;
        reader.MoveToElement();
        if (used) throw new UnreadableDocumentException($"The prefix of '{name}' has no namespace.", (reader as IXmlLineInfo)?.LineNumber);
    }

    // One cheap pass that proves the document is well-formed and not too deep, so that later code
    // may walk the tree without guarding against either.
    private static InvoiceDocument Scan(InvoiceDocument document)
    {
        try
        {
            using var reader = document.OpenReader();
            string? parent = null;
            StringBuilder? profile = null;
            var nodes = 0;
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.EndElement) nodes += 1 + reader.AttributeCount;
                if (nodes > MaxNodes)
                    throw new UnreadableDocumentException($"The document has more than {MaxNodes} elements, attributes and texts.");
                // Comments may split the text, and only XML white space is trimmed: a no-break space
                // makes a different profile id for the official rules too.
                if (profile is not null)
                {
                    if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace)
                        profile.Append(reader.Value);
                    else if (reader.NodeType is XmlNodeType.EndElement or XmlNodeType.Element)
                    {
                        document.ProfileId = profile.ToString().Trim(' ', '\t', '\r', '\n');
                        document.ProfileIdWasTrimmed = document.ProfileId.Length < profile.Length;
                        profile = null;
                    }
                }
                if (reader.NodeType != XmlNodeType.Element) continue;
                if (document._isXml11) RefuseRemovedPrefix(reader);
                if (document.ProfileId is null && !reader.IsEmptyElement
                    && (reader is { Depth: 1, LocalName: "CustomizationID" }
                        || (reader is { Depth: 3, LocalName: "ID" } && parent == "GuidelineSpecifiedDocumentContextParameter")))
                    profile = new StringBuilder();
                if (reader.Depth == 2) parent = reader.LocalName;
                if (reader.Depth == 0)
                {
                    document.RootName = reader.LocalName;
                    document.RootNamespace = reader.NamespaceURI;
                }
                else if (reader.Depth > MaxDepth)
                    throw new UnreadableDocumentException(
                        $"Elements are nested deeper than {MaxDepth} levels.", (reader as IXmlLineInfo)?.LineNumber);
            }
            return document;
        }
        catch (XmlException e)
        {
            throw new UnreadableDocumentException(e.Message, e.LineNumber > 0 ? e.LineNumber : null, e);
        }
        catch (Exception e) when (e is DecoderFallbackException or ArgumentException or NotSupportedException)
        {
            throw WrongEncoding(e);
        }
    }
}
