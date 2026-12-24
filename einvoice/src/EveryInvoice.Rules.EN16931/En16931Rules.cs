using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// The European base rules of EN 16931, without national additions. Documents that declare a
/// national or industry profile on top of EN 16931 are not covered by these scenarios.
/// </summary>
public static class En16931Rules
{
    private const string PlainProfile = "urn:cen.eu:en16931:2017";

    /// <summary>Version 1.3.17, published 12 October 2026.</summary>
    public static RuleSet Version1_3_17 { get; } = Create("1.3.17");

    /// <summary>Version 1.3.16, published 14 April 2026. The German rules of 31 August 2026 use it.</summary>
    public static RuleSet Version1_3_16 { get; } = Create("1.3.16");

    /// <summary>The newest version in this package.</summary>
    public static RuleSet Current => Version1_3_17;

    /// <summary>All versions in this package, newest first.</summary>
    public static IReadOnlyList<RuleSet> All { get; } = new[] { Version1_3_17, Version1_3_16 };

    private static RuleSet Create(string version) => new("en16931-" + version,
        new RuleSetInfo("EN 16931 rules", version) { Licence = "EUPL-1.2", Origin = En16931Files.Origin },
        new[]
        {
            Plain("EN16931 (UBL Invoice)", "Invoice", En16931Files.UblInvoiceNamespace, version),
            Plain("EN16931 (UBL CreditNote)", "CreditNote", En16931Files.UblCreditNoteNamespace, version),
            Plain("EN16931 (CII)", "CrossIndustryInvoice", En16931Files.CiiNamespace, version),
        });

    private static Scenario Plain(string name, string rootName, string rootNamespace, string version)
    {
        var (schema, schemaInfo) = En16931Files.SchemaFor(rootName);
        return new Scenario(name, d => d.RootName == rootName && d.RootNamespace == rootNamespace && d.ProfileId == PlainProfile)
        {
            Schema = schema,
            SchemaInfo = schemaInfo,
            Schematrons = new[] { En16931Files.Schematron(version, rootName == "CrossIndustryInvoice") },
            IsGeneral = true,
            RootName = rootName,
        };
    }
}
