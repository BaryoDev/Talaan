using System.Xml;

namespace EveryInvoice.Differential;

internal static class Corpus
{
    private static string? Kind(XmlElement e) => (e.LocalName, e.NamespaceURI) switch
    {
        ("Invoice", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2") => "ubl",
        ("CreditNote", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2") => "ubl",
        ("CrossIndustryInvoice", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100") => "cii",
        ("CrossDomainAcknowledgementAndResponse", _) => "cdar",
        _ => null,
    };

    /// <summary>Writes every invoice found, also those inside unit test sets, as a file of its own.</summary>
    public static void Collect(string outDir, IEnumerable<string> inputs)
    {
        var counts = new Dictionary<string, int>();
        foreach (string input in inputs)
        {
            IEnumerable<string> files = File.Exists(input)
                ? new[] { input }
                : Directory.EnumerateFiles(input, "*.xml", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal);
            foreach (string file in files) Collect(outDir, file, counts);
        }
        Console.WriteLine(string.Join(", ", counts.Select(p => p.Value + " " + p.Key)));
    }

    private static void Collect(string outDir, string file, Dictionary<string, int> counts)
    {
        var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        try { doc.Load(file); }
        catch (XmlException) { return; }
        XmlElement root = doc.DocumentElement!;
        IEnumerable<XmlElement> found = Kind(root) is not null
            ? new[] { root }
            : root.GetElementsByTagName("*").Cast<XmlElement>().Where(e => Kind(e) is not null).ToList();
        foreach (XmlElement e in found)
        {
            string kind = Kind(e)!;
            int n = counts[kind] = counts.GetValueOrDefault(kind) + 1;
            Directory.CreateDirectory(Path.Combine(outDir, kind));
            string content = ReferenceEquals(e, root)
                ? string.Concat(doc.ChildNodes.Cast<XmlNode>().Where(c => c.NodeType is not (XmlNodeType.XmlDeclaration or XmlNodeType.DocumentType)).Select(c => c.OuterXml))
                : e.OuterXml;
            string name = $"{n:0000}-{Path.GetFileNameWithoutExtension(file).Replace(' ', '_')}.xml";
            File.WriteAllText(Path.Combine(outDir, kind, name), "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + content);
        }
    }
}
