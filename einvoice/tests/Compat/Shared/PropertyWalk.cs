using System.Collections;
using System.Reflection;
using s2industries.ZUGFeRD;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>
/// Changes one property at a time in an invoice that has everything, and nothing else.
/// Shows what a format loses, and gives many files that are still valid.
/// </summary>
public static class PropertyWalk
{
    /// <summary>One changed invoice. Value is null if the property was removed.</summary>
    public sealed record Step(string Base, string Path, object Value, Func<InvoiceDescriptor> Build);

    // Set by Save, the other half of a property that exists twice, or only in EveryInvoice.
    private static readonly HashSet<string> Skipped = new HashSet<string> { "Profile", "ChargeIndicator", "ReadProblems", "ThirdPartyPayments" };

    // Payment by direct debit and by card exclude each other and a transfer, and service charges change the sums.
    private static readonly (string Name, Func<InvoiceDescriptor> Build, string[] Paths)[] Bases =
    {
        ("everything", Scenarios.Everything, new[] { "." }),
        ("direct-debit", () => Scenarios.All().First(s => s.Key == "direct-debit").Value(), new[] { ".PaymentMeans", ".DebitorBankAccounts" }),
        ("card", () => Scenarios.All().First(s => s.Key == "card").Value(), new[] { ".PaymentMeans" }),
        ("logistics-charge", () => Scenarios.All().First(s => s.Key == "logistics-charge").Value(), new[] { ".ServiceCharges" })
    };

    /// <summary>Gives each property without a value one, and each property with a value another one.</summary>
    public static IEnumerable<Step> Changes()
    {
        foreach ((string name, Func<InvoiceDescriptor> build, string[] paths) in Bases)
        {
            foreach ((string path, PropertyInfo property, object current) in Leaves(build(), "", 0).ToArray())
            {
                if (paths.Any(p => path.StartsWith(p, StringComparison.Ordinal)))
                {
                    object value = Other(property, current);
                    yield return new Step(name, path, value, () => With(build, path, value));
                }
            }
        }
    }

    /// <summary>
    /// What happens to each property in each format: "kept" comes back from the reader, "written" is in the file but does not come back,
    /// "lost" changes nothing in the file, "error" cannot be saved.
    /// </summary>
    public static IEnumerable<(string Target, string Path, string Result)> Coverage()
    {
        foreach ((ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format) in new[]
                 {
                     (ZUGFeRDVersion.Version1, Profile.Extended, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version20, Profile.Extended, ZUGFeRDFormats.CII),
                     (ZUGFeRDVersion.Version23, Profile.Minimum, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version23, Profile.BasicWL, ZUGFeRDFormats.CII),
                     (ZUGFeRDVersion.Version23, Profile.Basic, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII),
                     (ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII),
                     (ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)
                 })
        {
            string target = version + "." + profile + "." + format;
            Dictionary<string, string> untouched = Bases.ToDictionary(b => b.Name, b => Convert.ToBase64String(Write(b.Build(), version, profile, format)));
            foreach (Step step in Changes())
            {
                string result;
                try
                {
                    byte[] data = Write(step.Build(), version, profile, format);
                    InvoiceDescriptor loaded = InvoiceDescriptor.Load(new MemoryStream(data));
                    result = Equals(Dump.Of(Get(loaded, step.Path)), Dump.Of(step.Value)) ? "kept"
                        : Convert.ToBase64String(data) == untouched[step.Base] ? "lost"
                        : step.Value is string text && Dump.Of(loaded).Contains(text, StringComparison.Ordinal) ? "elsewhere" : "written";
                }
                catch (Exception ex)
                {
                    result = "error " + ex.Message.Split('\n')[0];
                }
                yield return (target, (step.Base == "everything" ? "" : step.Base + ":") + step.Path, result);
            }
        }
    }

    private static byte[] Write(InvoiceDescriptor invoice, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        using MemoryStream stream = new MemoryStream();
        invoice.Save(stream, version, profile, format);
        return stream.ToArray();
    }

    /// <summary>Removes each property that may be missing.</summary>
    public static IEnumerable<Step> Removals()
    {
        foreach ((string name, Func<InvoiceDescriptor> build, string[] paths) in Bases)
        {
            InvoiceDescriptor full = build();
            foreach ((string path, PropertyInfo property, object current) in Leaves(full, "", 0).Concat(Objects(full, "", 0)).ToArray())
            {
                if (path.EndsWith(".AssociatedDocument.LineID", StringComparison.Ordinal))
                {
                    continue; // ends the released package with a stack overflow in UBL
                }
                bool canBeMissing = !property.PropertyType.IsValueType || Nullable.GetUnderlyingType(property.PropertyType) != null;
                if (canBeMissing && current != null && !(current is IList { Count: 0 }) && paths.Any(p => path.StartsWith(p, StringComparison.Ordinal)))
                {
                    yield return new Step(name, path, null, () => With(build, path, null));
                }
            }
        }
    }

