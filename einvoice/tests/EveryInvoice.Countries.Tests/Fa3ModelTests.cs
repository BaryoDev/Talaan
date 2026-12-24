using System.Collections;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Ksef;
using EveryInvoice.Rules;
using EveryInvoice.Validation;

namespace EveryInvoice.Countries.Tests;

[TestClass]
public class Fa3ModelTests
{
    private static readonly InvoiceChecker Checker = new(PolishRules.Fa3);

    private static Fa3Invoice Reload(Fa3Invoice invoice) => Fa3Invoice.Load(new MemoryStream(invoice.Bytes()));

    [TestMethod]
    public void SavedFileHasNoByteOrderMark()
    {
        var bytes = Fa3Samples.Simple().Bytes();
        Assert.AreEqual((byte)'<', bytes[0]);
        StringAssert.StartsWith(Encoding.UTF8.GetString(bytes), "<?xml version=\"1.0\" encoding=\"utf-8\"?>");
    }

    /// <summary>
    /// Fills every property of the model, one at a time, and checks that saving and loading keeps
    /// it. A property that is forgotten in the mapping fails here.
    /// </summary>
    [TestMethod]
    public void EveryPropertySurvivesSavingAndLoading()
    {
        var lost = new List<string>();
        var paths = 0;
        foreach (var (path, set) in Properties(typeof(Fa3Invoice), "", root => root))
        {
            var invoice = Fa3Samples.Simple();
            // The kinds of tax number exclude each other.
            if (path.StartsWith("Buyer.") && path != "Buyer.Nip") invoice.Buyer.Nip = null;
            var before = Dump(Reload(invoice));
            set(invoice);
            var after = Dump(Reload(invoice));
            paths++;
            if (before == after) lost.Add(path);
        }
        Assert.IsGreaterThan(150, paths);
        // Fields of the shared party and line classes that the schema does not have everywhere.
        // Their comments say so.
        string[] documented =
        {
            "Seller.InternalId", "Seller.EuVatPrefix", "Seller.EuVatNumber", "Seller.OtherIdCountry", "Seller.OtherId", "Seller.CustomerNumber", "Seller.BuyerKey",
            "Buyer.VatPrefix", "Buyer.Status",
            // These need the number they belong to.
            "Buyer.EuVatPrefix", "Buyer.OtherIdCountry", "ThirdParties.VatPrefix", "ThirdParties.Status",
        };
        var unexpected = lost.Where(p => !documented.Contains(p) && !p.StartsWith("AuthorisedParty.") && !p.StartsWith("Correction.SellerBefore.")
            && !p.StartsWith("Correction.BuyersBefore.") && !p.StartsWith("Order.Lines.")).ToList();
        Assert.IsEmpty(unexpected, string.Join("\n", unexpected));
    }

