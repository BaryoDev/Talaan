using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// Rules for Belgian invoices. Belgium has no national rule file of its own: business invoices
/// follow Peppol BIS Billing 3, which holds the checks for Belgian company numbers.
/// </summary>
public static class BelgianRules
{
    /// <summary>
    /// Peppol BIS Billing 3, the format Belgian companies use. Version 3.0.22 applies until
    /// 21 February 2027, version 3.1.0 from 22 February 2027.
    /// </summary>
    /// <param name="rulesRoot">Folder that holds peppol/&lt;version&gt;/sch, see <see cref="PeppolRules"/>.</param>
    /// <param name="version">3.0.22 or 3.1.0.</param>
    public static RuleSet LoadPeppol(string rulesRoot, string version = "3.0.22") => PeppolRules.Load(rulesRoot, version);

    /// <summary>
    /// GLOBALUBL.BE 1.31 of July 2024: rules by Belgian software vendors for the older UBL.BE
    /// format. They are not official and not required by law.
    /// </summary>
    /// <param name="rulesRoot">Folder that holds be/ubl.be-1.31/GLOBALUBL.BE.sch.</param>
    /// <exception cref="DirectoryNotFoundException">The file is not there.</exception>
    public static RuleSet LoadUblBe(string rulesRoot)
    {
        if (rulesRoot is null) throw new ArgumentNullException(nameof(rulesRoot));
        var folder = Path.Combine(rulesRoot, "be", "ubl.be-1.31");
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"The UBL.BE rules were not found in {folder}. They are not part of this package. This command says where to get them: everyinvoice rules fetch ubl.be-1.31");
        var info = new RuleSetInfo("UBL.BE rules (third party, not official)", "1.31");
        var rules = new[] { new SchematronStep(new DirectoryRuleFiles(folder), "GLOBALUBL.BE.sch", info) };
        return new RuleSet("ubl.be-1.31", info, new[]
        {
            For("Invoice", En16931Files.UblInvoiceNamespace),
            For("CreditNote", En16931Files.UblCreditNoteNamespace),
        });

        // The rule file itself looks at the declared profile, so the root element decides.
        Scenario For(string root, string ns)
        {
            var (schema, schemaInfo) = En16931Files.SchemaFor(root);
            return new Scenario($"UBL.BE 1.31 (UBL {root})", d => d.RootName == root && d.RootNamespace == ns)
            {
                Schema = schema,
                SchemaInfo = schemaInfo,
                Schematrons = rules,
                SchematronAfterSchemaFailure = true,
            };
        }
    }
}
