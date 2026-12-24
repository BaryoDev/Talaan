using System.Collections.Concurrent;
using System.Text;
using System.Xml;
using System.Xml.Schema;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Validates a document against one XML Schema. System.Xml checks the structure; texts and
/// attribute values are checked by <see cref="ValueCheck"/>, because Xerces, the parser behind
/// the official checker, treats some of them differently. Thread-safe after construction.
/// </summary>
internal sealed class SchemaStep
{
    private const int MaxFindings = 200;
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private readonly XmlSchemaSet _schemas;
    private readonly string _source;
    private readonly ConcurrentDictionary<XmlSchemaType, ValueCheck?> _ownChecks = new();

    public SchemaStep(RuleFiles files, string path)
    {
        _source = path.Substring(path.LastIndexOf('/') + 1);
        var resolver = new RuleFileResolver(files);
        // The W3C signature schema has a DOCTYPE. It is a trusted rule file: skip its DTD.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = resolver, CloseInput = true };
        _schemas = new XmlSchemaSet { XmlResolver = resolver };
        using var reader = XmlReader.Create(files.Open(path), settings, RuleFileResolver.Base + path);
        _schemas.Add(null, reader);
        _schemas.Compile();
    }

    /// <summary>Returns the format errors; an empty list means the document is valid.</summary>
    public List<Finding> Validate(InvoiceDocument document)
    {
        // Asking System.Xml what it expected at every element is slow, so that is only done in a
        // second pass over documents that turn out to be wrong.
        var findings = new Run(this, document, false).Execute();
        return findings.Count == 0 ? findings : new Run(this, document, true).Execute();
    }

    private static string Shorten(string value) => value.Length <= 60 ? value : value.Substring(0, 57) + "...";

    private sealed class Element
    {
        private string? _single;
        private StringBuilder? _more;

        public string Name = "";
        public XmlSchemaContentType Content;
        public ValueCheck? OwnCheck;
        public bool HasChildren;

        public void Append(string text)
        {
            if (_single is null) _single = text;
            else (_more ??= new StringBuilder(_single)).Append(text);
        }

        public string Text => _more?.ToString() ?? _single ?? "";
    }

    /// <summary>One pass over one document.</summary>
    private sealed class Run
    {
        private readonly SchemaStep _step;
        private readonly InvoiceDocument _document;
        private readonly bool _detailed;
        private readonly List<Finding> _findings = new();
        private readonly LocationPath _path = new();
        private readonly Stack<Element> _open = new();
        private readonly XmlSchemaInfo _info = new();
        private XmlReader _reader = null!;
        private XmlSchemaValidator _validator = null!;

        // What the validator is doing right now, so an error can be named in the terms of the
        // XML Schema standard, as the official checker does.
        private string _code = "";
        private string _message = "";
        private bool _ignoreEvents;

        public Run(SchemaStep step, InvoiceDocument document, bool detailed)
        {
            _step = step;
            _document = document;
            _detailed = detailed;
        }

        public List<Finding> Execute()
        {
            using var reader = _document.OpenReader();
            _reader = reader;
            _validator = new XmlSchemaValidator(reader.NameTable, _step._schemas, (IXmlNamespaceResolver)reader,
                XmlSchemaValidationFlags.ProcessIdentityConstraints) { XmlResolver = null };
            _validator.ValidationEventHandler += (_, e) =>
            {
                if (e.Severity != XmlSeverityType.Error || _ignoreEvents) return;
                Add(_code, _message.Length > 0 ? _message : e.Message);
            };
            _validator.Initialize();

            while (reader.Read())
            {
                if (!_detailed && _findings.Count > 0) return _findings;
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        StartElement();
                        break;
                    case XmlNodeType.EndElement:
                        EndElement();
                        break;
                    case XmlNodeType.CDATA when reader.Value.Length == 0:
                        break; // no characters, so allowed even in an element that must be empty
                    case XmlNodeType.Text or XmlNodeType.CDATA:
                        var element = _open.Peek();
                        if (element.OwnCheck is not null)
                        {
                            element.Append(reader.Value);
                            break;
                        }
                        Doing(element.Content == XmlSchemaContentType.Empty ? "cvc-complex-type.2.1" : "cvc-complex-type.2.3",
                            $"Text is not allowed directly inside element '{element.Name}'.");
                        _validator.ValidateText(reader.Value);
                        break;
                    case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace:
                        if (_open.Count > 0 && _open.Peek() is { OwnCheck: null } outer)
                        {
                            Doing("cvc-complex-type.2.1", $"Element '{outer.Name}' must be empty.");
                            _validator.ValidateWhitespace(reader.Value);
                        }
                        break;
                }
            }
            Doing("cvc-id.1", "");
            _validator.EndValidation();
            return _findings;
        }

        private void Doing(string code, string message)
        {
            _code = code;
            _message = message;
        }

        private void Add(string code, string message)
        {
            if (_findings.Count >= MaxFindings) return;
            _findings.Add(new Finding(code, Severity.Error, message, _path.ToString(), _step._source,
                (_reader as IXmlLineInfo)?.LineNumber)
            {
                IsFormatError = true,
            });
        }