    /// <summary>
    /// Adds one value of the full invoice to a simple one, which the released package writes correctly.
    /// Shows best what changes for somebody whose invoices are valid.
    /// </summary>
    public static IEnumerable<Step> Additions()
    {
        foreach (string scenario in new[] { "standard", "credit-note" })
        {
            Func<InvoiceDescriptor> build = () => Scenarios.All().First(s => s.Key == scenario).Value();
            foreach (string owner in new[] { "", ".Seller", ".Buyer", ".TradeLineItems[0]", ".TradeLineItems[0].AssociatedDocument", ".PaymentMeans", ".SellerContact", ".BuyerContact", ".CreditorBankAccounts[0]" })
            {
                object from = owner.Length == 0 ? Scenarios.Everything() : Get(Scenarios.Everything(), owner);
                foreach (PropertyInfo property in PropertiesOf(from.GetType()))
                {
                    string path = owner + "." + property.Name;
                    object value = property.GetValue(from);
                    if (value != null && !(value is IList { Count: 0 }) && Dump.Of(value) != Dump.Of(Get(build(), path)))
                    {
                        yield return new Step(scenario, path, value, () => With(build, path, Get(Scenarios.Everything(), path)));
                    }
                }
            }
        }
    }

    /// <summary>Invoices without a random part of the optional values.</summary>
    public static InvoiceDescriptor Subset(int seed)
    {
        Random random = new Random(seed);
        // Without these an invoice cannot be valid.
        string[] kept =
        {
            "InvoiceNo", "InvoiceDate", "TradeLineItems", "Taxes", "TradeAllowanceCharges", "Amount", ".Name", ".Country", "TaxRegistration", "CategoryCode",
            "TypeCode", "Percent", "UnitCode", "LineID", "ReferenceOrderNo", ".IBAN", "PaymentMeans", "SellerContact", ".Seller", ".Buyer", "City", "Postcode", "Address", "BusinessProcess"
        };
        InvoiceDescriptor invoice = Scenarios.Everything();
        double share = new[] { 0.1, 0.3, 0.6, 0.9 }[seed % 4];
        foreach (Step step in Removals().Where(s => s.Base == "everything").ToArray())
        {
            if (random.NextDouble() < share && !kept.Any(k => step.Path.EndsWith(k, StringComparison.Ordinal)))
            {
                Set(invoice, step.Path, null);
            }
        }
        InvoiceType[] types = { InvoiceType.Invoice, InvoiceType.Invoice, InvoiceType.CreditNote, InvoiceType.Correction, InvoiceType.SelfBilledInvoice, InvoiceType.PartialInvoice };
        invoice.Type = types[random.Next(types.Length)];
        return invoice;
    }

    /// <summary>The value at a path as text, null if there is none.</summary>
    public static object Get(InvoiceDescriptor invoice, string path)
    {
        object current = invoice;
        foreach (string part in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            int bracket = part.IndexOf('[');
            string name = bracket < 0 ? part : part[..bracket];
            current = current?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(current);
            if (bracket >= 0)
            {
                int index = int.Parse(part[(bracket + 1)..^1]);
                current = current is IList list && index < list.Count ? list[index] : null;
            }
        }
        return current;
    }

    /// <summary>All codes of an invoice that has everything.</summary>
    public static IEnumerable<(string Path, Type Type)> CodePaths()
    {
        return Leaves(Scenarios.Everything(), "", 0).Where(l => (Nullable.GetUnderlyingType(l.Item2.PropertyType) ?? l.Item2.PropertyType).IsEnum).Select(l => (l.Item1, l.Item2.PropertyType)).ToArray();
    }

    internal static InvoiceDescriptor With(Func<InvoiceDescriptor> build, string path, object value)
    {
        InvoiceDescriptor invoice = build();
        Set(invoice, path, value);
        return invoice;
    }

