using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace EveryInvoice.Countries.Tests;

/// <summary>
/// Makes random documents from a schema, so that comparisons also reach the parts no sample
/// invoice uses. Most of the documents are valid; the reference checker decides.
/// </summary>
internal sealed class SchemaInstances
{
    private readonly XmlSchemaSet _schemas;
    private readonly Func<XmlSchemaSimpleType, Random, string> _value;
    private Random _random = new(0);

    public SchemaInstances(XmlSchemaSet schemas, Func<XmlSchemaSimpleType, Random, string> value)
    {
        _schemas = schemas;
        _value = value;
    }

    public XDocument Create(XmlQualifiedName root, int seed)
    {
        _random = new Random(seed);
        return new XDocument(Element((XmlSchemaElement)_schemas.GlobalElements[root]!));
    }

    private XElement Element(XmlSchemaElement declaration)
    {
        var element = new XElement(XName.Get(declaration.QualifiedName.Name, declaration.QualifiedName.Namespace));
        if (declaration.ElementSchemaType is XmlSchemaComplexType complex)
        {
            foreach (XmlSchemaAttribute a in complex.AttributeUses.Values)
                element.SetAttributeValue(a.QualifiedName.Name, a.FixedValue ?? _value(a.AttributeSchemaType!, _random));
            if (complex.ContentType == XmlSchemaContentType.TextOnly)
                element.Value = _value(BaseOf(complex), _random);
            else Particle(complex.ContentTypeParticle, element);
        }
        else element.Value = declaration.FixedValue ?? _value((XmlSchemaSimpleType)declaration.ElementSchemaType!, _random);
        return element;
    }

    private static XmlSchemaSimpleType BaseOf(XmlSchemaType type)
    {
        while (type is not XmlSchemaSimpleType) type = type.BaseXmlSchemaType!;
        return (XmlSchemaSimpleType)type;
    }

    private void Particle(XmlSchemaParticle particle, XElement parent)
    {
        var count = particle.MinOccurs == 0 ? _random.Next(2) : (int)particle.MinOccurs;
        if (particle.MaxOccurs > count && _random.Next(4) == 0) count++;
        for (var i = 0; i < count; i++)
        {
            switch (particle)
            {
                case XmlSchemaElement e: parent.Add(Element(e)); break;
                case XmlSchemaSequence s:
                    foreach (XmlSchemaParticle p in s.Items) Particle(p, parent);
                    break;
                case XmlSchemaChoice c:
                    Particle((XmlSchemaParticle)c.Items[_random.Next(c.Items.Count)]!, parent);
                    break;
            }
        }
    }
}
