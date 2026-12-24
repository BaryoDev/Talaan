using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Rules;

namespace EveryInvoice.Validation.Tests;

/// <summary>
/// 400 generated invoices with the results of the official KoSIT validator 1.6.3 and its XRechnung
/// configuration of 2026-08-31. eng/oracle makes the same comparison with any number of files.
/// </summary>
[TestClass]
public class OfficialResultTests
{
    private sealed record Official(string file, bool valid, string? scenario, bool schemaValid, string[] findings);

    [TestMethod]
    public void SameResultAsTheOfficialValidatorFromManyThreads()
    {
        using var zip = ZipFile.OpenRead(TestFiles.PathOf("generated.zip"));
        var files = zip.Entries.ToDictionary(e => e.Name, Read);
        var expected = Encoding.UTF8.GetString(files["official.jsonl"]).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => JsonSerializer.Deserialize<Official>(l)!).ToList();
        Assert.AreEqual(400, expected.Count);

        // One checker for all threads.
        var checker = new InvoiceChecker(GermanRules.Current);
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(expected, new ParallelOptions { MaxDegreeOfParallelism = 8 }, e =>
        {
            var result = checker.Check(new MemoryStream(files[e.file], false));
            var findings = result.Findings.Where(f => !f.IsFormatError && !f.IsAdvisory).Select(f =>
                $"{f.RuleId}|{(f.Severity == Severity.Warning ? "warning" : f.Severity == Severity.Information ? "information" : "error")}|{f.Location}|{ShortHash(f.Message)}").OrderBy(f => f, StringComparer.Ordinal);
            if (result.IsValid != e.valid || result.Scenario != e.scenario || (e.scenario is not null && result.SchemaValid != e.schemaValid)
                || !findings.SequenceEqual(e.findings.Select(f => f.Replace("|fatal|", "|error|")).OrderBy(f => f, StringComparer.Ordinal)))
                wrong.Add(e.file);
        });
        Assert.AreEqual(0, wrong.Count, string.Join(", ", wrong.Order()));
    }

    [TestMethod]
    public void RuleFilesArePackedUnmodified()
    {
        var expected = File.ReadLines(TestFiles.PathOf("rule-files.sha256")).Where(l => !l.StartsWith('#')).Order().ToList();
        var actual = new List<string>();
        foreach (var (name, type) in new[] { ("EN16931", typeof(En16931Rules)), ("Germany", typeof(GermanRules)), ("FacturX", typeof(FacturXRules)) })
        {
            using var zip = new ZipArchive(type.Assembly.GetManifestResourceStream("rules.zip")!);
            actual.AddRange(zip.Entries.Select(e => $"{Convert.ToHexString(SHA256.HashData(Read(e))).ToLowerInvariant()}  {name}/{e.FullName}"));
        }
        CollectionAssert.AreEqual(expected, actual.Order().ToList());
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var copy = new MemoryStream();
        using (var stream = entry.Open()) stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static string ShortHash(string message)
    {
        // Only the words count, as in the comparison script.
        var words = string.Join(' ', message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(words))).ToLowerInvariant()[..12];
    }
}

internal static class TestFiles
{
    public static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
    public static string Text(string name) => File.ReadAllText(PathOf(name));
}