    private static void Set(InvoiceDescriptor invoice, string path, object value)
    {
        int dot = path.LastIndexOf('.');
        object owner = dot == 0 ? invoice : Get(invoice, path[..dot]);
        if (owner == null)
        {
            if (value == null)
            {
                return; // already gone
            }
            // The path leads through an object that the full invoice does not have.
            Set(invoice, path[..dot], Fill(PropertyAt(path[..dot]).PropertyType));
            owner = Get(invoice, path[..dot]);
        }
        PropertyInfo property = owner.GetType().GetProperty(path[(dot + 1)..], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (value == null && typeof(IList).IsAssignableFrom(property.PropertyType) && property.GetValue(owner) is IList list && !list.IsFixedSize)
        {
            list.Clear();
            return;
        }
        Setter(property).Invoke(owner, new[] { value });
    }

    private static PropertyInfo PropertyAt(string path)
    {
        Type type = typeof(InvoiceDescriptor);
        PropertyInfo property = null;
        foreach (string part in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            property = type.GetProperty(part.Split('[')[0], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            type = property.PropertyType.IsGenericType && typeof(IList).IsAssignableFrom(property.PropertyType) ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;
        }
        return property;
    }

    private static MethodInfo Setter(PropertyInfo property)
    {
        return property.GetSetMethod(true) ?? property.DeclaringType.GetProperty(property.Name).GetSetMethod(true);
    }

    private static IEnumerable<PropertyInfo> PropertiesOf(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(p => !Skipped.Contains(p.Name) && !Dump.IsAlias(p) && Setter(p) != null && (p.GetMethod.IsPublic || p.PropertyType.IsGenericType))
            .OrderBy(p => p.Name, StringComparer.Ordinal);
    }

    private static bool IsModel(Type type)
    {
        return type.Namespace == "s2industries.ZUGFeRD" && !type.IsEnum;
    }

    private static IEnumerable<(string, PropertyInfo, object)> Leaves(object owner, string path, int depth)
    {
        foreach (PropertyInfo property in PropertiesOf(owner.GetType()))
        {
            string here = path + "." + property.Name;
            object value = property.GetValue(owner);
            Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type != typeof(byte[]) && typeof(IList).IsAssignableFrom(type))
            {
                IList list = (IList)value;
                for (int i = 0; i < (list?.Count ?? 0); i++)
                {
                    if (IsModel(list[i].GetType()))
                    {
                        foreach ((string, PropertyInfo, object) leaf in Leaves(list[i], here + "[" + i + "]", depth + 1))
                        {
                            yield return leaf;
                        }
                    }
                }
            }
            else if (IsModel(type))
            {
                if (depth < 6)
                {
                    foreach ((string, PropertyInfo, object) leaf in Leaves(value ?? Empty(type), here, depth + 1))
                    {
                        yield return leaf;
                    }
                }
            }
            else
            {
                yield return (here, property, value);
            }
        }
    }

    private static IEnumerable<(string, PropertyInfo, object)> Objects(object owner, string path, int depth)
    {
        foreach (PropertyInfo property in PropertiesOf(owner.GetType()))
        {
            object value = property.GetValue(owner);
            string here = path + "." + property.Name;
            if (value is IList list && !(value is byte[]))
            {
                yield return (here, property, value);
                for (int i = 0; i < list.Count; i++)
                {
                    foreach ((string, PropertyInfo, object) inner in Objects(list[i], here + "[" + i + "]", depth + 1))
                    {
                        yield return inner;
                    }
                }
            }
            else if (value != null && IsModel(value.GetType()) && depth < 6)
            {
                yield return (here, property, value);
                foreach ((string, PropertyInfo, object) inner in Objects(value, here, depth + 1))
                {
                    yield return inner;
                }
            }
        }
    }

    private static object Empty(Type type)
    {
        ConstructorInfo constructor = type.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
        return constructor != null ? Activator.CreateInstance(type, true) : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
    }

    /// <summary>An object with a value in each of its own simple properties, so that writers do not skip it.</summary>
    private static object Fill(Type type)
    {
        object result = Empty(type);
        foreach (PropertyInfo property in PropertiesOf(type))
        {
            Type inner = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (!IsModel(inner) && !typeof(IList).IsAssignableFrom(inner))
            {
                Setter(property).Invoke(result, new[] { Other(property, null) });
            }
        }
        return result;
    }

    private static object Other(PropertyInfo property, object current)
    {
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(string))
        {
            return "Wert " + property.Name;
        }
        if (type == typeof(bool))
        {
            return !(bool)(current ?? false);
        }
        if (type == typeof(int))
        {
            return (int)(current ?? 0) + 7;
        }
        if (type == typeof(decimal))
        {
            return (decimal)(current ?? 0m) + 3.25m;
        }
        if (type == typeof(DateTime))
        {
            return ((DateTime)(current ?? new DateTime(2026, 1, 2))).AddDays(3);
        }
        if (type == typeof(byte[]))
        {
            return new byte[] { 1, 2, 3, 4 };
        }
        if (type.IsEnum)
        {
            // Added after 18.0.1, or the enum's own marker for "no value".
            object[] values = Enum.GetValues(type).Cast<object>().Where(v => !v.Equals(current) && v.ToString() is not ("Unknown" or "G26" or "M68")).ToArray();
            return values[Math.Min(1, values.Length - 1)];
        }
        throw new NotSupportedException(type.FullName);
    }
}
