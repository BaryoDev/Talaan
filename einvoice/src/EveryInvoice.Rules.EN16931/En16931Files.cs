using System.Collections.Concurrent;
using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// The embedded files of this package. Every schema and rule file is loaded once per process and
/// shared by all rule sets, including the national ones.
/// </summary>
internal static class En16931Files
{
    public const string Origin = "https://github.com/ConnectingEurope/eInvoicing-EN16931";
    public const string UblInvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    public const string UblCreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    public const string CiiNamespace = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";

    private static readonly ConcurrentDictionary<string, SchematronStep> Steps = new();

    /// <summary>1.3.16/..., 1.3.17/..., schemas/...</summary>
    public static RuleFiles Files { get; } = new ZipRuleFiles(() =>
        typeof(En16931Files).Assembly.GetManifestResourceStream("rules.zip")!);

    /// <summary>ubl-2.1/... and cii-d16b/...</summary>
    public static RuleFiles Schemas { get; } = new MappedRuleFiles(("", Files, "schemas/"));

    private static readonly Lazy<SchemaStep> UblInvoice = new(() => new SchemaStep(Schemas, "ubl-2.1/maindoc/UBL-Invoice-2.1.xsd"));
    private static readonly Lazy<SchemaStep> UblCreditNote = new(() => new SchemaStep(Schemas, "ubl-2.1/maindoc/UBL-CreditNote-2.1.xsd"));
    private static readonly Lazy<SchemaStep> Cii = new(() => new SchemaStep(Schemas, "cii-d16b/CrossIndustryInvoice_100pD16B.xsd"));

    /// <summary>The format check for a root element name.</summary>
    public static (Lazy<SchemaStep> Step, RuleSetInfo Info) SchemaFor(string rootName) => rootName switch
    {
        "Invoice" => (UblInvoice, new RuleSetInfo("XML Schema UBL Invoice", "2.1") { Origin = "https://docs.oasis-open.org/ubl/os-UBL-2.1/" }),
        "CreditNote" => (UblCreditNote, new RuleSetInfo("XML Schema UBL CreditNote", "2.1") { Origin = "https://docs.oasis-open.org/ubl/os-UBL-2.1/" }),
        "CrossIndustryInvoice" => (Cii, new RuleSetInfo("XML Schema Cross Industry Invoice", "D16B") { Origin = "https://unece.org/trade/uncefact/xml-schemas" }),
        _ => throw new ArgumentOutOfRangeException(nameof(rootName)),
    };

    /// <summary>The EN 16931 rule file of a version, for CII or UBL.</summary>
    public static SchematronStep Schematron(string version, bool cii)
    {
        var syntax = cii ? "CII" : "UBL";
        return Steps.GetOrAdd(version + syntax, _ => new SchematronStep(Files,
            $"{version}/EN16931-{syntax}-validation-preprocessed.sch",
            new RuleSetInfo($"EN 16931 rules ({syntax})", version) { Licence = "EUPL-1.2", Origin = Origin }));
    }
}
