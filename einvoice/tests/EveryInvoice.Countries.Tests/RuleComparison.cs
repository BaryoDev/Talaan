using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Countries.Tests;

/// <summary>
/// Compares the French, Factur-X and Belgian rule sets with the reference: Xerces for the schema
/// and Saxon with the compiled rule files (XSLT) for the rules. For Peppol the XSLT was compiled in
/// the lab, for all others it comes from the publisher.
/// </summary>
[TestClass]
[TestCategory("Lab")]
public class RuleComparison
{
    private sealed record Reference(string Scenario, string Xsd, string[] Xslts);

    private const string UblXsd = "fr/UBL/1xsd_UBL2.1/maindoc/UBL-{0}-2.1.xsd";
    private const string D22B = "fr/CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B.xsd";

    [TestMethod]
    public void France()
    {
        string[] Fr(string folder, string rules, string syntax) =>
            new[] { $"fr/{folder}/2xslt/{rules}.xslt", $"fr/{folder}/2xslt/BR-FR-Flux2-Schematron-{syntax}.xslt" };
        var references = new List<Reference>
        {
            new("France CTC, EN 16931 (CII)", D22B, Fr("CII/EN16931", "EN16931-CII-validation", "CII")),
            new("France CTC, EXTENDED-CTC-FR (CII)", D22B, Fr("CII/EXTENDED-CTC-FR", "EXTENDED-CTC-FR-CII", "CII")),
            new("France CTC, Factur-X BASIC WL", "fr/Factur-X/BASICWL/1xsd/Factur-X_BASICWL.xsd", Fr("Factur-X/BASICWL", "FACTUR-X_BASIC-WL", "CII")),
            new("France CTC, Factur-X EXTENDED", "fr/Factur-X/EXTENDED/1xsd/Factur-X_EXTENDED.xsd", Fr("Factur-X/EXTENDED", "FACTUR-X_EXTENDED", "CII")),
        };
        foreach (var root in new[] { "Invoice", "CreditNote" })
        {
            references.Add(new($"France CTC, EN 16931 (UBL {root})", string.Format(UblXsd, root), Fr("UBL/EN16931", "EN16931-UBL-validation", "UBL")));
            references.Add(new($"France CTC, EXTENDED-CTC-FR (UBL {root})", string.Format(UblXsd, root), Fr("UBL/EXTENDED-CTC-FR", "EXTENDED-CTC-FR-UBL", "UBL")));
        }
        Compare("fr", FrenchRules.Load(Lab.Require("rules")), references);
    }

    [TestMethod]
    [DataRow("2.5.2", "2.5.2_1.09.2")]
    [DataRow("2.6", "2.6_1.10.0")]
    public void FacturX(string version, string folder)
    {
        var references = new[] { ("MINIMUM", "minimum", "MINIMUM"), ("BASIC WL", "basicwl", "BASIC-WL"), ("BASIC", "basic", "BASIC"), ("EN 16931", "en16931", "EN16931"), ("EXTENDED", "extended", "EXTENDED") }
            .Select(p => new Reference("ZUGFeRD / Factur-X " + p.Item1, $"facturx/{folder}/xsd/{p.Item2}/FACTUR-X_{p.Item3}.xsd", new[] { $"facturx/{folder}/xslt/FACTUR-X_{p.Item3}.xslt" }));
        Compare("facturx-" + version, version == "2.6" ? FacturXRules.Version2_6 : FacturXRules.Version2_5_2, references);
    }

    [TestMethod]
    public void BelgiumUblBe() => Compare("ubl.be", BelgianRules.LoadUblBe(Lab.Require("rules")),
        new[] { "Invoice", "CreditNote" }.Select(r => new Reference($"UBL.BE 1.31 (UBL {r})", string.Format(UblXsd, r), new[] { "be/ubl.be-1.31/GLOBALUBL.BE.xslt" })),
        f => f.Contains("/be/"));

    [TestMethod]
    [DataRow("3.0.22")]
    [DataRow("3.1.0")]
    public void BelgiumPeppol(string version) => Compare("peppol-" + version, BelgianRules.LoadPeppol(Lab.Require("rules"), version),
        new[] { "Invoice", "CreditNote" }.Select(r => new Reference($"Peppol BIS Billing 3 (UBL {r})", string.Format(UblXsd, r),
            new[] { $"peppol/{version}/xslt/CEN-EN16931-UBL.xslt", $"peppol/{version}/xslt/PEPPOL-EN16931-UBL.xslt" })));

