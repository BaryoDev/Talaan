using System.Globalization;
using System.Xml;

namespace EveryInvoice.Differential;

/// <summary>Makes broken invoices out of good ones: a few random changes each, repeatable by seed.</summary>
internal static class Mutator
{
    private static readonly string[] Numbers =
    {
        "0", "-0", "0.00", "-0.00", "+0", "0E0", "1", "-1", "+5", "100.005", "100.0050", "0.005", "0.015", "1.005", "2.675", "-2.675", "99999999999999999999999999.99",
        "0.00000000000000000000001", "1E2", "1e2", "1.5E-3", "INF", "-INF", "NaN", "abc", "", " ", " 12.50 ", "\n7\t", "1,5", "1.2.3", ".5", "5.", "--1",
        "0x10", "1 000", "123456789012345678901234567890.123456789", "1000000", "999999.995", "0.1", "0.3", "33.333333333333333333", "1E400", "\uFF11\uFF12",
    };

    private static readonly string[] Dates =
    {
        "2024-02-29", "2023-02-29", "2024-13-01", "2024-1-1", "20240101", "2024-01-01Z", "2024-01-01+02:00", "0000-01-01", "-0001-01-01", "2024-01-01T00:00:00",
        "9999-12-31", " 2024-06-30 ", "", "today", "24-01-01", "12024-01-01", "20241301", "202401",
    };

    private static readonly string[] Codes =
    {
        "EUR", "USD", "HUF", "DKK", "XXX", "eur", "S", "Z", "E", "AE", "K", "G", "O", "L", "M", "B", "s", "VAT", "vat", "FC",
        "380", "381", "326", "384", "389", "751", "875", "999", "58", "30", "59", "48", "57", "10", "1", "42", "102",
        "DE", "NO", "DK", "SE", "IT", "NL", "GR", "EL", "IS", "BE", "FR", "PL", "LU", "SK", "ZZ", "de", "C62", "XPP", "KGM", "HUR", "ZZZ",
        "0088", "0184", "0192", "0208", "9930", "0204", "EM", "0002", "0007", "0151", "0240", "9999", "true", "false", "0", "CVD", "XR01", "S E", " S ", "S\n",
        "urn:cen.eu:en16931:2017",
        "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0",
        "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0",
        "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0",
        "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#compliant#urn:xeinkauf.de:kosit:xrechnung:cvd_0.9",
        "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0",
        "DE123456789", "DE75512108001245126199", "DE00512108001245126199", "NO123456785MVA", "7300010000001", "7300010000002",
        "1234567891231", "987654325", "0208:0123456749", "0123456749", "5512345678", "SE556703748501", "IT12345670017", "RSSMRA85T10A562S", "ABCDEF", "51824753556",
        "a@b.de", "a@b", "@", "a b@c.de", "+49 123 456", "12", "http://x.y/z", "application/pdf", "text/html",
        "#SKONTO#TAGE=14#PROZENT=2.00#\n", "#SKONTO#TAGE=14#PROZENT=2.0#", "#SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=100.00#\n",
        "\u00DF", "\uFB01", "\u0130", "\u00C4\u00D6\u00DC", "\U0001F600", "  ", "\u00A0", "a\u00A0b",
        "1|01/01/2024|3|4|5|6|7|8", "111111111|31/12/2023|0|1.1|A|1",
    };

    private static readonly string[] AttributeNames = { "schemeID", "currencyID", "listID", "unitCode", "format", "mimeCode", "name", "languageID" };

