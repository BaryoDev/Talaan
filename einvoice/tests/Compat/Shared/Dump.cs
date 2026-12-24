using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>Writes all public properties of an object graph as text, to compare what was read.</summary>
public static class Dump
{
    public static string Of(object value)
    {
        StringBuilder result = new StringBuilder();
        Write(result, "", value, 0);
        return result.ToString();
    }

    private static void Write(StringBuilder result, string path, object value, int depth)
    {
        if (depth > 12)
        {
            throw new InvalidOperationException("Object graph too deep at " + path);
        }
        switch (value)
        {
            case null:
                result.Append(path).Append(" = null\n");
                return;
            case string text:
                result.Append(path).Append(" = \"").Append(text).Append("\"\n");
                return;
            case byte[] bytes:
                result.Append(path).Append(" = ").Append(Convert.ToBase64String(bytes)).Append('\n');
                return;
            case DateTime date:
                result.Append(path).Append(" = ").Append(date.ToString("O", CultureInfo.InvariantCulture)).Append('\n');
                return;
            case Enum:
            case IFormattable:
            case bool:
                result.Append(path).Append(" = ").Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
                return;
            case IEnumerable list:
                int index = 0;
                foreach (object item in list)
                {
                    Write(result, path + "[" + index++ + "]", item, depth + 1);
                }
                result.Append(path).Append(".Count = ").Append(index).Append('\n');
                return;
        }

        result.Append(path).Append(" : ").Append(value.GetType().Name).Append('\n');
        foreach (PropertyInfo property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.Name != "ReadProblems" && p.Name != "ThirdPartyPayments") // only in EveryInvoice
            .Where(p => !IsAlias(p))
            .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            Write(result, path + "." + property.Name, property.GetValue(value), depth + 1);
        }
    }

    /// <summary>A second name of a value, see ObsoleteMembers.cs of EveryInvoice. 18.0.1 has no obsolete property.</summary>
    internal static bool IsAlias(PropertyInfo property)
    {
        return Attribute.IsDefined(property, typeof(ObsoleteAttribute));
    }
}
