using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// Peppol BIS Billing 3. OpenPeppol does not allow others to redistribute these rule files, so
/// they are not in this package. Fetch them with "everyinvoice rules fetch peppol-3.0.22".
/// </summary>
public static class PeppolRules
{
    internal const string BillingProfile = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";

    /// <summary>
    /// Loads the rules from a folder that holds peppol/&lt;version&gt;/sch/*.sch. As Peppol
    /// prescribes, the CEN and the PEPPOL rule file are both run.
    /// </summary>
    public static RuleSet Load(string rulesRoot, string version)
    {
        var folder = Path.Combine(rulesRoot, "peppol", version, "sch");
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"Peppol rules {version} not found in {folder}. Fetch them with: everyinvoice rules fetch peppol-{version}");
        var files = new DirectoryRuleFiles(folder);
        SchematronStep Step(string publisher, string syntax) => new(files, $"{publisher}-EN16931-{syntax}.sch",
            new RuleSetInfo($"{publisher} rules of Peppol BIS Billing 3 ({syntax})", version) { Origin = "https://docs.peppol.eu/poacc/billing/3.0/" });
        var ubl = new[] { Step("CEN", "UBL"), Step("PEPPOL", "UBL") };
        var cii = new[] { Step("CEN", "CII"), Step("PEPPOL", "CII") };

        Scenario For(string name, string rootName, string rootNamespace, SchematronStep[] steps)
        {
            var (schema, info) = En16931Files.SchemaFor(rootName);
            return new Scenario(name, d => d.RootName == rootName && d.RootNamespace == rootNamespace && d.ProfileId == BillingProfile)
            {
                Schema = schema,
                SchemaInfo = info,
                Schematrons = steps,
            };
        }

        return new RuleSet("peppol-" + version,
            new RuleSetInfo("Peppol BIS Billing 3", version) { Origin = "https://docs.peppol.eu/poacc/billing/3.0/" },
            new[]
            {
                For("Peppol BIS Billing 3 (UBL Invoice)", "Invoice", En16931Files.UblInvoiceNamespace, ubl),
                For("Peppol BIS Billing 3 (UBL CreditNote)", "CreditNote", En16931Files.UblCreditNoteNamespace, ubl),
                For("Peppol BIS Billing 3 (CII)", "CrossIndustryInvoice", En16931Files.CiiNamespace, cii),
            });
    }
}
