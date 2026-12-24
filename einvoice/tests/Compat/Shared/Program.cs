#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

public static class Program
{
    /// <summary>Usage: export folder. Writes all scenarios in all versions, profiles and formats.</summary>
    public static int Main(string[] args)
    {
        if (args.Length != 2 || args[0] != "export")
        {
            Console.Error.WriteLine("Usage: export <folder>");
            return 2;
        }
        Runner.Export(args[1]);
        return 0;
    }
}
