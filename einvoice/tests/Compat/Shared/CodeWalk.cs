using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using s2industries.ZUGFeRD;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>What a caller sees of codes that are unknown, missing, misspelled or no member of the enum.</summary>
public static class CodeWalk
{
    private static readonly string[] Texts =
    {
        "", " ", "ZZZ", "zzz", "Unknown", "0", "1", "5", "999", "-1", "0321", "C62 ", " C62", "c62", "Kgm", "eur", "EUR", "Vat", "s", "A,B", "380", "916", "0088", "HUR,KGM"
    };

    public static readonly long[] Numbers = { -1, 199, 250, 500, 999, 1000, 2000, 9999, 99999, int.MaxValue };

    private static IEnumerable<Type> Enums => typeof(InvoiceDescriptor).Assembly.GetExportedTypes().Where(t => t.IsEnum).OrderBy(t => t.Name, StringComparer.Ordinal);

    /// <summary>The members with this number, in all enums.</summary>
    public static IEnumerable<string> NamesOf(int number)
    {
        return Enums.Select(t => Enum.GetName(t, Enum.ToObject(t, number))).Where(n => n != null);
    }

    private static string CodeOf(FieldInfo field)
    {
        CustomAttributeData attribute = field.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "EnumStringValueAttribute");
        return (string)attribute?.ConstructorArguments[0].Value;
    }

    /// <summary>Lookups that callers write themselves, because 18.0.1 has no public method for them.</summary>
    /// <param name="members">members and codes to look up, from the released package</param>
    public static IEnumerable<KeyValuePair<string, string>> Lookups(Func<string, IEnumerable<string>> members)
    {
        foreach (Type type in Enums)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Static);
            string Name(object value) => value == null ? "null" : Enum.GetName(type, value) ?? "number " + Convert.ToInt64(value);
            KeyValuePair<string, string> Entry(string what, Func<string> run)
            {
                try
                {
                    return new KeyValuePair<string, string>(type.Name + "|" + what, run());
                }
                catch (Exception ex)
                {
                    return new KeyValuePair<string, string>(type.Name + "|" + what, "EXCEPTION " + ex.GetType().Name);
                }
            }

            yield return Entry("default", () => Name(Activator.CreateInstance(type)));
            yield return Entry("members without a code", () => string.Join(",", fields.Where(f => CodeOf(f) == null).Select(f => f.Name)));
            yield return Entry("codes to a dictionary", () => fields.Where(f => CodeOf(f) != null).ToDictionary(CodeOf, StringComparer.OrdinalIgnoreCase).Count > -1 ? "works" : "");
            yield return Entry("code of every member", () => fields.Any(f => CodeOf(f) != null) ? fields.Select(f => CodeOf(f).Length).Max() > 0 ? "works" : "" : "no codes");
            yield return Entry("byte or short", () => fields.Max(f => Convert.ToInt64(f.GetRawConstantValue())) <= short.MaxValue ? "fits" : "too large");
            foreach (long number in Numbers)
            {
                yield return Entry("IsDefined " + number, () => Enum.IsDefined(type, Enum.ToObject(type, number)).ToString());
                yield return Entry("ToString " + number, () => Enum.ToObject(type, number).ToString());
            }
            foreach (string text in members(type.Name).Concat(Texts).Distinct())
            {
                yield return Entry("TryParse '" + text + "'", () => Enum.TryParse(type, text, false, out object value) ? Name(value) : "false");
                yield return Entry("TryParse ignoreCase '" + text + "'", () => Enum.TryParse(type, text, true, out object value) ? Name(value) : "false");
                yield return Entry("first member with the code '" + text + "'", () => fields.FirstOrDefault(f => string.Equals(CodeOf(f), text, StringComparison.OrdinalIgnoreCase))?.Name ?? "none");
            }
        }
    }

    /// <summary>All members and codes of an enum.</summary>
    public static IEnumerable<string> Members(string type)
    {
        return Enums.First(t => t.Name == type).GetFields(BindingFlags.Public | BindingFlags.Static).SelectMany(f => new[] { f.Name, CodeOf(f) }).Where(t => t != null);
    }

    /// <summary>Copies of a document in which one code is unknown, empty, missing, a number or written differently.</summary>
    public static IEnumerable<KeyValuePair<string, string>> Damaged(byte[] document)
    {
        string text = Encoding.UTF8.GetString(document).TrimStart('\uFEFF');
        HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
        int count = Codes(XDocument.Parse(text)).Count();
        for (int i = 0; i < count; i++)
        {
            foreach (string kind in new[] { "unknown", "empty", "blank", "position", "number", "zero", "leading zero", "lower", "padded", "missing" })
            {
                XDocument changed = XDocument.Parse(text);
                XObject code = Codes(changed).ElementAt(i);
                string value = code is XElement e ? e.Value : ((XAttribute)code).Value;
                string path = Path(code as XElement ?? code.Parent) + (code is XAttribute a ? "/@" + a.Name.LocalName : "");
                string replaced = kind switch
                {
                    "unknown" => "ZZQ", "empty" => "", "blank" => " ", "position" => "7", "number" => "99999", "zero" => "0", "leading zero" => "0321",
                    "lower" => value.ToLowerInvariant(), "padded" => "\n  " + value + "\n ", _ => null
                };
                if (replaced == value || !done.Add(path + kind))
                {
                    continue;
                }
                if (code is XAttribute attribute)
                {
                    attribute.Parent.SetAttributeValue(attribute.Name, replaced);
                }
                else if (replaced == null)
                {
                    ((XElement)code).Remove();
                }
                else
                {
                    ((XElement)code).Value = replaced;
                }
                yield return new KeyValuePair<string, string>(path + " " + kind, changed.ToString());
            }
        }
    }

    private static IEnumerable<XObject> Codes(XDocument document)
    {
        foreach (XElement element in document.Descendants().Where(e => !e.HasElements))
        {
            string name = element.Name.LocalName, parent = element.Parent?.Name.LocalName;
            if ((name.EndsWith("Code", StringComparison.Ordinal) && name != "PostcodeCode") || name == "CountryID" || name == "TypeCode"
                || (name == "ID" && parent is "TaxScheme" or "TaxCategory" or "ClassifiedTaxCategory" or "ID" or "GuidelineSpecifiedDocumentContextParameter"))
            {
                yield return element;
            }
            foreach (XAttribute attribute in element.Attributes().Where(a => a.Name.LocalName is "schemeID" or "unitCode" or "currencyID" or "listID"))
            {
                yield return attribute;
            }
        }
    }

    /// <summary>Full invoices in which one code has a value that is no code.</summary>
    public static IEnumerable<KeyValuePair<string, Func<InvoiceDescriptor>>> Undefined()
    {
        foreach ((string path, Type type) in PropertyWalk.CodePaths())
        {
            Type code = Nullable.GetUnderlyingType(type) ?? type;
            foreach (string kind in new[] { "null", "default", "-1", "250", "999", "9999", int.MaxValue.ToString(), "Unknown" })
            {
                if ((kind == "null" && code == type) || (kind == "Unknown" && (!Enum.IsDefined(code, "Unknown") || code == typeof(CurrencyCodes) || code == typeof(InvoiceType)))) // those two are only in EveryInvoice
                {
                    continue;
                }
                object value = kind switch { "null" => null, "default" => Activator.CreateInstance(code), "Unknown" => Enum.Parse(code, kind), _ => Enum.ToObject(code, int.Parse(kind)) };
                yield return new KeyValuePair<string, Func<InvoiceDescriptor>>(path + "|" + kind, () => PropertyWalk.With(Scenarios.Everything, path, value));
            }
        }
    }

    private static string Path(XElement element)
    {
        return string.Join("/", element.AncestorsAndSelf().Reverse().Skip(1).Select(e => e.Name.LocalName));
    }
}
