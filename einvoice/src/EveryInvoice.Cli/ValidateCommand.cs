using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using EveryInvoice.Validation;

namespace EveryInvoice.Cli;

internal static class ValidateCommand
{
    public static int Run(Arguments args)
    {
        var batch = args.Option("--batch");
        var output = args.Option("--out");
        var ruleSet = args.Option("--ruleset");
        var rules = args.Option("--rules");
        var threads = args.Option("--threads") is { } t
            ? int.TryParse(t, out var n) && n > 0 ? n : throw new CommandException("--threads needs a number above 0.")
            : Environment.ProcessorCount;
        var german = args.Flag("--german");
        var files = args.Rest();

        if (batch is not null)
        {
            if (files.Count > 0) throw new CommandException("Give either --batch or file names, not both.");
            return Batch(RuleSets.Create(ruleSet, rules), batch, output ?? throw new CommandException("--batch needs --out <file>."), threads);
        }
        if (files.Count == 0) throw new CommandException("Name at least one file to check.");

        // A person wants the rules for whatever file it is. A batch repeats the official checker, see
        // ARCHITECTURE.md; --ruleset by-profile gives a batch the same rules as here.
        var checker = RuleSets.Create(ruleSet ?? (rules is null ? "by-profile" : null), rules);
        var allValid = true;
        foreach (var file in files) allValid &= Report.Print(file, Check(checker, file), german);
        return allValid ? 0 : 1;
    }

    /// <summary>Never throws for a bad input file: the reason ends up in the result.</summary>
    private static (CheckResult? Result, string? Error, string? Note) Check(InvoiceChecker checker, string file)
    {
        try
        {
            var (xml, note) = InvoiceFile.Read(file);
            using var stream = new MemoryStream(xml, false);
            return (checker.Check(stream), null, note);
        }
        catch (Exception e)
        {
            return (null, e is IOException or InvalidDataException or UnauthorizedAccessException ? e.Message : e.GetType().Name + ": " + e.Message, null);
        }
    }

    private static int Batch(InvoiceChecker checker, string list, string output, int threads)
    {
        var files = File.ReadAllLines(list).Where(l => l.Length > 0).ToArray();
        var allValid = true;
        using var writer = new StreamWriter(output, false, new UTF8Encoding(false));
        // In slices, so results stay in input order and memory stays small for long lists. Each line
        // is written as soon as those before it are done: whatever happens to a later file, or to
        // this program, the finished results are in the file.
        foreach (var slice in files.Chunk(Math.Max(64, threads * 16)))
        {
            var lines = new string?[slice.Length];
            var next = 0;
            Parallel.For(0, slice.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var (result, error, note) = Check(checker, slice[i]);
                // The fields of the result file are fixed, so this goes to the error output.
                if (note is not null) Console.Error.WriteLine($"{slice[i]}: {note}");
                if (result?.IsValid != true) Volatile.Write(ref allValid, false);
                var json = ToJson(slice[i], result, error);
                lock (lines)
                {
                    lines[i] = json;
                    if (i != next) return;
                    for (; next < lines.Length && lines[next] is { } line; next++)
                    {
                        writer.WriteLine(line);
                        lines[next] = null;
                    }
                    writer.Flush();
                }
            });
        }
        return allValid ? 0 : 1;
    }

    private static string ToJson(string file, CheckResult? result, string? error)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("file", file);
            json.WriteBoolean("valid", result?.IsValid ?? false);
            json.WriteString("scenario", result?.Scenario);
            json.WriteBoolean("schemaValid", result?.SchemaValid ?? false);
            json.WriteStartArray("findings");
            foreach (var f in result?.Findings ?? Array.Empty<Finding>())
            {
                json.WriteStartObject();
                json.WriteString("id", f.RuleId);
                json.WriteString("severity", f.Severity.ToString().ToLowerInvariant());
                json.WriteString("location", f.Location);
                json.WriteString("message", f.Message);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteString("error", error ?? result?.Error);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