    private static void Compare(string name, RuleSet rules, IEnumerable<Reference> references, Func<string, bool>? only = null)
    {
        var differences = new List<string>();
        var totals = (Files: 0, Verdict: 0, Findings: 0, Messages: 0, Valid: 0, Aborted: 0);
        var samples = Samples(only);
        foreach (var reference in references)
        {
            var scenario = rules.Scenarios.Single(s => s.Name == reference.Scenario);
            // Saxon does not know the schema result, so compare the way the command line runs a
            // named rule set: with the rules even after a schema error.
            if (!scenario.SchematronAfterSchemaFailure)
                scenario = new Scenario(scenario.Name, scenario.Matches) { Schema = scenario.Schema, SchemaInfo = scenario.SchemaInfo, Schematrons = scenario.Schematrons, SchematronAfterSchemaFailure = true };
            var work = Lab.WorkFolder(Path.Combine(name, Regex.Replace(reference.Scenario, "[^A-Za-z0-9.]+", "-")));
            var changes = Write(work, samples.Where(s => scenario.Matches(s.Document)).ToList());
            if (changes.Count == 0) { Console.WriteLine($"{reference.Scenario}: no open sample"); continue; }
            var list = Path.Combine(work, "list.txt");
            File.WriteAllLines(list, changes.Keys);
            Lab.Java(Lab.Oracle("XercesOracle.java"), Path.Combine(Lab.Rules, reference.Xsd), work, list, Path.Combine(work, "xerces.txt"));
            Lab.Saxon(string.Join(",", reference.Xslts.Select(x => Path.Combine(Lab.Rules, x))), list, Path.Combine(work, "saxon.jsonl"));

            var schema = File.ReadLines(Path.Combine(work, "xerces.txt")).Select(l => l.Split('\t')).ToDictionary(p => p[1], p => p[0] == "valid" ? null : p[2]);
            var count = (Files: 0, Verdict: 0, Findings: 0, Messages: 0, Valid: 0, Aborted: 0);
            var gate = new object();
            Parallel.ForEach(File.ReadLines(Path.Combine(work, "saxon.jsonl")), new ParallelOptions { MaxDegreeOfParallelism = 3 }, line =>
            {
                using var json = JsonDocument.Parse(line);
                var file = json.RootElement.GetProperty("file").GetString()!;
                var error = json.RootElement.GetProperty("error").GetString();
                var expected = json.RootElement.GetProperty("findings").EnumerateArray()
                    .Select(f => (Id: f.GetProperty("id").GetString() is { Length: > 0 } id ? id : "UNSPECIFIC", Severity: f.GetProperty("severity").GetString(), Text: Squeeze(f.GetProperty("message").GetString()!))).ToList();
                var valid = schema[file] is null && error is null && !expected.Any(f => f.Severity == "error");

                var result = ScenarioRunner.Run(scenario, InvoiceDocument.FromBytes(File.ReadAllBytes(file)), advisory: false);
                var ours = result.Findings.Where(f => !f.IsFormatError)
                    .Select(f => (Id: f.RuleId, Severity: (string?)(f.Severity switch { Severity.Fatal or Severity.Error => "error", Severity.Warning => "warning", _ => "information" }), Text: Squeeze(f.Message))).ToList();
                var ids = Differences(expected.Select(f => f.Id + " " + f.Severity), ours.Select(f => f.Id + " " + f.Severity));
                var texts = Differences(expected.Select(f => f.Id + " " + f.Text), ours.Select(f => f.Id + " " + f.Text));
                var sameSchema = schema[file] is null == result.SchemaValid;
                var sameError = error is null == result.Error is null;
                // Saxon may stop a whole rule file at a value it cannot convert, for example a date
                // that is not one, where our engine reports the failed rule and goes on. That is
                // accepted when both reject the file and nothing Saxon found is missing here.
                var aborted = error is not null && !result.IsValid && sameSchema && (ids.Length > 0 || !sameError) 
                    && !Balance(expected.Select(f => f.Id + " " + f.Severity + " " + f.Text), ours.Select(f => f.Id + " " + f.Severity + " " + f.Text)).Any(b => b.Value < 0);
                lock (gate)
                {
                    count.Files++;
                    if (aborted) count.Aborted++;
                    if (valid) count.Valid++;
                    if (valid == result.IsValid) count.Verdict++;
                    if (ids.Length == 0 && sameSchema && sameError) count.Findings++;
                    if (texts.Length == 0) count.Messages++;
                    if (aborted) return;
                    if (valid == result.IsValid && ids.Length == 0 && sameSchema && sameError && texts.Length == 0) return;
                    differences.Add($"{(valid == result.IsValid ? "" : "VERDICT ")}{file} [{changes[file]}]{(sameSchema ? "" : " schema: " + (schema[file] ?? "valid") + " | ours " + result.FormatErrors.FirstOrDefault()?.Message)}"
                        + $"{(sameError ? "" : $" error: {error} | ours {result.Error}")} {(ids.Length > 0 ? ids : texts)}");
                }
            });
            Console.WriteLine($"{reference.Scenario}: {count.Files} files, {count.Valid} valid, {count.Verdict} same verdict, {count.Findings} same findings, {count.Messages} same messages, {count.Aborted} where only the reference stopped early");
            totals = (totals.Files + count.Files, totals.Verdict + count.Verdict, totals.Findings + count.Findings, totals.Messages + count.Messages, totals.Valid + count.Valid, totals.Aborted + count.Aborted);
        }
        Console.WriteLine($"{name}: {totals.Files} files, {totals.Valid} valid, {totals.Verdict} same verdict, {totals.Findings} same findings, {totals.Messages} same messages, {totals.Aborted} where only the reference stopped early");
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(Lab.WorkFolder(Path.Combine(name, "x")))!, "differences.txt"), differences);
        Assert.IsEmpty(differences, string.Join("\n", differences.Take(15)));
    }

    private static string Squeeze(string text) => string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Differences(IEnumerable<string> expected, IEnumerable<string> ours) =>
        string.Join(", ", Balance(expected, ours).Select(b => $"{b.Value:+0;-0} {b.Key}"));

    // What only one side has: below zero for the reference, above zero for us.
    private static IEnumerable<KeyValuePair<string, int>> Balance(IEnumerable<string> expected, IEnumerable<string> ours)
    {
        var balance = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in expected) balance[e] = balance.GetValueOrDefault(e) - 1;
        foreach (var o in ours) balance[o] = balance.GetValueOrDefault(o) + 1;
        return balance.Where(b => b.Value != 0);
    }

    // Open invoices, each distinct content once. PDFs count with the XML inside them.
    private static List<(string File, byte[] Bytes, InvoiceDocument Document)> Samples(Func<string, bool>? only)
    {
        var root = Lab.Require("open");
        var found = new List<(string, byte[], InvoiceDocument)>();
        var seen = new HashSet<string>();
        foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var isPdf = file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
            if ((!isPdf && !file.EndsWith(".xml")) || only?.Invoke(file) == false) continue;
            try
            {
                var bytes = File.ReadAllBytes(file);
                if (isPdf) bytes = EmbeddedInvoice.Extract(bytes).Xml;
                if (seen.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)))) found.Add((file, bytes, InvoiceDocument.FromBytes(bytes)));
            }
            catch (Exception e) when (e is InvalidDataException or UnreadableDocumentException) { Console.WriteLine(file + ": " + e.Message); }
        }
        // There are few open credit notes, so each UBL invoice is also turned into one.
        foreach (var (file, bytes, document) in found.Where(f => f.Item3.RootName == "Invoice" && f.Item3.RootNamespace == En16931Files.UblInvoiceNamespace).ToList())
        {
            var credit = Encoding.UTF8.GetBytes(CreditNote(XDocument.Load(new MemoryStream(bytes))));
            found.Add((file + " as credit note", credit, InvoiceDocument.FromBytes(credit)));
        }
        return found;
    }

    private static string CreditNote(XDocument invoice)
    {
        XNamespace from = En16931Files.UblInvoiceNamespace, to = En16931Files.UblCreditNoteNamespace;
        invoice.Root!.Attributes().Where(a => a.IsNamespaceDeclaration && a.Value == from.NamespaceName).ToList().ForEach(a => a.Value = to.NamespaceName);
        invoice.Root.Elements().Where(e => e.Name.LocalName is "DueDate" or "ProjectReference").Remove();
        foreach (var e in invoice.Descendants().ToList())
            e.Name = (e.Name.Namespace == from ? to : e.Name.Namespace) + (e.Name.LocalName switch
            {
                "Invoice" => "CreditNote", "InvoiceTypeCode" => "CreditNoteTypeCode", "InvoiceLine" => "CreditNoteLine",
                "InvoicedQuantity" => "CreditedQuantity", var other => other,
            });
        return invoice.ToString(SaveOptions.DisableFormatting);
    }

    private static Dictionary<string, string> Write(string work, List<(string File, byte[] Bytes, InvoiceDocument Document)> samples)
    {
        var files = new Dictionary<string, string>();
        if (samples.Count == 0) return files;
        var trees = samples.Select(s => XDocument.Load(new MemoryStream(s.Bytes), LoadOptions.PreserveWhitespace)).ToList();
        for (var i = 0; i < samples.Count; i++)
        {
            var file = Path.Combine(work, $"s{i:D4}.xml");
            File.WriteAllBytes(file, samples[i].Bytes);
            files[file] = Path.GetFileName(samples[i].File);
        }
        var random = new Random(Lab.Seed);
        for (var i = 0; i < Lab.Mutations; i++)
        {
            var (xml, change) = new Mutator(random.Next()).Mutate(trees[i % trees.Count], 1 + i % 3);
            var file = Path.Combine(work, $"m{i:D5}.xml");
            File.WriteAllText(file, xml, new UTF8Encoding(false));
            files[file] = change;
        }
        return files;
    }
}
