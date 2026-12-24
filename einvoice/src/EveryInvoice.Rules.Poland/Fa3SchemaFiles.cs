using System.Reflection;
using System.Text;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Ksef;

/// <summary>The embedded FA(3) schema files, loaded without going to the network.</summary>
internal sealed class Fa3SchemaFiles : RuleFiles
{
    public const string Entry = "schemat_FA(3)_v1-0E.xsd";

    private const string ImportedFrom = "http://crd.gov.pl/xml/schematy/dziedzinowe/mf/2022/01/05/eD/DefinicjeTypy/StrukturyDanych_v10-0E.xsd";
    private static readonly Assembly Assembly = typeof(Fa3SchemaFiles).Assembly;

    public override IEnumerable<string> Paths => Assembly.GetManifestResourceNames();

    public override Stream? TryOpen(string path)
    {
        var stream = Assembly.GetManifestResourceStream(path);
        if (stream is null || path != Entry) return stream;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var schema = reader.ReadToEnd().Replace("schemaLocation=\"" + ImportedFrom + "\"",
            "schemaLocation=\"bazowe/StrukturyDanych_v10-0E.xsd\"");
        return new MemoryStream(Encoding.UTF8.GetBytes(schema));
    }
}
