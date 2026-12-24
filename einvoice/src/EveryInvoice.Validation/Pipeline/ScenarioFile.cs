using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Reads a KoSIT scenarios.xml: which document goes with which schema, rule files and severity
/// overrides. The report stylesheet is not run; its accept rule (reject on any error after the
/// overrides) is what <see cref="ScenarioRunner"/> implements.
/// </summary>
internal static class ScenarioFile
{
    private static readonly XNamespace Ns = "http://www.xoev.de/de/validator/framework/1/scenarios";

    /// <param name="xml">The scenarios.xml.</param>
    /// <param name="schema">Finds the schema for a location written in the file.</param>
    /// <param name="schematron">
    /// Finds the rule file. The configuration names compiled .xsl files; we run the .sch source
    /// they were compiled from.
    /// </param>
    /// <param name="isGeneral">Whether a scenario name is a plain EN 16931 one.</param>
    public static IReadOnlyList<Scenario> Load(Stream xml,
        Func<string, (Lazy<SchemaStep>, RuleSetInfo)> schema,
        Func<string, SchematronStep> schematron,
        Func<string, bool> isGeneral)
    {
        using var reader = XmlReader.Create(xml, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader).Root!.Elements(Ns + "scenario").Select(Read).ToList();

        Scenario Read(XElement s)
        {
            var name = (string)s.Element(Ns + "name")!;
            var namespaces = s.Elements(Ns + "namespace").ToDictionary(n => (string)n.Attribute("prefix")!, n => n.Value.Trim());
            var condition = s.Element(Ns + "match")!.Value.Trim();
            var match = XPathMatcher.Compile(condition, namespaces);
            // The conditions of the German file name one root element and one id.
            var whole = Regex.Match(condition, @"^exists\(\s*/(\w+):(\w+)[^'""]*=\s*'([^']+)'[^'""]*$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            var format = s.Element(Ns + "validateWithXmlSchema") is { } x ? schema(Location(x)) : default;
            var levels = new Dictionary<string, Severity>();
            foreach (var level in s.Descendants(Ns + "customLevel"))
                foreach (var id in level.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    levels[id] = ScenarioRunner.SeverityOf((string?)level.Attribute("level"), null);
            return new Scenario(name, d => match.Matches(d.Tree))
            {
                MustMatchAlone = true,
                MatchesWholeId = !whole.Success || !namespaces.TryGetValue(whole.Groups[1].Value, out var root) ? null
                    : d => d.ProfileId == whole.Groups[3].Value && !d.ProfileIdWasTrimmed && d.RootName == whole.Groups[2].Value && d.RootNamespace == root,
                Schema = format.Item1,
                SchemaInfo = format.Item2,
                Schematrons = s.Elements(Ns + "validateWithSchematron").Select(e => schematron(Location(e))).ToList(),
                CustomLevels = levels,
                IsGeneral = isGeneral(name),
                RootName = name.Contains("CII") ? "CrossIndustryInvoice" : name.Contains("CreditNote") ? "CreditNote" : "Invoice",
            };
        }
    }

    private static string Location(XElement step) => step.Element(Ns + "resource")!.Element(Ns + "location")!.Value.Trim();
}
