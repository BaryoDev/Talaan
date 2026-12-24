using System.Diagnostics;
using System.Text.Json;
#if HAS_RULES
using Resibo.Validation;
using Resibo.Rules;
#endif

/// <summary>The library's checker, or an honest "not built yet" in a build made with WITHOUT_RULES=1.</summary>
internal static class Checker
{
#if HAS_RULES
    private static readonly Dictionary<string, InvoiceChecker> Checkers = new();

    public static void Write(Utf8JsonWriter writer, byte[] xml, string country)
    {
        var watch = Stopwatch.StartNew();
        if (!Checkers.TryGetValue(country, out var checker))
            Checkers[country] = checker = new InvoiceChecker(country == "pl" ? PolishRules.Fa3 : GermanRules.Current);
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

    public static byte[]? Extract(byte[] pdf) => EmbeddedInvoice.Extract(pdf).Xml;
#else
    public static void Write(Utf8JsonWriter writer, byte[] xml, string country) => writer.WriteBoolean("notBuilt", true);

    public static byte[]? Extract(byte[] pdf) => throw new NotSupportedException("Reading PDF files is not in this build yet.");
#endif
}
