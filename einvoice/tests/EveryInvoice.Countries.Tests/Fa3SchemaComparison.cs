using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Ksef;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Countries.Tests;

/// <summary>Compares our FA(3) schema verdict with the Xerces that ships with Java.</summary>
[TestClass]
[TestCategory("Lab")]
public class Fa3SchemaComparison
{
    private const string Ns = "http://crd.gov.pl/wzor/2025/06/25/13775/";

    [TestMethod]
    public void SameVerdictAsXerces()
    {
        var official = Lab.Require("rules/pl/fa3-official");
        var work = Lab.WorkFolder("fa3-xsd");
        var files = Lab.XmlFiles("open/pl").ToList();
        var samples = files.Where(f => f.Contains("/fa3/")).Select(f => XDocument.Load(f, LoadOptions.PreserveWhitespace)).ToList();

        var random = new Random(Lab.Seed);
        var generator = new SchemaInstances(LoadSchemas(), Value);
        var changes = new Dictionary<string, string>();
        for (var i = 0; i < Lab.Mutations; i++)
        {
            string xml, change;
            var mutator = new Mutator(random.Next());
            // A third generated from the schema, the rest changed samples or changed generated files.
            var basis = i % 3 == 0 ? samples[i / 3 % samples.Count] : generator.Create(new XmlQualifiedName("Faktura", Ns), random.Next());
            if (i % 3 == 1) (xml, change) = ("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + basis, "generated");
            else (xml, change) = mutator.Mutate(basis, 1 + (i % 5 == 0 ? 1 : 0));
            var file = Path.Combine(work, $"m{i:D6}.xml");
            File.WriteAllText(file, xml, new UTF8Encoding(false));
            files.Add(file);
            changes[file] = change;
        }

        // Xerces needs minutes and gigabytes for maxOccurs="50000", so the reference counts that one
        // element (DaneFaKorygowanej) without a limit.
        var main = File.ReadAllText(Path.Combine(official, Fa3SchemaFiles.Entry));
        Assert.HasCount(2, main.Split("maxOccurs=\"50000\""));
        File.WriteAllText(Path.Combine(work, "fa3.xsd"), main.Replace("maxOccurs=\"50000\"", "maxOccurs=\"unbounded\""));
        string[] Xerces(string xsd, IEnumerable<string> list)
        {
            File.WriteAllLines(Path.Combine(work, "list.txt"), list);
            Lab.Java(Lab.Oracle("XercesOracle.java"), Path.Combine(work, xsd), Path.Combine(official, "bazowe"),
                Path.Combine(work, "list.txt"), Path.Combine(work, "xerces.txt"));
            return File.ReadAllLines(Path.Combine(work, "xerces.txt"));
        }
        var reference = Xerces("fa3.xsd", files);

        var schema = new SchemaStep(new Fa3SchemaFiles(), Fa3SchemaFiles.Entry);
        int valid = 0, same = 0;
        var differences = new List<(string File, string Text)>();
        foreach (var line in reference)
        {
            var parts = line.Split('\t');
            var expected = parts[0] == "valid";
            if (expected) valid++;
            string? ours;
            try
            {
                var findings = schema.Validate(InvoiceDocument.FromBytes(File.ReadAllBytes(parts[1])));
                ours = findings.Count == 0 ? null : findings[0].Location!.Split('}')[^1] + " " + findings[0].Message.Replace(Ns, "");
            }
            catch (UnreadableDocumentException e) { ours = "not readable: " + e.Message; }
            if (ours is null == expected) same++;
            else differences.Add((parts[1], $"{parts[1]} [{changes.GetValueOrDefault(parts[1])}] Xerces: {parts[0]} {parts[2]} | ours: {ours ?? "valid"}"));
        }
        // Xerces counts wrongly when an element with a high maxOccurs is repeated inside another
        // one: it calls a complete BlokDanych incomplete. Without the limits of 1000 and more,
        // which none of these files reaches, it gives the verdict the schema asks for.
        var counterBug = 0;
        var suspects = differences.Where(d => d.Text.Contains("cvc-complex-type.2.4.b") && d.Text.EndsWith("ours: valid")).Select(d => d.File).ToList();
        if (suspects.Count > 0)
        {
            File.WriteAllText(Path.Combine(work, "fa3-nolimit.xsd"), Regex.Replace(main, "maxOccurs=\"[0-9]{4,}\"", "maxOccurs=\"unbounded\""));
            var valid2 = Xerces("fa3-nolimit.xsd", suspects).Select(l => l.Split('\t')).Where(p => p[0] == "valid").Select(p => p[1]).ToHashSet();
            counterBug = differences.RemoveAll(d => valid2.Contains(d.File));
        }
        Console.WriteLine($"{files.Count} files, {valid} valid for Xerces, {same} same verdict, {counterBug} Xerces counter bug, {differences.Count} unexplained");
        File.WriteAllLines(Path.Combine(work, "differences.txt"), differences.Select(d => d.Text));
        Assert.IsEmpty(differences, $"{same}/{files.Count} same. " + string.Join("\n", differences.Take(20).Select(d => d.Text)));
    }

    private static XmlSchemaSet LoadSchemas()
    {
        var files = new Fa3SchemaFiles();
        var set = new XmlSchemaSet { XmlResolver = new RuleFileResolver(files) };
        set.Add(null, XmlReader.Create(files.Open(Fa3SchemaFiles.Entry), null, RuleFileResolver.Base + Fa3SchemaFiles.Entry));
        set.Compile();
        return set;
    }

    // Plausible values for each type of the FA(3) schema.
    private static string Value(XmlSchemaSimpleType type, Random random)
    {
        string Pick(params string[] from) => from[random.Next(from.Length)];
        for (XmlSchemaType? t = type; t is not null; t = t.BaseXmlSchemaType)
        {
            if (t is XmlSchemaSimpleType { Content: XmlSchemaSimpleTypeRestriction r })
            {
                var allowed = r.Facets.OfType<XmlSchemaEnumerationFacet>().Select(f => f.Value!).ToArray();
                if (allowed.Length > 0) return Pick(allowed);
                var pattern = r.Facets.OfType<XmlSchemaPatternFacet>().FirstOrDefault()?.Value ?? "";
                if (pattern.StartsWith("(https?)")) return Pick("https://abc.pl/x?IPKSeF=123abcDEF4567", "http://a.b.pl:80?x=1&IPKSeF=123abcDEF4567&y#z", "https://abc.pl/x");
                if (pattern.StartsWith("[0-9]{3}")) return "123abcDEF4567";
            }
            switch (t.QualifiedName.Name)
            {
                case "TNrNIP": return Pick("9999999999", "1111111111", "5260250274", "1000000000");
                case "TNIPIdWew": return Pick("9999999999-12345", "1111111111-1234");
                case "TNumerKSeF": return Pick("9999999999-20230908-8BEF280C8D35-4D", "9999999999-20230908-8BEF28-0C8D35-4D", "M123456789-20260230-000000-FFFFFF-00", "9999999999-20230908-76B2B580D4DC-8g");
                case "TKwotowy": return Pick("0", "1666.66", "-383.3", "9999999999999999.99", "-0", "0.05", "1.10");
                case "TKwotowy2": return Pick("0", "1626.01", "0.12345678", "99999999999999.99999999", "-5");
                case "TIlosci": return Pick("0", "1", "4.123456", "9999999999999999.123456", "-2");
                case "TProcentowy": return Pick("0", "50", "33.333333", "100", "100.0", "0050", "+7");
                case "TDataCzas": return Pick("2026-02-01T00:00:00Z", "2026-02-01T00:00:00", "2026-02-01T12:30:15.123+01:00", "2050-01-01T23:59:59Z", "2025-09-01T00:00:00");
                case "TData": case "TDataT": case "TDataU": return Pick("2026-02-15", "2016-07-01", "2050-01-01", "2024-02-29");
                case "TNrVatUE": return Pick("DE123", "+*1", "999999999");
                case "TNrRB": return Pick("73111111111111111111111111", "DE89 3704 0044 0532 0130 00");
                case "SWIFT_Type": return Pick("ABCDPLPW", "ABCDPLPWXXX");
                case "TAdresEmail": return Pick("a@b.pl", "jan@kowalski.pl", "x@@y");
                case "TNrKRS": return "0000099999";
                case "TNrREGON": return Pick("999999999", "99999999999999");
                case "TNaturalny": return Pick("1", "17", "99999999999999", "007");
                case "TNumerTelefonu": return "+48 667 444 555";
                case "TGLN": return "5900000000000";
                case "TZnakowy20": return Pick("5900000000000", "a");
            }
            if (t.QualifiedName is { Name: "integer", Namespace: XmlSchema.Namespace }) return Pick("0", "14", "-3", "123456789012345678901234567890123456789");
        }
        return Pick("abc", "ul. Kwiatowa 1 m. 2", "zażółć gęślą jaźń", "a b", "ł", "9");
    }
}
