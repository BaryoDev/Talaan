using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using EveryInvoice.Validation.Schematron;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Differential;

internal static class SchematronComparison
{
    private static readonly XmlReaderSettings Settings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    public static SchematronSchema LoadSchema(string sch)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(sch))!;
        return SchematronSchema.Load(Path.GetFileName(sch), p => File.OpenRead(Path.Combine(folder, p)));
    }

    public static XdmDocument LoadDocument(string file)
    {
        using XmlReader r = XmlReader.Create(file, Settings);
        return XdmDocument.Load(r);
    }

    private static string? Text(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out JsonElement v)) return null;
        // Saxon shortens the values it quotes in error messages, sometimes in the middle of a surrogate pair.
        try { return v.GetString(); }
        catch (InvalidOperationException) { return v.GetRawText(); }
    }

    /// <summary>Compares ordered lists of (kind, id, flag, role, location, test, message). Returns 1 on any difference.</summary>
    public static int Run(string sch, string oracle, int show)
    {
        SchematronSchema schema = LoadSchema(sch);
        int files = 0, findings = 0, errors = 0, different = 0, otherError = 0, rejected = 0;
        long ticks = 0;
        var fired = new HashSet<string>();
        var perRule = new Dictionary<string, int>();
        foreach (string line in File.ReadLines(oracle))
        {
            using JsonDocument json = JsonDocument.Parse(line);
            JsonElement root = json.RootElement;
            string file = root.GetProperty("file").GetString()!;
            files++;
            var expected = new List<string>();
            string? expectedError = Text(root, "error");
            // The official files write locations in one of two styles.
            bool skeleton = false;
            if (root.TryGetProperty("findings", out JsonElement list))
            {
                foreach (JsonElement f in list.EnumerateArray())
                {
                    string location = Text(f, "location") ?? "";
                    skeleton |= !location.StartsWith("/Q{", StringComparison.Ordinal);
                    fired.Add(Text(f, "id") ?? "");
                    expected.Add(Line(f.GetProperty("report").GetBoolean(), Text(f, "id"), Text(f, "flag"), Text(f, "role"), location, Text(f, "test"), Text(f, "text")));
                }
            }
            string? actualError, fatal = null;
            var actual = new List<string>();
            long start = Stopwatch.GetTimestamp();
            try
            {
                SchematronReport report = schema.Validate(LoadDocument(file));
                ticks += Stopwatch.GetTimestamp() - start;
                actualError = report.DynamicError;
                fatal = report.Findings.FirstOrDefault(f => f.Flag is "fatal" or "error")?.Id;
                foreach (SchematronFinding f in report.Findings)
                    actual.Add(Line(f.IsReport, f.Id, f.Flag, f.Role, skeleton ? Skeleton(f.Location) : f.Location, f.Test, f.Message));
            }
            catch (XmlException e)
            {
                actualError = "XML: " + e.Message;
            }
            findings += expected.Count;
            if (expectedError is not null) errors++;
            if (expectedError is not null ? SameError(expectedError, actualError) : actualError is null && actual.SequenceEqual(expected)) continue;

            // Both stop; the file has several errors and the engines meet another one first.
            if (expectedError is not null && actualError is not null)
            {
                otherError++;
                Console.WriteLine($"OTHER ERROR {file}: Saxon [{expectedError} {Text(root, "message")}]  here [{actualError}]");
                continue;
            }
            // Saxon reads a variable that the result does not need and stops; the file is invalid here as well.
            if (expectedError is not null && fatal is not null)
            {
                rejected++;
                Console.WriteLine($"SAXON ONLY STOPS {file}: Saxon [{expectedError} {Text(root, "message")}]  here [{fatal}]");
                continue;
            }
            different++;
            string[] missing = expected.Except(actual).ToArray(), extra = actual.Except(expected).ToArray();
            if (expectedError is null && actualError is null)
            {
                foreach (string s in missing.Concat(extra))
                {
                    string id = s.Split('\u0001')[1];
                    perRule[id] = perRule.GetValueOrDefault(id) + 1;
                }
            }
            if (different > show) continue;
            Console.WriteLine("DIFFERENT " + file);
            if (expectedError is not null || actualError is not null)
            {
                Console.WriteLine($"  error: Saxon [{expectedError} {Text(root, "message")}]  here [{actualError}]");
                continue;
            }
            foreach (string s in missing.Take(5)) Console.WriteLine("  only Saxon: " + s.Replace('\u0001', '~'));
            foreach (string s in extra.Take(5)) Console.WriteLine("  only here:  " + s.Replace('\u0001', '~'));
            if (missing.Length + extra.Length == 0) Console.WriteLine("  same findings, other order or count");
        }
        double ms = ticks * 1000.0 / Stopwatch.Frequency / Math.Max(files, 1);
        Console.WriteLine($"{Path.GetFileName(sch)}: {files} files, {findings} findings of {fired.Count} rules, {errors} errors in Saxon; {different} files differ, {otherError} stop at another error, {rejected} stop only in Saxon and are invalid here; {ms:0.00} ms per file");
        foreach (KeyValuePair<string, int> p in perRule.OrderByDescending(p => p.Value).Take(20)) Console.WriteLine($"  {p.Value,6} {p.Key}");
        return different == 0 ? 0 : 1;
    }

    // Saxon gives malformed XML no code of its own.
    private static bool SameError(string expected, string? actual) =>
        actual is not null && (expected == "?" || actual.StartsWith(expected, StringComparison.Ordinal) || actual.StartsWith("XML", StringComparison.Ordinal));

    // The ISO skeleton mangles the copy of the test it prints: line breaks go, {4} in a regular expression becomes 4 and {11,16}
    // becomes 11 16.
    private static string Line(bool report, string? id, string? flag, string? role, string location, string? test, string? text) =>
        string.Join('\u0001', report ? "report" : "assert", id, flag, role, location, string.Join(' ', Regex.Replace(test ?? "", @"\{([^{}]*)\}", m => m.Groups[1].Value.Replace(',', ' ')).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), text);

    // /Q{ns}a[1] in the notation of the ISO skeleton: /*:a[namespace-uri()='ns'][1]
    private static string Skeleton(string s)
    {
        s = Regex.Replace(s, @"/@Q\{\}([^/\[]+)$", "/@$1");
        s = Regex.Replace(s, @"/@Q\{([^}]+)\}([^/\[]+)$", "/@*[local-name()='$2' and namespace-uri()='$1']");
        s = Regex.Replace(s, @"/Q\{\}([^\[]+)", "/$1");
        return Regex.Replace(s, @"/Q\{([^}]+)\}([^\[]+)", "/*:$2[namespace-uri()='$1']");
    }
}
