using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Cli;

namespace EveryInvoice.Validation.Tests;

[TestClass]
[DoNotParallelize] // Console output is shared.
public class CommandLineTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("everyinvoice").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, true);

    private static (int Exit, string Output, string Error) Run(params string[] args)
    {
        var (oldOut, oldError) = (Console.Out, Console.Error);
        using var output = new StringWriter();
        using var error = new StringWriter();
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            return (Program.Run(args), output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(oldOut);
            Console.SetError(oldError);
        }
    }

    [TestMethod]
    public void ABatchHasOneLinePerInputLineInOrder()
    {
        var inputs = new[] { TestFiles.PathOf("ubl.xml"), "/does/not/exist.xml", TestFiles.PathOf("cii.xml"), TestFiles.PathOf("pdf/plain.pdf"), TestFiles.PathOf("pdf/AES-256-password.pdf"), TestFiles.PathOf("ubl.xml") };
        var (list, output) = (Path.Combine(_folder, "list"), Path.Combine(_folder, "out.jsonl"));
        File.WriteAllLines(list, inputs);
        Assert.AreEqual(1, Run("validate", "--batch", list, "--out", output).Exit);

        var lines = File.ReadAllLines(output).Select(l => JsonDocument.Parse(l).RootElement).ToList();
        CollectionAssert.AreEqual(inputs, lines.Select(l => l.GetProperty("file").GetString()).ToList());
        CollectionAssert.AreEqual(new[] { true, false, true, false, false, true }, lines.Select(l => l.GetProperty("valid").GetBoolean()).ToList());
        foreach (var line in lines)
            CollectionAssert.AreEqual(new[] { "file", "valid", "scenario", "schemaValid", "findings", "error" }, line.EnumerateObject().Select(p => p.Name).ToList());
        StringAssert.Contains(lines[4].GetProperty("error").GetString(), "password");
    }

    [TestMethod]
    public void TheReportSaysWhatWasCheckedInBothLanguages()
    {
        var (exit, english, _) = Run("validate", TestFiles.PathOf("ubl.xml"));
        Assert.AreEqual(0, exit);
        StringAssert.Contains(english, "PASSED the rules listed below");
        StringAssert.Contains(english, "XRechnung");
        Assert.IsFalse(english.Contains("compliant", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(Run("validate", "--german", TestFiles.PathOf("ubl.xml")).Output, "BESTANDEN");
    }

    [TestMethod]
    public void ExtractWritesTheXml()
    {
        var list = Path.Combine(_folder, "list");
        File.WriteAllText(list, TestFiles.PathOf("pdf/plain.pdf") + "\n");
        Assert.AreEqual(0, Run("extract", "--batch", list, "--out-dir", _folder).Exit);
        CollectionAssert.AreEqual(File.ReadAllBytes(TestFiles.PathOf("pdf/embedded.xml")), File.ReadAllBytes(Path.Combine(_folder, "plain.pdf.xml")));
    }

    [TestMethod]
    [DataRow("nonsense")]
    [DataRow("validate")]
    [DataRow("validate", "--nonsense", "x")]
    [DataRow("validate", "--ruleset", "nonsense", "x.xml")]
    [DataRow("validate", "--rules", "/does/not/exist", "x.xml")]
    [DataRow("rules", "fetch", "nonsense")]
    public void MistakesAreExplained(params string[] args)
    {
        var (exit, _, error) = Run(args);
        Assert.AreEqual(2, exit);
        StringAssert.StartsWith(error, "everyinvoice: ");
        Assert.IsFalse(error.Contains("   at "));
    }

    [TestMethod]
    public void DownloadsNameSingleFilesAtAFixedVersionWithTheirHash()
    {
        Assert.AreEqual("fr-ctc-1.4.0.04", RuleCatalog.Find("fr")!.Id);
        foreach (var set in RuleCatalog.All)
        {
            StringAssert.Matches(set.BaseUrl, new("^https://raw\\.githubusercontent\\.com/[^/]+/[^/]+/[0-9a-f]{40}/"));
            Assert.AreNotEqual("", set.Terms);
            foreach (var file in set.Files)
            {
                StringAssert.Matches(file.Sha256, new("^[0-9a-f]{64}$"));
                StringAssert.Matches(file.Path, new("^(peppol|fr)/[A-Za-z0-9._/-]+$"));
                Assert.IsFalse(file.Path.Contains(".."));
            }
        }
    }

    [TestMethod]
    public void ExtractNeverReplacesAFileByAccident()
    {
        var pdf = TestFiles.PathOf("pdf/plain.pdf");
        var target = Path.Combine(_folder, "out.xml");
        File.WriteAllText(target, "mine");
        var (exit, _, error) = Run("extract", pdf, target);
        Assert.AreEqual(2, exit);
        StringAssert.Contains(error, "--force");
        Assert.AreEqual("mine", File.ReadAllText(target));
        Assert.AreEqual(0, Run("extract", pdf, target, "--force").Exit);
        CollectionAssert.AreEqual(File.ReadAllBytes(TestFiles.PathOf("pdf/embedded.xml")), File.ReadAllBytes(target));
    }

    [TestMethod]
    public void TwoPdfsOfTheSameNameInABatchAreReported()
    {
        var files = new[] { "a", "b" }.Select(d => Path.Combine(_folder, d, "x.pdf")).ToArray();
        foreach (var file in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.Copy(TestFiles.PathOf("pdf/plain.pdf"), file);
        }
        var list = Path.Combine(_folder, "list.txt");
        File.WriteAllLines(list, files);
        // A second run may replace the results of the first.
        for (var i = 0; i < 2; i++)
        {
            var (exit, _, error) = Run("extract", "--batch", list, "--out-dir", Path.Combine(_folder, "out"));
            Assert.AreEqual(1, exit);
            StringAssert.StartsWith(error, files[1] + ": not extracted");
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(_folder, "out")).Length);
        }
    }

    [TestMethod]
    public void ABatchKeepsTheOrderAndWritesEachResultAtOnce()
    {
        // The last file is a pipe that nobody writes to yet: the results before it must be there already.
        if (!OperatingSystem.IsLinux()) return;
        var pipe = Path.Combine(_folder, "pipe");
        System.Diagnostics.Process.Start("mkfifo", pipe).WaitForExit();
        var files = Enumerable.Range(0, 5).Select(_ => TestFiles.PathOf("cii.xml")).Append(pipe).ToArray();
        var list = Path.Combine(_folder, "files.txt");
        var output = Path.Combine(_folder, "out.jsonl");
        File.WriteAllLines(list, files);
        var run = Task.Run(() => Program.Run(new[] { "validate", "--batch", list, "--out", output, "--threads", "2" }));
        int Lines()
        {
            if (!File.Exists(output)) return 0;
            using var reader = new StreamReader(new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            return reader.ReadToEnd().Count(c => c == '\n');
        }
        var early = SpinWait.SpinUntil(() => Lines() == 5, TimeSpan.FromSeconds(60));
        File.WriteAllText(pipe, "x");
        Assert.AreEqual(1, run.Result);
        Assert.IsTrue(early);
        CollectionAssert.AreEqual(files, File.ReadAllLines(output).Select(l => JsonDocument.Parse(l).RootElement.GetProperty("file").GetString()).ToArray());
    }

    [TestMethod]
    public void OwnSourcesInAFolderAreNeverReplacedByBundledOnes()
    {
        // RuleSets.Create may use bundled sources only for a folder without any .sch file.
        File.WriteAllText(Path.Combine(_folder, "own.sch"), """
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
              <ns prefix="u" uri="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>
              <pattern><rule context="/u:Invoice"><assert id="OWN-1" test="false()">Own rule</assert></rule></pattern>
            </schema>
            """);
        var (exit, output, _) = Run("validate", "--rules", _folder, TestFiles.PathOf("ubl.xml"));
        Assert.AreEqual(1, exit);
        StringAssert.Contains(output, "OWN-1");
    }
}
