using Resibo.Validation;

namespace Resibo.Cli;

internal static class ExtractCommand
{
    public static int Run(Arguments args)
    {
        var batch = args.Option("--batch");
        var folder = args.Option("--out-dir");
        var files = args.Rest();
        if (batch is null)
        {
            if (files.Count is < 1 or > 2) throw new CommandException("Usage: resibo extract <file.pdf> [<out.xml>]");
            var invoice = EmbeddedInvoice.Extract(File.ReadAllBytes(files[0]));
            var target = files.Count == 2 ? files[1] : files[0] + ".xml";
            File.WriteAllBytes(target, invoice.Xml);
            Console.WriteLine($"{invoice.FileName} written to {target}");
            return 0;
        }

        if (folder is null) throw new CommandException("--batch needs --out-dir <folder>.");
        Directory.CreateDirectory(folder);
        var failed = 0;
        foreach (var file in File.ReadAllLines(batch).Where(l => l.Length > 0))
        {
            try
            {
                File.WriteAllBytes(Path.Combine(folder, Path.GetFileName(file) + ".xml"), EmbeddedInvoice.Extract(File.ReadAllBytes(file)).Xml);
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
