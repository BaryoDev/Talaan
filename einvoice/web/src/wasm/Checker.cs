using System.Diagnostics;
using System.Text.Json;
#if HAS_RULES
using EveryInvoice.Validation;
using EveryInvoice.Rules;
#endif

/// <summary>The library's checker, or an honest "not built yet" in a build made with WITHOUT_RULES=1.</summary>
internal static class Checker
{
#if HAS_RULES
    private static readonly Dictionary<RuleSet, InvoiceChecker> Checkers = new();

    public static void Write(Utf8JsonWriter writer, byte[] xml, string country, DateTime today)
    {
        var watch = Stopwatch.StartNew();
        // The German rules come first. ZUGFeRD profiles they do not know go to the ZUGFeRD rules.
        var last = country == "pl" ? PolishRules.Fa3 : FacturXRules.For(today);
        if (!Checkers.TryGetValue(last, out var checker))
            Checkers[last] = checker = country == "pl" ? new InvoiceChecker(last) : new InvoiceChecker(GermanRules.Current, last);
        var result = checker.Check(new MemoryStream(xml));

        writer.WriteBoolean("accepted", result.IsValid);
        writer.WriteBoolean("formatValid", result.SchemaValid);
        writer.WriteString("scenario", result.Scenario);
        if (result.Error is not null) writer.WriteString("error", result.Error);
        writer.WriteNumber("milliseconds", watch.ElapsedMilliseconds);

        writer.WriteStartArray("findings");
        foreach (var finding in result.Findings)
        {
            writer.WriteStartObject();
            writer.WriteString("id", finding.RuleId);
            writer.WriteString("severity", finding.Severity.ToString().ToLowerInvariant());
            writer.WriteString("message", finding.Message);
            writer.WriteString("location", finding.Location);
            writer.WriteString("source", finding.Source);
            if (finding.Line is int line) writer.WriteNumber("line", line);
            writer.WriteBoolean("format", finding.IsFormatError);
            writer.WriteString("hint", finding.Hint);
            writer.WriteString("hintGerman", finding.HintGerman);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();

        writer.WriteStartArray("checked");
        foreach (var rules in result.RulesChecked)
        {
            writer.WriteStartObject();
            writer.WriteString("name", rules.Name);
            writer.WriteString("version", rules.Version);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    public static (byte[]? Xml, string? Note) Extract(byte[] pdf)
    {
        var file = EmbeddedInvoice.Extract(pdf);
        return (file.Xml, file.Note);
    }
#else
    public static void Write(Utf8JsonWriter writer, byte[] xml, string country, DateTime today) => writer.WriteBoolean("notBuilt", true);

    public static (byte[]? Xml, string? Note) Extract(byte[] pdf) => throw new NotSupportedException("Reading PDF files is not in this build yet.");
#endif
}