    public static void Run(string inDir, string outDir, int count, int seed)
    {
        Directory.CreateDirectory(outDir);
        string[] files = Directory.GetFiles(inDir, "*.xml").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        var random = new Random(seed);
        var settings = new XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), NewLineHandling = NewLineHandling.Entitize };
        for (int i = 0; i < count; i++)
        {
            string file = files[random.Next(files.Length)];
            var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            doc.Load(file);
            int changes = 1 + random.Next(random.Next(2) == 0 ? 2 : 8);
            for (int k = 0; k < changes; k++) Change(doc, random);
            using XmlWriter w = XmlWriter.Create(Path.Combine(outDir, $"m{i:00000}-{Path.GetFileNameWithoutExtension(file)}.xml"), settings);
            doc.Save(w);
        }
    }

    private static T Pick<T>(T[] from, Random r) => from[r.Next(from.Length)];

    private static void Change(XmlDocument doc, Random r)
    {
        XmlElement[] all = doc.DocumentElement!.GetElementsByTagName("*").Cast<XmlElement>().ToArray();
        if (all.Length == 0) return;
        XmlElement e = Pick(all, r);
        XmlElement[] leaves = all.Where(x => !x.ChildNodes.OfType<XmlElement>().Any()).ToArray();
        XmlElement[] numeric = leaves.Where(x => decimal.TryParse(x.InnerText, NumberStyles.Number, CultureInfo.InvariantCulture, out _)).ToArray();
        XmlElement[] withAttributes = all.Where(x => x.Attributes.Cast<XmlAttribute>().Any(IsData)).ToArray();
        XmlElement leaf = leaves.Length == 0 ? e : Pick(leaves, r);
        switch (r.Next(17))
        {
            case 0:
                e.ParentNode!.RemoveChild(e);
                break;
            case 1:
                e.ParentNode!.InsertAfter(e.CloneNode(true), e);
                break;
            case 2 or 3:
                leaf.InnerText = Value(leaf, r);
                break;
            case 4 when numeric.Length != 0:
                Pick(numeric, r).InnerText = Pick(Numbers, r);
                break;
            case 5 or 6 when numeric.Length != 0:
            {
                XmlElement n = Pick(numeric, r);
                decimal d = decimal.Parse(n.InnerText, NumberStyles.Number, CultureInfo.InvariantCulture);
                if (Math.Abs(d) > 1e20m) break;
                decimal[] steps = { 0.01m, -0.01m, 0.005m, 0.004m, 0.02m, -0.02m, 0.5m, 0.0000001m, 1m, 0.03m, -d * 2 };
                n.InnerText = (d + Pick(steps, r)).ToString(CultureInfo.InvariantCulture);
                break;
            }
            case 7:
                leaf.InnerText = Pick(Codes, r);
                break;
            case 8 when withAttributes.Length != 0:
                Pick(Pick(withAttributes, r).Attributes.Cast<XmlAttribute>().Where(IsData).ToArray(), r).Value = Pick(Codes, r);
                break;
            case 9 when withAttributes.Length != 0:
            {
                XmlElement x = Pick(withAttributes, r);
                x.Attributes.Remove(x.Attributes.Cast<XmlAttribute>().First(IsData));
                break;
            }
            case 10:
                leaf.SetAttribute(Pick(AttributeNames, r), Pick(Codes, r));
                break;
            case 11:
                leaf.InnerText = "";
                break;
            case 12:
                leaf.InnerText = "\n   " + leaf.InnerText + "  \t";
                break;
            case 13:
            {
                XmlElement other = Pick(all, r);
                other.ParentNode!.InsertBefore(e.CloneNode(true), other);
                break;
            }
            case 14:
                leaf.InnerText = Pick(leaves.Length == 0 ? all : leaves, r).InnerText;
                break;
            case 15:
            {
                XmlElement[] same = all.Where(x => x.Name == leaf.Name && !ReferenceEquals(x, leaf)).ToArray();
                if (same.Length != 0) leaf.InnerText = Pick(same, r).InnerText;
                break;
            }
            case 16 when r.Next(2) == 0:
                e.PrependChild(doc.CreateComment(" x "));
                break;
            default:
                leaf.AppendChild(doc.CreateComment("c"));
                leaf.AppendChild(doc.CreateTextNode(Pick(new[] { "", "0", "X" }, r)));
                break;
        }
    }

    private static bool IsData(XmlAttribute a) => a.NamespaceURI != "http://www.w3.org/2000/xmlns/";

    private static string Value(XmlElement leaf, Random r)
    {
        string name = leaf.LocalName;
        if (name.Contains("Date") || leaf.ParentNode!.LocalName.Contains("Date")) return Pick(Dates, r);
        if (name.Contains("Amount") || name.Contains("Percent") || name.Contains("Quantity") || name.Contains("Numeric")) return Pick(Numbers, r);
        return Pick(Codes, r);
    }
}