        private void StartElement()
        {
            var name = _reader.LocalName;
            var ns = _reader.NamespaceURI;
            _path.Push(name, ns);
            var parent = _open.Count == 0 ? null : _open.Peek();
            if (parent is null)
                Doing("cvc-elt.1.a", $"The root element '{name}' in namespace '{ns}' is not defined by this format.");
            else if (parent.Content == XmlSchemaContentType.TextOnly)
                Doing("cvc-type.3.1.2", $"Element '{parent.Name}' holds a plain value, so it cannot contain element '{name}'.");
            else if (parent.Content == XmlSchemaContentType.Empty)
                Doing("cvc-complex-type.2.1", $"Element '{parent.Name}' must be empty, so it cannot contain element '{name}'.");
            else
            {
                var expected = _detailed ? Expected() : "";
                Doing(expected.Length > 0 ? "cvc-complex-type.2.4.a" : "cvc-complex-type.2.4.d",
                    $"Element '{name}' is not allowed at this place in '{parent.Name}'. " + (expected.Length > 0
                        ? "Expected here: " + expected + "." : "No further element is expected here."));
            }
            if (parent is not null) parent.HasChildren = true;

            _validator.ValidateElement(name, ns, _info, _reader.GetAttribute("type", XsiNamespace),
                _reader.GetAttribute("nil", XsiNamespace), null, null);
            var type = _info.SchemaType;
            var element = new Element { Name = name, Content = _info.ContentType };
            if (type is not null && !_info.IsNil && _info.ContentType == XmlSchemaContentType.TextOnly
                && _info.SchemaElement is { DefaultValue: null, FixedValue: null })
                element.OwnCheck = _step._ownChecks.GetOrAdd(type, ValueCheck.Create);
            // For an unknown root System.Xml only warns and then accepts everything below.
            if (parent is null && _info.SchemaElement is null && _findings.Count == 0) Add(_code, _message);

            CheckAttributes(type);
            _ignoreEvents = true;
            _validator.ValidateEndOfAttributes(_info);
            _ignoreEvents = false;
            _open.Push(element);
            if (_reader.IsEmptyElement) EndElement();
        }

        // Attributes that are checked here never reach System.Xml, so its view of what is missing
        // is wrong. Required attributes are checked here too.
        private void CheckAttributes(XmlSchemaType? type)
        {
            var uses = (type as XmlSchemaComplexType)?.AttributeUses;
            var seen = 0;
            if (_reader.MoveToFirstAttribute())
            {
                do
                {
                    var name = _reader.LocalName;
                    var ns = _reader.NamespaceURI;
                    if (ns is XmlnsNamespace) continue;
                    if (ns is XsiNamespace)
                    {
                        // System.Xml lets the first pass on an unknown element and the second always.
                        if (name == "nil" && _reader.Value.Trim(' ', '\t', '\r', '\n') is not ("true" or "false" or "1" or "0"))
                            Add("cvc-datatype-valid.1.2.1", $"The value '{Shorten(_reader.Value)}' of attribute 'xsi:nil' is not valid.");
                        else if (type is not null && name is not ("type" or "nil" or "schemaLocation" or "noNamespaceSchemaLocation"))
                            Add("cvc-complex-type.3.2.2", $"Attribute 'xsi:{name}' is not allowed here.");
                        continue;
                    }
                    if (uses?[new XmlQualifiedName(name, ns)] is not XmlSchemaAttribute declared)
                    {
                        Doing("cvc-complex-type.3.2.2", $"Attribute '{name}' is not allowed here.");
                        _validator.ValidateAttribute(name, ns, _reader.Value, _info);
                        continue;
                    }
                    seen++;
                    var own = declared.FixedValue is null && declared.AttributeSchemaType is { } t
                        ? _step._ownChecks.GetOrAdd(t, ValueCheck.Create) : null;
                    if (own is null)
                    {
                        Doing("cvc-attribute.3", $"The value '{Shorten(_reader.Value)}' of attribute '{name}' is not valid.");
                        _validator.ValidateAttribute(name, ns, _reader.Value, _info);
                    }
                    else if (own.Check(_reader.Value) is { } problem)
                    {
                        Add(problem.Code, $"The value '{Shorten(_reader.Value)}' of attribute '{name}' {problem.Message}.");
                    }
                } while (_reader.MoveToNextAttribute());
                _reader.MoveToElement();
            }
            if (uses is null || seen == uses.Count) return;
            foreach (XmlSchemaAttribute use in uses.Values)
                if (use.Use == XmlSchemaUse.Required && _reader.GetAttribute(use.QualifiedName.Name, use.QualifiedName.Namespace) is null)
                    Add("cvc-complex-type.4", $"Element '{_reader.LocalName}' must have the attribute '{use.QualifiedName.Name}'.");
        }

        private void EndElement()
        {
            var element = _open.Pop();
            if (element.OwnCheck is not null)
            {
                if (!element.HasChildren && element.OwnCheck.Check(element.Text) is { } problem)
                    Add(problem.Code, $"The value '{Shorten(element.Text)}' of element '{element.Name}' {problem.Message}.");
                _validator.SkipToEndElement(_info);
                _path.Pop();
                return;
            }
            if (element.Content == XmlSchemaContentType.TextOnly) Doing("cvc-datatype-valid.1.2.1", "");
            else
            {
                var expected = _detailed ? Expected() : "";
                Doing("cvc-complex-type.2.4.b", $"Element '{element.Name}' is not complete. "
                    + (expected.Length > 0 ? "Missing: " + expected + "." : ""));
            }
            _validator.ValidateEndElement(_info);
            _path.Pop();
        }

        private string Expected()
        {
            var names = _validator.GetExpectedParticles().OfType<XmlSchemaElement>()
                .Select(e => e.QualifiedName.Name).Distinct().ToList();
            return names.Count <= 8 ? string.Join(", ", names) : string.Join(", ", names.Take(8)) + ", ...";
        }
    }
}
