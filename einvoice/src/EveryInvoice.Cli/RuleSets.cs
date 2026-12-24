using System.Security.Cryptography;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Cli;

/// <summary>Finds rule sets by the names used with --ruleset.</summary>
internal static class RuleSets
{
    /// <param name="Id">Name for --ruleset.</param>
    /// <param name="Description">One line for the list.</param>
    /// <param name="Bundled">False when the files must be fetched first.</param>
    /// <param name="Load">Creates the rule set from the folder of local rules.</param>
    internal sealed record Known(string Id, string Description, bool Bundled, Func<string, RuleSet> Load);

    public static IReadOnlyList<Known> All { get; } = new Known[]
    {
        new("cen-1.3.17", "EN 16931 rules 1.3.17 alone, whatever profile the invoice declares", true, _ => Cen("1.3.17")),
        new("cen-1.3.16", "EN 16931 rules 1.3.16 alone, whatever profile the invoice declares", true, _ => Cen("1.3.16")),
        new("xrechnung", "EN 16931 rules 1.3.16 and XRechnung rules 2.6.0, whatever profile the invoice declares", true, _ => XRechnung()),
        new("peppol-3.0.22", "Peppol BIS Billing 3, release 3.0.22", false, root => Unconditional(PeppolRules.Load(root, "3.0.22"))),
        new("peppol-3.1.0", "Peppol BIS Billing 3, release 3.1.0, mandatory from 22 February 2027", false, root => Unconditional(PeppolRules.Load(root, "3.1.0"))),
        new("facturx-2.5.2", "ZUGFeRD 2.5.2 / Factur-X 1.09.2, all profiles, in force since 1 September 2026", true, root => FacturX(root, "2.5.2")),
        new("facturx-2.6", "ZUGFeRD 2.6 / Factur-X 1.10.0, all profiles, in force from 4 January 2027", true, root => FacturX(root, "2.6")),
        new("fr-ctc-1.4.0.04", "French reform, FNFE-MPE rules 1.4.0.04 (not from the tax administration itself)", false, FrenchRules.Load),
        new("ubl.be-1.31", "UBL.BE 1.31, a vendor format; Belgian law asks for Peppol, not for this", false, BelgianRules.LoadUblBe),
        new("ksef-fa3", "Polish KSeF FA(3): schema and documented file checks", true, _ => PolishRules.Fa3),
    };

