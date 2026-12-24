using EveryInvoice.Validation;

namespace EveryInvoice.Cli;

internal static class ExtractCommand
{
    public static int Run(Arguments args)
    {
        var batch = args.Option("--batch");
        var folder = args.Option("--out-dir");
        var force = args.Flag("--force");
        var files = args.Rest();
        if (batch is null)
        {
            if (files.Count is < 1 or > 2) throw new CommandException("Usage: everyinvoice extract <file.pdf> [<out.xml>] [--force]");
            var target = files.Count == 2 ? files[1] : files[0] + ".xml";
            if (File.Exists(target) && !force) throw new CommandException($"{target} is already there and was not changed. Add --force to replace it.");
            var invoice = EmbeddedInvoice.Extract(File.ReadAllBytes(files[0]));
            // CreateNew, so a file that appeared in the meantime is not lost either.
            using (var stream = new FileStream(target, force ? FileMode.Create : FileMode.CreateNew)) stream.Write(invoice.Xml);
            Console.WriteLine($"{invoice.FileName} written to {target}");
            if (invoice.Note is not null) Console.WriteLine(invoice.Note);
            return 0;
        }

        if (folder is null) throw new CommandException("--batch needs --out-dir <folder>.");
        Directory.CreateDirectory(folder);
        var failed = 0;
        // Two PDFs of the same name in different folders would be written to the same place.
        var written = new Dictionary<string, string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var file in File.ReadAllLines(batch).Where(l => l.Length > 0))
        {
            try
            {
                var name = Path.GetFileName(file) + ".xml";
                var invoice = EmbeddedInvoice.Extract(File.ReadAllBytes(file));
                if (written.TryGetValue(name, out var other))
                    throw new InvalidDataException($"not extracted, because {name} already holds the invoice of {other}.");
                File.WriteAllBytes(Path.Combine(folder, name), invoice.Xml);
                written.Add(name, file);
                if (invoice.Note is not null) Console.WriteLine($"{file}: {invoice.Note}");
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                failed++;
                Console.Error.WriteLine($"{file}: {e.Message}");
            }
        }
        return failed == 0 ? 0 : 1;
    }
}
