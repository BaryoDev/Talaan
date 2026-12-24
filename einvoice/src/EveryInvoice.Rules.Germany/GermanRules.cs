using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// The rules that the German public administration's checker (KoSIT) applies to XRechnung and to
/// plain EN 16931 invoices. Rules change about once a year, so several versions can be here side
/// by side; <see cref="ForDate"/> picks the one for an invoice date.
/// </summary>
public static class GermanRules
{
    private const string ConfigurationOrigin = "https://github.com/itplr-kosit/validator-configuration-xrechnung";

    private static readonly RuleFiles Files = new ZipRuleFiles(() =>
        typeof(GermanRules).Assembly.GetManifestResourceStream("rules.zip")!);

    private static readonly Lazy<RuleSet> Release20260831 = new(() => Create(
        folder: "2026-08-31", xrechnung: "3.0.2", schematron: "2.6.0", en16931: "1.3.16", validFrom: new DateTime(2026, 8, 31)));

    /// <summary>XRechnung 3.0.2, configuration of 31 August 2026, with EN 16931 rules 1.3.16.</summary>
    public static RuleSet XRechnung_2026_08_31 => Release20260831.Value;

    /// <summary>The newest rules in this package.</summary>
    public static RuleSet Current => XRechnung_2026_08_31;

    /// <summary>All versions in this package, newest first.</summary>
    public static IReadOnlyList<RuleSet> All => new[] { XRechnung_2026_08_31 };

    /// <summary>
    /// The newest rules whose first valid day is not after the given date. A date before the
    /// oldest rules in this package gives the oldest ones.
    /// </summary>
    public static RuleSet ForDate(DateTime date)
    {
        var all = All;
        return all.FirstOrDefault(r => r.Info.ValidFrom <= date.Date) ?? all[all.Count - 1];
    }

    private static RuleSet Create(string folder, string xrechnung, string schematron, string en16931, DateTime validFrom)
    {
        var steps = new[] { "ubl", "cii" }.ToDictionary(s => s, s => new SchematronStep(Files,
            $"{folder}/schematron/{s}/XRechnung-{s.ToUpperInvariant()}-validation.sch",
            new RuleSetInfo($"XRechnung rules ({s.ToUpperInvariant()})", schematron)
            {
                Licence = "Apache-2.0",
                Origin = "https://github.com/itplr-kosit/xrechnung-schematron",
                ValidFrom = validFrom,
            }));

        using var xml = Files.Open(folder + "/scenarios.xml");
        var scenarios = ScenarioFile.Load(xml,
            location => En16931Files.SchemaFor(location.Contains("CreditNote") ? "CreditNote"
                : location.Contains("CrossIndustry") ? "CrossIndustryInvoice" : "Invoice"),
            location =>
            {
                var cii = location.Contains("CII");
                return location.Contains("EN16931") ? En16931Files.Schematron(en16931, cii) : steps[cii ? "cii" : "ubl"];
            },
            name => name.StartsWith("EN16931 (", StringComparison.Ordinal));
        return new RuleSet("xrechnung-" + folder,
            new RuleSetInfo("XRechnung " + xrechnung, folder)
            {
                Licence = "Apache-2.0",
                Origin = ConfigurationOrigin,
                ValidFrom = validFrom,
            }, scenarios);
    }
}
