using Resibo.Rules;
using Resibo.Validation;
using Resibo.Validation.Pipeline;

namespace Resibo.Cli;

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
    };

    /// <summary>Where fetched rule files are kept.</summary>
    public static string CacheFolder =>
        Environment.GetEnvironmentVariable("RESIBO_RULES") is { Length: > 0 } folder ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "resibo", "rules");

    /// <summary>
    /// The default: the scenarios of the official German checker. Invoices with the Peppol
    /// profile are checked too when the Peppol rules have been fetched.
    /// </summary>
    public static InvoiceChecker Auto(string? rulesRoot)
    {
        var sets = new List<RuleSet> { GermanRules.Current };
        var root = rulesRoot ?? CacheFolder;
        if (Directory.Exists(Path.Combine(root, "peppol", "3.0.22", "sch"))) sets.Add(PeppolRules.Load(root, "3.0.22"));
        return new InvoiceChecker(sets.ToArray());
    }

    public static InvoiceChecker Create(string? ruleSet, string? rulesFolder)
    {
        if (ruleSet is null && rulesFolder is not null) return new InvoiceChecker(RuleSet.FromDirectory(rulesFolder));
        if (ruleSet is null or "auto") return Auto(rulesFolder);
        var known = All.FirstOrDefault(k => k.Id == ruleSet)
            ?? throw new CommandException($"Unknown rule set '{ruleSet}'. Known: auto, {string.Join(", ", All.Select(k => k.Id))}.");
        return new InvoiceChecker(known.Load(rulesFolder ?? CacheFolder));
    }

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
        return new RuleSet(set.Id, set.Info, scenarios);
    }
}
