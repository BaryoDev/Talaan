using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace EveryInvoice.Countries.Tests;

/// <summary>
/// Makes small random changes to an XML document, the kind of mistakes a program that writes
/// invoices can make. The same seed always gives the same documents.
/// </summary>
internal sealed class Mutator
{
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    private static readonly string[] Values =
    {
        "", " ", "0", "-0", "1", "2", "3", "+1", "01", "1.", ".5", "1.0", "1.000", "0.001", "-12.34", "1e3", "NaN", "٣", "1,5",
        "1234567890123456.12", "12345678901234567.12", "9999999999999999", "0.12345678", "0.123456789", "100", "100.000001",
        "2026-02-15", "2026-02-30", "2026-02-15Z", "2026-02-15+01:00", "20260215", "2050-01-01", "2050-01-02", "2015-06-30",
        "2005-12-31", "1989-12-31", "0000-01-01", "-2026-01-01", "12026-01-01", "2026-02-15T10:00:00", "2026-02-15T10:00:00Z",
        "2026-02-15T24:00:00Z", "2026-02-15T24:00:01Z", "2025-08-31T23:59:59-02:00", "2025-09-01T01:00:00+02:00", "2050-01-01T23:59:59.5Z",
        "2050-01-01T23:59:59+14:00", "2026-02-15T10:00:60Z", "true", "PL", "DE", "EL", "GR", "XI", "ZZ", "EUR", "PLN", "XYZ", "np I", "np  I", " 23 ", "23", "zw",
        "9999999999", "1234567890", "0123456789", "1111111111\n", "a@b", "@", "a@b@c", "ab", "https://a.pl/?IPKSeF=123abcdefghij", "x\ty", "x  y", " x", "x ", "x\u00a0y", "\u0085x", "x\u2028", "zażółć gęślą jaźń",
        "S", "E", "Z", "AE", "K", "G", "O", "380", "381", "384", "389", "326", "M", "VAT", "FRE", "0208", "0225", "0002", "0088", "B1", "S1", "B8", "urn:cen.eu:en16931:2017", "KOR", "GTU_01", "999", "H87", "C62",
    };

    private readonly Random _random;

    public Mutator(int seed) => _random = new Random(seed);

    /// <summary>Returns the changed document and what was done.</summary>
    public (string Xml, string Change) Mutate(XDocument original, int changes = 1)
    {
        var document = new XDocument(original);
        var done = new List<string>();
        for (var i = 0; i < changes; i++) done.Add(Change(document));
        var text = new StringBuilder();
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true, NewLineHandling = NewLineHandling.Entitize }))
            document.Save(writer);
        return ("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + text, string.Join("; ", done));
    }

    private string Pick(string[] from) => from[_random.Next(from.Length)];

    private string Change(XDocument document)
    {
        var elements = document.Descendants().ToList();
        var leaves = elements.Where(e => !e.HasElements).ToList();
        var element = elements[_random.Next(elements.Count)];
        var leaf = leaves[_random.Next(leaves.Count)];
        var where = " " + Path(element);
        switch (_random.Next(22))
        {
            case 0 or 1 when element.Parent is not null:
                element.Remove();
                return "remove" + where;
            case 2 when element.Parent is not null:
                element.AddAfterSelf(new XElement(element));
                return "repeat" + where;
            case 3 when element.ElementsAfterSelf().FirstOrDefault() is { } next:
                next.Remove();
                element.AddBeforeSelf(next);
                return "swap" + where;
            case 4:
                element.Name = element.Name.Namespace + Pick(new[] { element.Name.LocalName + "X", "Nazwa", "NIP", "P_15", "ID", "Note" });
                return "rename" + where;
            case 5:
                element.Attribute("xmlns")?.Remove();
                element.Name = XName.Get(element.Name.LocalName, Pick(new[] { "", "urn:other" }));
                return "namespace" + where;
            case 6 when element.Parent is not null:
                var target = elements[_random.Next(elements.Count)];
                if (target == element || target.Ancestors().Contains(element)) break;
                element.Remove();
                target.Add(element);
                return "move" + where + " into " + Path(target);
            case 7:
                element.AddFirst(new XText(Pick(new[] { "x", " ", "\n", "\u00a0" })));
                return "text in" + where;
            case 8:
                element.AddFirst(new XComment("c"));
                return "comment in" + where;
            case 9 when element.HasAttributes:
                var attribute = element.Attributes().ElementAt(_random.Next(element.Attributes().Count()));
                if (attribute.IsNamespaceDeclaration) break;
                if (_random.Next(3) == 0) attribute.Remove();
                else attribute.Value = Pick(Values);
                return "attribute of" + where;
            case 10:
                switch (_random.Next(4))
                {
                    case 0: element.SetAttributeValue("extra", "1"); break;
                    case 1: element.SetAttributeValue(Xsi + "nil", Pick(new[] { "true", "false", "maybe" })); break;
                    case 2: element.SetAttributeValue(Xsi + "schemaLocation", "urn:x x.xsd"); break;
                    default: element.SetAttributeValue(XNamespace.Xml + "lang", "pl"); break;
                }
                return "new attribute on" + where;
            case 11:
                leaf.RemoveNodes();
                return "empty " + Path(leaf);
            case 12:
                leaf.Value = Long();
                return "long text in " + Path(leaf);
            case 13:
                leaf.Value += Pick(new[] { " ", "\n", "0", "x", "\u00a0", "Z", "\r", "\t" });
                return "append to " + Path(leaf);
            case 14:
                leaf.Value = Pick(new[] { " ", "\n", "0", "x", "-", "\t" }) + leaf.Value;
                return "prepend to " + Path(leaf);
            case 15 when leaf.Value.Length > 0:
                var chars = leaf.Value.ToCharArray();
                chars[_random.Next(chars.Length)] = Pick(new[] { "0", "9", "X", ".", "-", " " })[0];
                leaf.Value = new string(chars);
                return "one character of " + Path(leaf);
            case 16 when leaf.Value.Length > 1:
                leaf.ReplaceNodes(new XText(leaf.Value.Substring(0, 1)), new XCData(leaf.Value.Substring(1)));
                return "CDATA in " + Path(leaf);
            case 17:
                var other = leaves[_random.Next(leaves.Count)];
                (leaf.Value, other.Value) = (other.Value, leaf.Value);
                return "exchange " + Path(leaf) + " and " + Path(other);
        }
        leaf.Value = Pick(Values);
        return "value of " + Path(leaf);
    }

    // Lengths around the limits of the text types, with and without characters outside the BMP.
    private string Long()
    {
        var length = new[] { 14, 16, 17, 20, 21, 32, 33, 34, 35, 50, 51, 255, 256, 257, 512, 513, 3500, 3501 }[_random.Next(18)];
        return _random.Next(3) switch
        {
            0 => string.Concat(Enumerable.Repeat("\U0001F600", length)),
            1 => "\U0001F600" + new string('a', length - 1),
            _ => new string('a', length),
        };
    }

    private static string Path(XElement element) =>
        string.Join("/", element.AncestorsAndSelf().Reverse().Select(e => e.Name.LocalName));
}
