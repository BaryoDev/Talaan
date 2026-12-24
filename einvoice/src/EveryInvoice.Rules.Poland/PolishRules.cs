using EveryInvoice.Ksef;
using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>Which KSeF environment a file is meant for. They do not check the same things.</summary>
public enum KsefEnvironment
{
    /// <summary>The real system. It also checks the check digit of every NIP.</summary>
    Production,

    /// <summary>The test and demo systems. NIP check digits are not looked at.</summary>
    Test,
}

/// <summary>
/// Checks for Polish FA(3) invoices: the official schema and the file checks that the Ministry of
/// Finance documents for KSeF. This cannot tell whether KSeF will accept the invoice, because
/// duplicates, permissions, limits agreed with the taxpayer and attachments that were not
/// announced are only known to KSeF.
/// </summary>
public static class PolishRules
{
    private const string Namespace = "http://crd.gov.pl/wzor/2025/06/25/13775/";

    private static readonly Lazy<SchemaStep> Schema = new(() => new SchemaStep(new Fa3SchemaFiles(), Fa3SchemaFiles.Entry));

    /// <summary>FA(3) for the production environment of KSeF. Bundled, works offline.</summary>
    public static RuleSet Fa3 { get; } = CreateFa3(KsefEnvironment.Production);

    /// <summary>FA(3) for the given environment.</summary>
    public static RuleSet CreateFa3(KsefEnvironment environment) => CreateFa3(environment, () => DateTime.UtcNow);

    internal static RuleSet CreateFa3(KsefEnvironment environment, Func<DateTime> utcNow)
    {
        var id = environment == KsefEnvironment.Production ? "ksef-fa3" : "ksef-fa3-test";
        return new RuleSet(id, new RuleSetInfo("KSeF FA(3) schema and file checks", "1-0E")
        {
            ValidFrom = new DateTime(2026, 2, 1),
            Licence = "MIT",
            Origin = "https://github.com/CIRFMF/ksef-docs",
        }, new[]
        {
            new Scenario("KSeF FA(3)", d => d.RootName == "Faktura" && d.RootNamespace == Namespace)
            {
                Schema = Schema,
                SchemaInfo = new RuleSetInfo("FA(3) schema of the Polish Ministry of Finance", "1-0E") { Licence = "MIT" },
                Extra = d => KsefFileChecks.Run(d, environment, utcNow()),
                ExtraInfo = new RuleSetInfo("KSeF file checks as documented (weryfikacja-faktury.md)", "2026-04-09"),
            },
        });
    }
}
