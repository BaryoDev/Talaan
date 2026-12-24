using System.Xml;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>Turns a folder of rule files into a rule set, see <see cref="RuleSet.FromDirectory"/>.</summary>
internal static class DirectoryRules
{
    private const string SchematronNamespace = "http://purl.oclc.org/dsdl/schematron";

    // Folders that hold parts of an official rule file, or a second, flattened copy of it.
    private static readonly HashSet<string> PartFolders = new(StringComparer.Ordinal) { "abstract", "codelist", "preprocessed", "UBL", "CII" };

    public static RuleSet Load(string directory)
    {
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("Rules folder not found: " + directory);
        var files = new DirectoryRuleFiles(directory);
        var name = Path.GetFileName(Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return files.TryOpen("scenarios.xml") is { } scenarios ? FromScenarios(files, name, scenarios) : FromSchematrons(files, name);
    }

    private static RuleSet FromScenarios(RuleFiles files, string name, Stream xml)
    {
        using (xml)
        {
            var schemas = new Dictionary<string, (Lazy<SchemaStep>, RuleSetInfo)>();
            var steps = new Dictionary<string, SchematronStep>();
            var sources = files.Paths.Where(p => p.EndsWith(".sch", StringComparison.OrdinalIgnoreCase)).ToList();
            var scenarios = ScenarioFile.Load(xml,
                location =>
                {
                    if (!schemas.TryGetValue(location, out var step))
                        schemas[location] = step = (new Lazy<SchemaStep>(() => new SchemaStep(files, location)), new RuleSetInfo(FileName(location), ""));
                    return step;
                },
                location =>
                {
                    if (steps.TryGetValue(location, out var step)) return step;
                    var wanted = Path.GetFileNameWithoutExtension(location);
                    var source = sources.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == wanted)
                        ?? sources.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == wanted + "-preprocessed")
                        ?? throw new FileNotFoundException($"{location} is a compiled rule file. Put its source, {wanted}.sch, into the same folder tree.");
                    return steps[location] = new SchematronStep(files, source, new RuleSetInfo(FileName(source), ""));
                },
                scenario => scenario.StartsWith("EN16931 (", StringComparison.Ordinal));
            return new RuleSet(name, new RuleSetInfo(name, ""), scenarios);
        }
    }

    private static RuleSet FromSchematrons(RuleFiles files, string name)
    {
        var entries = new List<(SchematronStep Step, HashSet<string> Namespaces)>();
        foreach (var path in files.Paths)
        {
            if (!path.EndsWith(".sch", StringComparison.OrdinalIgnoreCase)) continue;
            var folders = path.Split('/');
            if (folders.Take(folders.Length - 1).Any(PartFolders.Contains)) continue;
            // The root is a schema for a whole rule file, and a pattern for a part of one.
            if (ReadNamespaces(files, path) is { } namespaces)
                entries.Add((new SchematronStep(files, path, new RuleSetInfo(FileName(path), "")), namespaces));
        }
        if (entries.Count == 0) throw new FileNotFoundException("The folder holds neither a scenarios.xml nor Schematron files (.sch).");

        var kinds = new[]
        {
            ("UBL Invoice", "Invoice", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"),
            ("UBL CreditNote", "CreditNote", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2"),
            ("CII", "CrossIndustryInvoice", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100"),
        };
        var scenarios = new List<Scenario>();
        foreach (var (kind, root, ns) in kinds)
        {
            var steps = entries.Where(e => e.Namespaces.Contains(ns)).Select(e => e.Step).ToList();
            if (steps.Count > 0)
                scenarios.Add(new Scenario($"{name} ({kind})", d => d.RootName == root && d.RootNamespace == ns) { Schematrons = steps });
        }
        return new RuleSet(name, new RuleSetInfo(name, ""), scenarios);
    }

    // The namespaces a rule file declares, or null when it is not a rule file for invoices.
    private static HashSet<string>? ReadNamespaces(RuleFiles files, string path)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        using var reader = XmlReader.Create(files.Open(path), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true });
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.Depth == 0 && (reader.LocalName != "schema" || reader.NamespaceURI != SchematronNamespace)) return null;
            if (reader.Depth == 1 && reader.LocalName == "ns" && reader.GetAttribute("uri") is { } uri) found.Add(uri);
            if (reader.Depth == 1 && reader.LocalName is "pattern" or "rule") break;
        }
        // Rules for the Peppol transport envelope, not for an invoice.
        return found.Any(n => n.EndsWith("StandardBusinessDocumentHeader", StringComparison.Ordinal)) ? null : found;
    }

    private static string FileName(string path) => path.Substring(path.LastIndexOf('/') + 1);
}
