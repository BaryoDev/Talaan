using System.Xml;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>Resolves schema includes and imports inside the rule files, and nowhere else.</summary>
internal sealed class RuleFileResolver : XmlResolver
{
    public const string Base = "everyinvoice://rules/";
    private readonly RuleFiles _files;

    public RuleFileResolver(RuleFiles files) => _files = files;

    public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
    {
        var uri = absoluteUri.OriginalString;
        if (!uri.StartsWith(Base, StringComparison.Ordinal))
            throw new XmlException("Rule files may only refer to other rule files: " + uri);
        return _files.Open(Uri.UnescapeDataString(uri.Substring(Base.Length)));
    }
}
