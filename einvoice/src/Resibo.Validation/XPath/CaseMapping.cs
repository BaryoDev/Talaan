using System.Text;

namespace Resibo.Validation.XPath;

internal static class CaseMapping
{
    public static string ToUpper(string s) => s.ToUpperInvariant();
    public static string ToLower(string s) => s.ToLowerInvariant();
}
