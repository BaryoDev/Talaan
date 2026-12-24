using System.Reflection;
using EveryInvoice.Validation;

namespace EveryInvoice.Cli;

/// <summary>A mistake in the command, or a problem the user can fix. Shown without a stack trace.</summary>
internal sealed class CommandException : Exception
{
    public CommandException(string message) : base(message) { }
}

internal static class Program
{
    private const string Help = """
        everyinvoice checks electronic invoices with the official rule files.

        everyinvoice validate <file.xml|file.pdf> [...]       check files and print a report
        everyinvoice validate --batch <list> --out <file>     check every file named in <list>, one JSON line each
          --ruleset <name>   use these rules (see: everyinvoice rules list). Without it, single files are
                             checked by the profile they declare, and a batch exactly as the
                             official German checker does it
          --rules <folder>   use rule files from a folder
          --german           explain in German
          --threads <n>      number of files checked at once in a batch
        everyinvoice extract <file.pdf> [<out.xml>]           take the invoice XML out of a PDF
          --force            replace <out.xml> if it is already there
        everyinvoice extract --batch <list> --out-dir <dir>   the same for every file named in <list>
        everyinvoice rules list                               show the rule sets
        everyinvoice rules fetch <name> [--yes]               download a rule set that may not be redistributed

        Exit code: 0 all valid, 1 at least one file not valid, 2 the command could not be run.
        A passed check means the listed rules were run and none of them failed. It is not tax advice.
        """;

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        return Run(args);
    }

    internal static int Run(string[] args)
    {
        try
        {
            var command = new Arguments(args);
            switch (command.Next())
            {
                case "validate": return ValidateCommand.Run(command);
                case "extract": return ExtractCommand.Run(command);
                case "rules": return RulesCommand.Run(command);
                case null or "help" or "--help" or "-h":
                    Console.WriteLine(Help);
                    return 0;
                case "--version" or "version":
                    Console.WriteLine(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
                    return 0;
                case var other:
                    throw new CommandException($"Unknown command '{other}'. Run everyinvoice --help.");
            }
        }
        catch (Exception e) when (e is CommandException or IOException or InvalidDataException or UnauthorizedAccessException or HttpRequestException
            or TaskCanceledException or System.Xml.XmlException)
        {
            Console.Error.WriteLine("everyinvoice: " + e.Message);
            return 2;
        }
    }
}

/// <summary>Reads options in any order; what is left over are the file names.</summary>
internal sealed class Arguments
{
    private readonly List<string> _args;

    public Arguments(IEnumerable<string> args) => _args = args.ToList();

    public string? Next()
    {
        if (_args.Count == 0) return null;
        var first = _args[0];
        _args.RemoveAt(0);
        return first;
    }

    public string? Option(string name)
    {
        var at = _args.IndexOf(name);
        if (at < 0) return null;
        if (at + 1 >= _args.Count) throw new CommandException($"Option {name} needs a value.");
        var value = _args[at + 1];
        _args.RemoveRange(at, 2);
        return value;
    }

    public bool Flag(string name) => _args.Remove(name);

    public IReadOnlyList<string> Rest()
    {
        if (_args.FirstOrDefault(a => a.StartsWith("--", StringComparison.Ordinal)) is { } unknown)
            throw new CommandException($"Unknown option {unknown}. Run everyinvoice --help.");
        return _args;
    }
}

/// <summary>Reads an invoice file, taking the XML out of a PDF when needed.</summary>
internal static class InvoiceFile
{
    /// <returns>The XML, and a sentence if the PDF holds the invoice in other formats too.</returns>
    public static (byte[] Xml, string? Note) Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (!EmbeddedInvoice.IsPdf(bytes)) return (bytes, null);
        var invoice = EmbeddedInvoice.Extract(bytes);
        return (invoice.Xml, invoice.Note);
    }
}
