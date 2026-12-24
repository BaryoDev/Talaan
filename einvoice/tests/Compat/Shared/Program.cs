#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

public static class Program
{
    /// <summary>
    /// export folder: writes all scenarios in all versions, profiles and formats.
    /// coverage: lists what each format does with each property.
    /// export-pdf folder source.pdf ...: puts an invoice into copies of the given files, for eng/verapdf/check.sh.
    /// </summary>
    public static int Main(string[] args)
    {
        if (args.Length > 2 && args[0] == "export-pdf")
        {
            foreach (string source in args.Skip(2))
            {
                Runner.ExportPdf(args[1], source);
            }
            return 0;
        }
        if (args.Length == 1 && args[0] == "coverage")
        {
            foreach ((string target, string path, string result) in PropertyWalk.Coverage())
            {
                Console.WriteLine(target + "\t" + path + "\t" + result);
            }
            return 0;
        }
        if (args.Length != 2 || args[0] != "export")
        {
            Console.Error.WriteLine("Usage: export <folder> | export-pdf <folder> <source.pdf>... | coverage");
            return 2;
        }
        Runner.Export(args[1]);
        return 0;
    }
}
