using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Rules;

/// <summary>
/// The rules of ZUGFeRD / Factur-X for the profiles MINIMUM, BASIC WL, BASIC, EN 16931 and
/// EXTENDED. The profile that the invoice declares decides which schema and rules are run.
/// <para>
/// The profile EN 16931 has the same id as a plain EN 16931 invoice. In
/// <c>new InvoiceChecker(GermanRules.Current, FacturXRules.Current)</c> the German rules come first
/// and therefore check it. ZUGFeRD invoices with the profile XRECHNUNG are XRechnung documents and
/// are covered by the German rules only.
/// </para>
/// </summary>
public static class FacturXRules
{
    private const string Cen = "urn:cen.eu:en16931:2017";
    private const string Base = "urn:factur-x.eu:1p0:";
    private const string CiiNamespace = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";

    private static readonly RuleFiles Files = new ZipRuleFiles(() =>
        typeof(FacturXRules).Assembly.GetManifestResourceStream("rules.zip")!);

    private static readonly Lazy<RuleSet> V2_5_2 = new(() => Create(Files, "2.5.2_1.09.2/", "2.5.2"));
    private static readonly Lazy<RuleSet> V2_6 = new(() => Create(Files, "2.6_1.10.0/", "2.6"));

    /// <summary>ZUGFeRD 2.5.2 / Factur-X 1.09.2, valid from 1 September 2026.</summary>
    public static RuleSet Version2_5_2 => V2_5_2.Value;

    /// <summary>ZUGFeRD 2.6 / Factur-X 1.10.0, valid from 4 January 2027.</summary>
    public static RuleSet Version2_6 => V2_6.Value;

    /// <summary>All versions in this package, newest first.</summary>
    public static IReadOnlyList<RuleSet> All => new[] { Version2_6, Version2_5_2 };

    /// <summary>
    /// The version in force today, by the clock of this computer. It is chosen when this property
    /// is read, so a program that runs for a long time and keeps its checker does not change over
    /// by itself. Use <see cref="For"/> to choose the day yourself.
    /// </summary>
    public static RuleSet Current => For(DateTime.Today);

    /// <summary>
    /// The version in force on a day, for example the invoice date. A day before the oldest version
    /// in this package gives the oldest one.
    /// </summary>
    public static RuleSet For(DateTime date) => date.Date >= ValidFrom("2.6") ? Version2_6 : Version2_5_2;

    private static DateTime ValidFrom(string version) => version == "2.6" ? new DateTime(2027, 1, 4) : new DateTime(2026, 9, 1);

    /// <summary>Creates the rule set from files laid out as in this package.</summary>
    internal static RuleSet Create(RuleFiles files, string folder, string version)
    {
        var label = version + " / " + (version == "2.6" ? "1.10.0" : "1.09.2");
        RuleSetInfo Info(string name) => new(name, label)
        {
            Licence = "Apache-2.0",
            Origin = "https://www.ferd-net.de",
            ValidFrom = ValidFrom(version),
        };
        Scenario Profile(string name, string id, string schemaFolder, string file)
        {
            var schema = $"{folder}xsd/{schemaFolder}/{file}.xsd";
            return new Scenario("ZUGFeRD / Factur-X " + name, d => d.RootName == "CrossIndustryInvoice" && d.RootNamespace == CiiNamespace && d.ProfileId == id)
            {
                Schema = new Lazy<SchemaStep>(() => new SchemaStep(files, schema)),
                SchemaInfo = Info($"XML Schema ZUGFeRD / Factur-X {name}"),
                Schematrons = new[] { new SchematronStep(files, $"{folder}schematron/{file}.sch", Info($"ZUGFeRD / Factur-X {name} rules")) },
                // So that all problems show up at once.
                SchematronAfterSchemaFailure = true,
            };
        }

        return new RuleSet("facturx-" + version, Info("ZUGFeRD / Factur-X"), new[]
        {
            Profile("MINIMUM", Base + "minimum", "minimum", "FACTUR-X_MINIMUM"),
            Profile("BASIC WL", Base + "basicwl", "basicwl", "FACTUR-X_BASIC-WL"),
            Profile("BASIC", Cen + "#compliant#" + Base + "basic", "basic", "FACTUR-X_BASIC"),
            Profile("EN 16931", Cen, "en16931", "FACTUR-X_EN16931"),
            Profile("EXTENDED", Cen + "#conformant#" + Base + "extended", "extended", "FACTUR-X_EXTENDED"),
        });
    }
}
