using System.Collections;
using System.Reflection;
using s2industries.ZUGFeRD;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>
/// Fills an invoice with seeded random values through reflection, so that every property of the
/// object model takes part in the comparison. The result is not a valid invoice.
/// </summary>
public static class RandomInvoice
{
    /// <summary>
    /// The codes of the released package. EveryInvoice has more, and both sides need the same invoices.
    /// "Unknown" is left out: it cannot be saved any more (R12).
    /// </summary>
    public static HashSet<string> Codes = new HashSet<string>(typeof(InvoiceDescriptor).Assembly.GetExportedTypes().Where(t => t.IsEnum)
        .SelectMany(t => Enum.GetNames(t).Where(n => n != "Unknown").Select(n => t.Name + "." + n)));

    private static readonly string[] Texts =
    {
        "Text", "Zwei Wörter", "a < b & c", " Rand ", "", "Zeile 1\r\nZeile 2", "0123", "Größe \u20ac", "x#y#z", "\"q\"", "https://example.com/a?b=1&c=2"
    };

    public static InvoiceDescriptor Create(int seed)
    {
        Random random = new Random(seed);
        // Low seeds leave many values empty, others fill nearly everything.
        double fill = new[] { 0.35, 0.6, 0.85, 1.0 }[seed % 4];
        InvoiceDescriptor invoice = (InvoiceDescriptor)Make(typeof(InvoiceDescriptor), random, fill, 0);

        // The released package overflows the stack in UBL when a line is its own ancestor, so parents always come first.
        PropertyInfo lineId = typeof(AssociatedDocument).GetProperty("LineID");
        PropertyInfo parentLineId = typeof(AssociatedDocument).GetProperty("ParentLineID");
        for (int i = 0; i < invoice.TradeLineItems.Count; i++)
        {
            AssociatedDocument document = invoice.TradeLineItems[i].AssociatedDocument;
            if (document != null)
            {
                lineId.SetValue(document, (i + 1).ToString());
                parentLineId.SetValue(document, i > 0 && random.Next(3) == 0 ? random.Next(1, i + 1).ToString() : null);
            }
        }
        return invoice;
    }

    private static object Make(Type type, Random random, double fill, int depth)
    {
        if (type == typeof(AbstractTradeAllowanceCharge))
        {
            type = random.Next(2) == 0 ? typeof(TradeAllowance) : typeof(TradeCharge);
        }

        object result = type == typeof(TradeLineItem)
            ? new TradeLineItem((random.Next(90) + 1).ToString())
            : type.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null) != null
                ? Activator.CreateInstance(type, true)
                : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);

        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            MethodInfo setter = property.GetSetMethod(true) ?? property.DeclaringType.GetProperty(property.Name).GetSetMethod(true);
            if (setter == null || property.Name is "ChargeIndicator" or "ReadProblems" or "ThirdPartyPayments" || Dump.IsAlias(property))
            {
                continue;
            }
            object value = Value(property.PropertyType, random, fill, depth);
            if (value != null)
            {
                setter.Invoke(result, new[] { value });
            }
        }
        return result;
    }

    /// <summary>Null means: leave the default of the class.</summary>
    private static object Value(Type type, Random random, double fill, int depth)
    {
        if (random.NextDouble() > fill)
        {
            return null;
        }

        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string))
        {
            return Texts[random.Next(Texts.Length)];
        }
        if (type == typeof(bool))
        {
            return random.Next(2) == 0;
        }
        if (type == typeof(int))
        {
            return random.Next(-2, 90);
        }
        if (type == typeof(decimal))
        {
            decimal[] scales = { 1m, 0.1m, 0.01m, 0.005m, 0.0001m, 0.000001m };
            return random.Next(-200, 100000) * scales[random.Next(scales.Length)];
        }
        if (type == typeof(DateTime))
        {
            return new DateTime(2020, 1, 1).AddDays(random.Next(3000)).AddMinutes(random.Next(1440));
        }
        if (type == typeof(byte[]))
        {
            byte[] data = new byte[random.Next(1, 100)];
            random.NextBytes(data);
            return data;
        }
        if (type.IsEnum)
        {
            object[] values = Enum.GetValues(type).Cast<object>().Where(v => Codes.Contains(type.Name + "." + v)).ToArray();
            return values[random.Next(values.Length)];
        }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            IList list = (IList)Activator.CreateInstance(type);
            int count = random.Next(0, 4);
            for (int i = 0; i < count; i++)
            {
                Type item = type.GetGenericArguments()[0];
                list.Add(item == typeof(string) ? Texts[random.Next(Texts.Length)] : Make(item, random, fill, depth + 1));
            }
            return list;
        }
        if (type.Namespace == "s2industries.ZUGFeRD")
        {
            return Make(type, random, fill, depth + 1);
        }
        throw new NotSupportedException(type.FullName);
    }
}
