using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;

namespace EveryInvoice.Samples;

/// <summary>Checking invoices with the official rules.</summary>
[TestClass]
public class CheckSamples
{
    public static void AssertPasses(string xml)
    {
        var result = new InvoiceChecker(GermanRules.Current).Check(xml);
        Assert.IsTrue(result.IsValid, result.Error + string.Join("\n", result.Findings));
    }

    [TestMethod]
    public void Check()
    {
        using var folder = new WorkFolder();
        File.WriteAllText("invoice.xml", InvoiceSamples.CreateXml(i => i.ReferenceOrderNo = null));

        #region check
        var checker = new InvoiceChecker(GermanRules.Current);

        using FileStream file = File.OpenRead("invoice.xml");
        CheckResult result = checker.Check(file);

        Console.WriteLine(result.IsValid ? "Passed" : "Failed");
        Console.WriteLine("Rules run: " + string.Join("; ", result.RulesChecked));
        foreach (Finding finding in result.Findings)
            Console.WriteLine($"{finding.Severity} {finding.RuleId}: {finding.Message}");
        #endregion

        Assert.IsFalse(result.IsValid);
        CollectionAssert.Contains(result.Findings.Select(f => f.RuleId).ToList(), "BR-DE-15");
    }

    /// <summary>Also in eng/package-readme.md, the text on nuget.org.</summary>
    [TestMethod]
    public void CheckShort()
    {
        using var folder = new WorkFolder();
        File.WriteAllText("invoice.xml", InvoiceSamples.CreateXml());

        #region check-short
        var checker = new InvoiceChecker(GermanRules.Current);
        CheckResult result = checker.Check(File.ReadAllText("invoice.xml"));
        #endregion

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    [DataRow(Profile.Minimum, "ZUGFeRD / Factur-X MINIMUM")]
    [DataRow(Profile.BasicWL, "ZUGFeRD / Factur-X BASIC WL")]
    [DataRow(Profile.Basic, "ZUGFeRD / Factur-X BASIC")]
    [DataRow(Profile.Comfort, "EN16931 (CII)")]
    [DataRow(Profile.Extended, "ZUGFeRD / Factur-X EXTENDED")]
    [DataRow(Profile.XRechnung, "EN16931 XRechnung (CII)")]
    public void CheckZugferd(Profile profile, string scenario)
    {
        using var folder = new WorkFolder();
        InvoiceSamples.CreateInvoice().Save("factur-x.xml", ZUGFeRDVersion.Version23, profile);

        #region check-zugferd
        // XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
        var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

        using FileStream file = File.OpenRead("factur-x.xml");
        CheckResult result = checker.Check(file);
        Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
        #endregion

        foreach (var rules in FacturXRules.All)
        {
            file.Position = 0;
            result = new InvoiceChecker(GermanRules.Current, rules).Check(file);
            Assert.AreEqual(scenario, result.Scenario);
            Assert.IsTrue(result.IsValid, rules.Id + "\n" + string.Join("\n", result.Findings));
        }
    }

    [TestMethod]
    public void CheckBeforeSending()
    {
        #region check-descriptor
        InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

        using var xml = new MemoryStream();
        invoice.Save(xml, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        xml.Position = 0;

        CheckResult result = new InvoiceChecker(GermanRules.Current).Check(xml);
        #endregion

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    [DataRow("passed")]
    [DataRow("format")]
    [DataRow("rules")]
    [DataRow("not xml")]
    [DataRow("unknown profile")]
    public void TellResultsApart(string kind)
    {
        var good = InvoiceSamples.CreateXml();
        var xml = kind switch
        {
            "format" => good.Replace("cbc:IssueDate>", "cbc:IssuedOn>"),
            "rules" => InvoiceSamples.CreateXml(i => i.ReferenceOrderNo = null),
            "not xml" => "hello",
            "unknown profile" => good.Replace("xrechnung_3.0", "xrechnung_99.0"),
            _ => good,
        };
        var checker = new InvoiceChecker(GermanRules.Current);
        var output = new StringWriter();
        var console = Console.Out;
        Console.SetOut(output);

        #region results
        CheckResult result = checker.Check(xml);

        if (result.IsValid)
        {
            Console.WriteLine($"Passed as {result.Scenario}");
        }
        else if (result.Error is not null)
        {
            // No verdict: not readable as XML, or no loaded rule set covers this kind of document.
            Console.WriteLine($"Not checked: {result.Error}");
        }
        else if (!result.SchemaValid)
        {
            // Format errors. The file breaks the XML Schema. Fix these first.
            foreach (Finding f in result.FormatErrors)
                Console.WriteLine($"Line {f.Line}: {f.Message}");
        }
        else
        {
            // Rule errors. The file is well built, but its content breaks a business rule.
            foreach (Finding f in result.RuleFindings.Where(f => f.IsBlocking))
                Console.WriteLine($"{f.RuleId}: {f.Message} ({f.Location})");
        }
        #endregion

        Console.SetOut(console);
        Console.WriteLine(output);
        StringAssert.StartsWith(output.ToString(), kind switch
        {
            "passed" => "Passed as EN16931 XRechnung (UBL Invoice)",
            "format" => "Line ",
            "rules" => "BR-DE-15: ",
            _ => "Not checked: ",
        });
    }

    #region reuse
    // Loading the rules takes far longer than a check. Create one checker and keep it.
    private static readonly InvoiceChecker Checker = new(GermanRules.Current);

    public static IReadOnlyDictionary<string, bool> CheckMany(IEnumerable<string> files)
    {
        var verdicts = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        Parallel.ForEach(files, file =>
        {
            using FileStream stream = File.OpenRead(file);
            verdicts[file] = Checker.Check(stream).IsValid;
        });
        return verdicts;
    }
    #endregion

    [TestMethod]
    public void Reuse()
    {
        using var folder = new WorkFolder();
        for (var i = 0; i < 20; i++) File.WriteAllText($"{i}.xml", InvoiceSamples.CreateXml());
        Assert.AreEqual(20, CheckMany(Directory.GetFiles(folder.Path)).Count(v => v.Value));
    }

    [TestMethod]
    public void ChooseRules()
    {
        #region choose-rules
        // The rules that apply on a day, here the day of the invoice
        var byDate = new InvoiceChecker(GermanRules.ForDate(new DateTime(2027, 1, 15)));

        // Several rule sets: for each invoice, the first one that knows its profile decides
        var german = new InvoiceChecker(GermanRules.Current, En16931Rules.Current);

        // Only the European base rules, for invoices that declare no national profile
        var european = new InvoiceChecker(En16931Rules.Current);

        foreach (RuleSet rules in GermanRules.All)
            Console.WriteLine($"{rules.Info}, from {rules.Info.ValidFrom:yyyy-MM-dd}: {rules.Info.Origin}");
        #endregion

        var xml = InvoiceSamples.CreateXml();
        Assert.IsTrue(byDate.Check(xml).IsValid);
        Assert.IsTrue(german.Check(xml).IsValid);
        Assert.IsFalse(european.Check(xml).IsValid);
    }

    [TestMethod]
    public void OwnRules()
    {
        using var folder = new WorkFolder();
        Directory.CreateDirectory("our-rules");
        File.WriteAllText("our-rules/order-number.sch", File.ReadAllText(DocumentationTests.Source("own-rule.sch")));
        var xml = InvoiceSamples.CreateXml();

        #region own-rules
        RuleSet ourRules = RuleSet.FromDirectory("our-rules");
        CheckResult result = new InvoiceChecker(ourRules).Check(xml);
        #endregion

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual("OUR-1", result.Findings.Single().RuleId);
    }
}
