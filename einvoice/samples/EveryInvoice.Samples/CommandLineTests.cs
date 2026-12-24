using System.Diagnostics;
using System.Text.RegularExpressions;

namespace EveryInvoice.Samples;

/// <summary>Runs the commands in cli/*.txt and compares what they print.</summary>
[TestClass]
public class CommandLineTests
{
    public static IEnumerable<object[]> Files() =>
        Directory.GetFiles(DocumentationTests.Source("cli"), "*.txt").Order(StringComparer.Ordinal).Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    [TestMethod]
    [DynamicData(nameof(Files))]
    public void PrintsWhatTheGuideShows(string name)
    {
        var path = DocumentationTests.Source($"cli/{name}.txt");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n").TrimEnd();
        using var folder = new WorkFolder();
        File.WriteAllText("invoice.xml", InvoiceSamples.CreateXml());
        File.WriteAllText("no-reference.xml", InvoiceSamples.CreateXml(i => i.ReferenceOrderNo = null));
        File.WriteAllText("bad-format.xml", InvoiceSamples.CreateXml().Replace("cbc:IssueDate>", "cbc:IssuedOn>"));
        PdfSamples.CreatePlainPdf("plain.pdf");
        s2industries.ZUGFeRD.PDF.InvoicePdfProcessor.SaveToPdf("invoice.pdf", s2industries.ZUGFeRD.ZUGFeRDVersion.Version23,
            s2industries.ZUGFeRD.Profile.Comfort, s2industries.ZUGFeRD.ZUGFeRDFormats.CII, "plain.pdf", InvoiceSamples.CreateInvoice());
        File.WriteAllLines("list.txt", new[] { "invoice.xml", "no-reference.xml" });

        var actual = new List<string>();
        foreach (var line in expected.Split('\n').Where(l => l.StartsWith("$ ", StringComparison.Ordinal)))
        {
            actual.Add(line);
            actual.Add(Run(line[2..]));
        }
        var text = string.Join("\n", actual.Where(a => a.Length > 0)).TrimEnd();
        if (DocumentationTests.Update) File.WriteAllText(path, text + "\n");
        else Assert.AreEqual(expected, text, "Set UPDATE_DOCS=1 to accept the new output.");
    }

    private static string Run(string command)
    {
        var words = Regex.Matches(command, "\"([^\"]*)\"|\\S+").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Value).ToArray();
        if (words[0] == "cat") return File.ReadAllText(words[1]).ReplaceLineEndings("\n").TrimEnd();
        Assert.AreEqual("everyinvoice", words[0]);
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "EveryInvoice.Cli.dll"));
        foreach (var word in words.Skip(1)) start.ArgumentList.Add(word);
        start.Environment["EVERYINVOICE_RULES"] = Path.GetFullPath("no-rules-here");
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (output + error.Result).ReplaceLineEndings("\n").TrimEnd();
    }
}
