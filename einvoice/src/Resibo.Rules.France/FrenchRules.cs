using Resibo.Validation;
using Resibo.Validation.Pipeline;

namespace Resibo.Rules;

/// <summary>
/// Rules for French invoices. The publishers' licence statements contradict each other or are
/// missing, so the rule files are not in this package and must be on the computer already. This
/// checks one invoice file. What a platform or the tax administration checks later, such as the
/// directory entry of the buyer, cannot be known offline.
/// </summary>
public static class FrenchRules
{
    private const string Cen = "urn:cen.eu:en16931:2017";
    private const string ExtendedCtc = Cen + "#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr";
    private const string FacturX = "urn:factur-x.eu:1p0:";

    /// <summary>
    /// The rules of FNFE-MPE for the French reform (XP Z12-012, "flux 2"), version 1.4.0.04: for
    /// each invoice the schema, the rules of its profile and the BR-FR rules.
    /// </summary>
    /// <param name="rulesRoot">Folder that holds fr/UBL, fr/CII and fr/Factur-X as published.</param>
    /// <exception cref="DirectoryNotFoundException">The rule files are not there.</exception>
    public static RuleSet Load(string rulesRoot)
    {
        const string version = "1.4.0.04";
        const string origin = "https://github.com/fnfempe/France_RFE";
        var files = Folder(rulesRoot, "fr-ctc-" + version, "fr");
        RuleSetInfo Info(string name, string v) => new(name, v) { Origin = origin };
        SchematronStep Step(string path, string name) => new(files, path, Info(name, version));

        // The BR-FR file is the same in every folder of a syntax, so it is loaded once.
        var frenchUbl = Step("UBL/EN16931/schematron/BR-FR-Flux2-Schematron-UBL.sch", "BR-FR rules, flux 2 (UBL)");
        var frenchCii = Step("CII/EN16931/schematron/BR-FR-Flux2-Schematron-CII.sch", "BR-FR rules, flux 2 (CII)");
        var cenUbl = Step("UBL/EN16931/schematron/EN16931-UBL-validation-preprocessed.sch", "EN 16931 rules (UBL) as published by FNFE-MPE");
        var extendedUbl = Step("UBL/EXTENDED-CTC-FR/schematron/EXTENDED-CTC-FR-UBL.sch", "EXTENDED-CTC-FR rules (UBL)");
        var cenCii = Step("CII/EN16931/schematron/EN16931-CII-validation-preprocessed.sch", "EN 16931 rules (CII) as published by FNFE-MPE");
        var extendedCii = Step("CII/EXTENDED-CTC-FR/schematron/EXTENDED-CTC-FR-CII.sch", "EXTENDED-CTC-FR rules (CII)");
        var d22b = Schema(files, "CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B.xsd");
        var d22bInfo = Info("XML Schema Cross Industry Invoice", "D22B");

        IEnumerable<Scenario> Ubl(string name, string profile, SchematronStep rules)
        {
            foreach (var (root, ns) in new[] { ("Invoice", En16931Files.UblInvoiceNamespace), ("CreditNote", En16931Files.UblCreditNoteNamespace) })
            {
                var (schema, info) = En16931Files.SchemaFor(root);
                yield return Create($"{name} (UBL {root})", root, ns, profile, schema, info, rules, frenchUbl);
            }
        }

        Scenario Fx(string profile, string folder, string file) => Cii("France CTC, Factur-X " + profile, FacturXId(profile),
            Schema(files, $"Factur-X/{folder}/1xsd/Factur-X_{folder}.xsd"), Info("XML Schema Factur-X " + profile, "1.09.2"),
            new SchematronStep(files, $"Factur-X/{folder}/schematron/{file}.sch", Info($"Factur-X {profile} rules", "1.09.2, fixes of " + version)), frenchCii);

        return new RuleSet("fr-ctc-" + version, Info("France CTC rules of FNFE-MPE (XP Z12-012, flux 2)", version),
            Ubl("France CTC, EN 16931", Cen, cenUbl)
                .Concat(Ubl("France CTC, EXTENDED-CTC-FR", ExtendedCtc, extendedUbl))
                .Append(Cii("France CTC, EN 16931 (CII)", Cen, d22b, d22bInfo, cenCii, frenchCii))
                .Append(Cii("France CTC, EXTENDED-CTC-FR (CII)", ExtendedCtc, d22b, d22bInfo, extendedCii, frenchCii))
                .Append(Fx("BASIC WL", "BASICWL", "FACTUR-X_BASIC-WL"))
                .Append(Fx("EXTENDED", "EXTENDED", "FACTUR-X_EXTENDED"))
                .ToList());
    }