    /// <summary>Where fetched rule files are kept.</summary>
    public static string CacheFolder =>
        Environment.GetEnvironmentVariable("EVERYINVOICE_RULES") is { Length: > 0 } folder ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "everyinvoice", "rules");

    /// <summary>
    /// The default of a batch: the scenarios of the official German checker. Invoices with the Peppol
    /// profile are checked too when the Peppol rules have been fetched.
    /// </summary>
    public static InvoiceChecker Auto(string? rulesRoot)
    {
        var sets = new List<RuleSet> { GermanRules.Current };
        if (Peppol(rulesRoot) is { } peppol) sets.Add(peppol);
        return new InvoiceChecker(sets.ToArray());
    }

    /// <summary>
    /// For people: the same, and ZUGFeRD / Factur-X invoices are checked with the rules of their
    /// profile that are in force on the given day.
    /// </summary>
    public static InvoiceChecker ByProfile(string? rulesRoot, DateTime day)
    {
        var sets = new List<RuleSet> { GermanRules.ForDate(day), FacturXRules.For(day) };
        if (Peppol(rulesRoot) is { } peppol) sets.Add(peppol);
        return new InvoiceChecker(sets.ToArray());
    }

    private static RuleSet? Peppol(string? rulesRoot)
    {
        var root = rulesRoot ?? CacheFolder;
        return Directory.Exists(Path.Combine(root, "peppol", "3.0.22", "sch")) ? PeppolRules.Load(root, "3.0.22") : null;
    }

    // The files that come with everyinvoice, unless the given folder has its own.
    private static RuleSet FacturX(string root, string version)
    {
        var folder = Path.Combine(root, "facturx", version == "2.6" ? "2.6_1.10.0" : "2.5.2_1.09.2");
        return Directory.Exists(folder) ? FacturXRules.Create(new DirectoryRuleFiles(folder), "", version)
            : version == "2.6" ? FacturXRules.Version2_6 : FacturXRules.Version2_5_2;
    }

    public static InvoiceChecker Create(string? ruleSet, string? rulesFolder)
    {
        if (ruleSet is null && rulesFolder is not null)
        {
            if (!IsBundledConfiguration(rulesFolder)) return new InvoiceChecker(RuleSet.FromDirectory(rulesFolder));
            Console.Error.WriteLine("everyinvoice: this folder holds only compiled rule files, identical to the official release 2026-08-31. "
                + "Used in their place: the sources of the same release that come with everyinvoice.");
            return new InvoiceChecker(GermanRules.XRechnung_2026_08_31);
        }
        if (ruleSet is null or "auto") return Auto(rulesFolder);
        if (ruleSet == "by-profile") return ByProfile(rulesFolder, DateTime.Today);
        var known = All.FirstOrDefault(k => k.Id == ruleSet)
            ?? throw new CommandException($"Unknown rule set '{ruleSet}'. Known: auto, by-profile, {string.Join(", ", All.Select(k => k.Id))}.");
        return new InvoiceChecker(known.Load(rulesFolder ?? CacheFolder));
    }

    // The official KoSIT configuration holds only compiled rule files (.xsl), which this library
    // cannot run. When they are exactly those of the bundled release, their bundled sources are used.
    private static readonly Dictionary<string, string> BundledConfiguration = new()
    {
        ["scenarios.xml"] = "3e8161a39dfaa6aea4d990b279aab848be4f4c6169e820f354a159bda7693fb0",
        ["resources/cii/16b/xsl/EN16931-CII-validation.xsl"] = "0911e927f13f9ae2cdc7f973643f27bf0ad3c5da02483c04a5b8a47eb4822199",
        ["resources/ubl/2.1/xsl/EN16931-UBL-validation.xsl"] = "759f2d2e830c7fd1d5a6e8b4f61e5dbafc7a7805862c4ae1c749eeac6adde698",
        ["resources/xrechnung/3.0.2/xsl/XRechnung-CII-validation.xsl"] = "ec54f662803a87f527ec606d1320bc404f1657a848af6a76f37f32905e4aac40",
        ["resources/xrechnung/3.0.2/xsl/XRechnung-UBL-validation.xsl"] = "e32d831668facbbd5136cc0119bf1dd6f92ac20738aa3b3f021586f5a305c738",
    };

    private static bool IsBundledConfiguration(string folder) => Directory.Exists(folder)
        && !Directory.EnumerateFiles(folder, "*.sch", SearchOption.AllDirectories).Any()
        && BundledConfiguration.All(f =>
    {
        var path = Path.Combine(folder, f.Key);
        if (!File.Exists(path)) return false;
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).Equals(f.Value, StringComparison.OrdinalIgnoreCase);
    });

    private static RuleSet Cen(string version) => Unconditional(En16931Rules.All.Single(r => r.Info.Version == version));

    private static RuleSet XRechnung()
    {
        // The scenarios for the standard profile have the right steps for each syntax.
        var german = GermanRules.XRechnung_2026_08_31;
        var scenarios = german.Scenarios.Where(s => s.Name.StartsWith("EN16931 XRechnung (", StringComparison.Ordinal)).ToList();
        return Unconditional(new RuleSet("xrechnung", german.Info, scenarios));
    }

    /// <summary>
    /// The same steps, chosen by the root element alone. Severities are those of the rule files,
    /// and the rules are run even when the format check fails.
    /// </summary>
    private static RuleSet Unconditional(RuleSet set)
    {
        var roots = new[]
        {
            ("Invoice", En16931Files.UblInvoiceNamespace, "UBL Invoice"),
            ("CreditNote", En16931Files.UblCreditNoteNamespace, "UBL CreditNote"),
            ("CrossIndustryInvoice", En16931Files.CiiNamespace, "CII"),
        };
        var scenarios = roots.Select(r =>
        {
            var (name, ns, label) = r;
            var source = set.Scenarios.First(s => s.Name.Contains(label, StringComparison.Ordinal));
            return new Scenario(source.Name, d => d.RootName == name && d.RootNamespace == ns)
            {
                Schema = source.Schema,
                SchemaInfo = source.SchemaInfo,
                Schematrons = source.Schematrons,
                SchematronAfterSchemaFailure = true,
            };
        }).ToList();
        // Another UBL document, such as an order, is never a valid invoice, but the rules that
        // apply to it are still shown. The schema step reports the wrong root element.
        var ubl = scenarios[0];
        scenarios.Add(new Scenario("Not an invoice (UBL)", d => d.RootNamespace.StartsWith("urn:oasis:names:specification:ubl:schema:xsd:", StringComparison.Ordinal))
        {
            Schema = ubl.Schema,
            SchemaInfo = ubl.SchemaInfo,
            Schematrons = ubl.Schematrons,
            SchematronAfterSchemaFailure = true,
        });
        return new RuleSet(set.Id, set.Info, scenarios);
    }
}