    [TestMethod]
    public void WhatIsNotReadIsReported()
    {
        var xml = Fa3Samples.Simple().Text().Replace("</Faktura>",
            "<Zalacznik><BlokDanych><MetaDane><ZKlucz>a</ZKlucz><ZWartosc>b</ZWartosc></MetaDane></BlokDanych></Zalacznik></Faktura>");
        CollectionAssert.AreEqual(new[] { "Faktura/Zalacznik" }, Fa3Invoice.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml))).NotRead.ToArray());
    }

    [TestMethod]
    [DataRow("<a/>")]
    [DataRow("")]
    [DataRow("<!DOCTYPE a [<!ENTITY b 'c'>]><a>&b;</a>")]
    [DataRow("<Faktura xmlns='http://crd.gov.pl/wzor/2025/06/25/13775/'><Fa><P_1>x</P_1></Fa></Faktura>")]
    public void OtherInputThrowsAFormatException(string xml) =>
        Assert.ThrowsExactly<FormatException>(() => Fa3Invoice.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml))));

    [TestMethod]
    public void AmountsAreWrittenTheWayTheSchemaWants()
    {
        var invoice = Fa3Samples.Simple();
        invoice.Total = 1234567.5000m;
        invoice.Lines[0].NetPrice = 0.10000000m;
        invoice.Lines[0].Quantity = 1000.000m;
        var xml = invoice.Text();
        StringAssert.Contains(xml, "<P_15>1234567.50</P_15>");
        StringAssert.Contains(xml, "<P_9A>0.1</P_9A>");
        StringAssert.Contains(xml, "<P_8B>1000</P_8B>");
        Assert.IsTrue(Checker.Check(xml).IsValid);
        invoice.Total = 1.005m; // Not rounded in silence: the schema check reports it.
        Assert.IsFalse(Checker.Check(invoice.Text()).IsValid);
    }

    /// <summary>Official samples: loading and saving gives the same content.</summary>
    [TestMethod]
    [TestCategory("Lab")]
    public void OfficialSamplesSurviveSavingAndLoading()
    {
        var different = new List<string>();
        var complete = 0;
        var files = Lab.XmlFiles("open/pl/fa3");
        foreach (var file in files)
        {
            var original = File.ReadAllBytes(file);
            var invoice = Fa3Invoice.Load(new MemoryStream(original));
            if (invoice.NotRead.Count == 0) complete++;
            var before = Leaves(XDocument.Load(new MemoryStream(original)).Root!);
            var after = Leaves(XDocument.Load(new MemoryStream(invoice.Bytes())).Root!);
            foreach (var missing in before.Except(after).Where(l => !invoice.NotRead.Any(l.StartsWith)))
                different.Add(Path.GetFileName(file) + " lost " + missing);
            foreach (var added in after.Except(before).Where(l => !l.Contains("NoweSrodkiTransportu/P_22N")))
                different.Add(Path.GetFileName(file) + " added " + added);
            var result = Checker.Check(new MemoryStream(invoice.Bytes()));
            if (!result.IsValid) different.Add(Path.GetFileName(file) + " is not valid any more: " + result.Findings[0]);
        }
        Console.WriteLine($"{files.Length} files, {complete} covered completely by the model");
        Assert.IsEmpty(different, string.Join("\n", different));
    }

    private static List<string> Leaves(XElement root) => root.Descendants().Where(e => !e.HasElements)
        .Select(e => string.Join("/", e.AncestorsAndSelf().Reverse().Select(a => a.Name.LocalName)) + " = " + e.Value.Trim()).ToList();

    // All settable places of the model as a path and an action that puts a value there.
    internal static IEnumerable<(string Path, Action<Fa3Invoice> Set)> Properties(Type type, string prefix, Func<object, object> get)
    {
        foreach (var property in type.GetProperties().Where(p => p.Name != "NotRead"))
        {
            var path = prefix + property.Name;
            var kind = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (kind.IsGenericType && kind.GetGenericTypeDefinition() == typeof(List<>))
            {
                var itemType = kind.GetGenericArguments()[0];
                if (itemType == typeof(string))
                {
                    yield return (path, i => ((IList)property.GetValue(get(i))!).Add("nowy"));
                    continue;
                }
                object Item(object i)
                {
                    var list = (IList)property.GetValue(get(i))!;
                    // Each list element is one new object, found again by the inner getters.
                    if (list.Count == 0 || path is "VatTotals" or "Lines" && list.Count == 1) list.Add(New(itemType, path));
                    return list[list.Count - 1]!;
                }
                foreach (var inner in Properties(itemType, path + ".", Item)) yield return inner;
            }
            else if (kind.IsClass && kind != typeof(string))
            {
                object Child(object i)
                {
                    var owner = get(i);
                    if (property.GetValue(owner) is { } there) return there;
                    var made = New(kind, path);
                    property.SetValue(owner, made);
                    return made;
                }
                foreach (var inner in Properties(kind, path + ".", Child)) yield return inner;
            }
            else yield return (path, i => property.SetValue(get(i), Other(kind, property.Name)));
        }
    }

    // New objects get what the file needs to keep them at all.
    private static object New(Type type, string path)
    {
        var made = Activator.CreateInstance(type)!;
        if (made is Fa3Correction c) c.Invoices.Add(new Fa3CorrectedInvoice { Number = "1", IssueDate = new DateTime(2026, 1, 1) });
        if (made is Fa3Line l) l.Number = 2;
        if (made is Fa3VatTotal t) (t.Group, t.Net) = (Fa3VatGroup.Reduced, 5);
        return made;
    }

    private static object Other(Type type, string name) => type == typeof(string) ? name switch { "Currency" => "EUR", "Nip" => "9999999999", _ => "nowy " + name }
        : type == typeof(decimal) ? 7.25m
        : type == typeof(int) ? 3
        : type == typeof(bool) ? true
        : type == typeof(DateTime) ? new DateTime(2026, 2, 3)
        : type == typeof(DateTimeOffset) ? new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero)
        : type.IsEnum ? Enum.GetValues(type).GetValue(1)!
        : throw new NotSupportedException(type.Name);

    private static string Dump(object? value)
    {
        if (value is null) return "null";
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is string or decimal or DateTime or DateTimeOffset) return FormattableString.Invariant($"{value}");
        if (value is IEnumerable list) return "[" + string.Join(",", list.Cast<object>().Select(Dump)) + "]";
        return "{" + string.Join(",", type.GetProperties().Select(p => p.Name + "=" + Dump(p.GetValue(value)))) + "}";
    }
}