    /// <summary>
    /// The rules of Factur-X / ZUGFeRD for all five profiles: schema and rules of the profile the
    /// invoice declares.
    /// </summary>
    /// <param name="rulesRoot">Folder that holds facturx/2.5.2_1.09.2 or facturx/2.6_1.10.0.</param>
    /// <param name="version">ZUGFeRD version: 2.5.2 or 2.6.</param>
    /// <exception cref="DirectoryNotFoundException">The rule files are not there.</exception>
    public static RuleSet LoadFacturX(string rulesRoot, string version)
    {
        var (french, from) = version switch
        {
            "2.5.2" => ("1.09.2", new DateTime(2026, 9, 1)),
            "2.6" => ("1.10.0", new DateTime(2027, 1, 4)),
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Known versions: 2.5.2, 2.6."),
        };
        var files = Folder(rulesRoot, "facturx-" + version, $"facturx/{version}_{french}");
        var label = $"{version} / {french}";

        Scenario For(string profile, string folder, string file) => Cii($"ZUGFeRD / Factur-X {profile}", FacturXId(profile),
            Schema(files, $"xsd/{folder}/{file}.xsd"), new RuleSetInfo($"XML Schema ZUGFeRD / Factur-X {profile}", label),
            new SchematronStep(files, $"schematron/{file}.sch", new RuleSetInfo($"ZUGFeRD / Factur-X {profile} rules", label)));

        return new RuleSet("facturx-" + version, new RuleSetInfo("ZUGFeRD / Factur-X", label) { ValidFrom = from }, new[]
        {
            For("MINIMUM", "minimum", "FACTUR-X_MINIMUM"),
            For("BASIC WL", "basicwl", "FACTUR-X_BASIC-WL"),
            For("BASIC", "basic", "FACTUR-X_BASIC"),
            For("EN 16931", "en16931", "FACTUR-X_EN16931"),
            For("EXTENDED", "extended", "FACTUR-X_EXTENDED"),
        });
    }

    private static string FacturXId(string profile) => profile switch
    {
        "MINIMUM" => FacturX + "minimum",
        "BASIC WL" => FacturX + "basicwl",
        "BASIC" => Cen + "#compliant#" + FacturX + "basic",
        "EN 16931" => Cen,
        _ => Cen + "#conformant#" + FacturX + "extended",
    };

    private static RuleFiles Folder(string root, string id, string folder)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        var path = Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(path) ? new DirectoryRuleFiles(path)
            : throw new DirectoryNotFoundException($"The rules {id} were not found in {path}. They are not part of this package. This command says where to get them: resibo rules fetch {id}");
    }

    private static Lazy<SchemaStep> Schema(RuleFiles files, string path) => new(() => new SchemaStep(files, path));

    private static Scenario Cii(string name, string profile, Lazy<SchemaStep> schema, RuleSetInfo info, params SchematronStep[] rules) =>
        Create(name, "CrossIndustryInvoice", En16931Files.CiiNamespace, profile, schema, info, rules);

    // The rules are run even when the schema check fails, so that all problems show up at once.
    private static Scenario Create(string name, string root, string ns, string profile, Lazy<SchemaStep> schema, RuleSetInfo info, params SchematronStep[] rules) =>
        new(name, d => d.RootName == root && d.RootNamespace == ns && d.ProfileId == profile)
        {
            Schema = schema,
            SchemaInfo = info,
            Schematrons = rules,
            SchematronAfterSchemaFailure = true,
        };
}
