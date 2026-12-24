using System.Reflection;

namespace Compat.Tests;

internal static class Paths
{
    public static string PackageRoot => Get("PackageRoot");
    public static string Root => Get("EinvoiceRoot");
    public static string Configuration => Get("Configuration");

    private static string Get(string key)
    {
        return typeof(Paths).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value;
    }
}
