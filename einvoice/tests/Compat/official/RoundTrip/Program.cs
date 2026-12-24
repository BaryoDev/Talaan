// Loads invoice files, saves them in their own format and compares.
// dotnet run -- <folder or file>... [--out <folder for invoices that became invalid>] [--all]
// Reports files that were valid and are not any more, and every element or attribute that is missing or different.
// Without --all only files that are valid under the German rules are taken.
using System.Globalization;
using System.Xml.Linq;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;

string? outFolder = null;
bool all = false;
List<string> files = new();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--out") { outFolder = args[++i]; }
    else if (args[i] == "--all") { all = true; }
    else if (Directory.Exists(args[i])) { files.AddRange(Directory.EnumerateFiles(args[i], "*.xml", SearchOption.AllDirectories)); }
    else { files.Add(args[i]); }
}

InvoiceChecker checker = new(GermanRules.Current);
SortedDictionary<string, (int Count, string Example)> lost = new(), changed = new(), added = new();
int checkedFiles = 0, exceptions = 0, invalid = 0, problems = 0;
foreach (string file in files.OrderBy(f => f, StringComparer.Ordinal))
{
    XDocument before;
    try { before = XDocument.Load(file); } catch (System.Xml.XmlException) { continue; }
    string root = before.Root!.Name.LocalName;
    bool ubl = root is "Invoice" or "CreditNote";
    if (!ubl && root != "CrossIndustryInvoice") { continue; }
    using (FileStream stream = File.OpenRead(file))
    {
        if (!checker.Check(stream).IsValid && !all) { continue; }
    }

    checkedFiles++;
    string name = Path.GetFileName(file);
    MemoryStream saved = new();
    try
    {
        InvoiceDescriptor invoice = InvoiceDescriptor.Load(file);
        foreach (ReadProblem problem in invoice.ReadProblems)
        {
            problems++;
            Console.WriteLine($"NOT READ {name}: {problem}");
        }
        invoice.Save(saved, ZUGFeRDVersion.Version23, ubl ? Profile.XRechnung : invoice.Profile, ubl ? ZUGFeRDFormats.UBL : ZUGFeRDFormats.CII);
    }
    catch (Exception ex)
    {
        exceptions++;
        Console.WriteLine($"EXCEPTION {name}: {ex.GetType().Name} {ex.Message}");
        continue;
    }

    saved.Position = 0;
    var result = checker.Check(saved);
    if (!result.IsValid)
    {
        invalid++;
        Console.WriteLine($"INVALID {name}: {String.Join(" | ", result.Findings.Where(f => f.Severity >= Severity.Error).Take(3).Select(f => f.RuleId + " " + f.Message))}{result.Error}");
        if (outFolder != null) { File.WriteAllBytes(Path.Combine(outFolder, name), saved.ToArray()); }
    }

    saved.Position = 0;
    Dictionary<string, List<string>> a = Values(before), b = Values(XDocument.Load(saved));
    foreach (string path in a.Keys.Union(b.Keys))
    {
        List<string> missing = new(a.GetValueOrDefault(path) ?? new()), extra = new();
        foreach (string value in b.GetValueOrDefault(path) ?? new())
        {
            if (!missing.Remove(value)) { extra.Add(value); }
        }
        if (missing.Count == 0 && extra.Count == 0) { continue; }
        var kind = extra.Count == 0 ? lost : missing.Count == 0 ? added : changed;
        kind.TryGetValue(path, out var entry);
        kind[path] = (entry.Count + 1, entry.Example ?? $"{name}: {String.Join(", ", missing.Take(3))} -> {String.Join(", ", extra.Take(3))}".Replace("\n", "\\n"));
    }
}

Console.WriteLine($"{checkedFiles} files, {exceptions} exceptions, {invalid} invalid after saving, {problems} values not read");
foreach (var (title, list) in new[] { ("LOST", lost), ("CHANGED", changed), ("ADDED", added) })
{
    foreach (var (path, entry) in list.OrderByDescending(e => e.Value.Count))
    {
        Console.WriteLine($"{title} {entry.Count} {path} ({(entry.Example.Length > 240 ? entry.Example[..240] + "..." : entry.Example)})");
    }
}
return invalid + exceptions == 0 ? 0 : 1;


static Dictionary<string, List<string>> Values(XDocument document)
{
    Dictionary<string, List<string>> result = new();
    foreach (XElement element in document.Descendants())
    {
        string path = String.Join("/", element.AncestorsAndSelf().Reverse().Skip(1).Select(e => e.Name.LocalName));
        if (!element.HasElements) { Add(path, element.Value); }
        foreach (XAttribute attribute in element.Attributes().Where(x => !x.IsNamespaceDeclaration && x.Name.Namespace == XNamespace.None))
        {
            Add(path + "/@" + attribute.Name.LocalName, attribute.Value);
        }
    }
    return result;

    void Add(string path, string value)
    {
        value = String.Join("\n", value.Trim().Split('\n').Select(l => l.Trim()));
        if (value == "") { return; }
        if (Decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimal number) && !value.StartsWith("0") | value.Contains('.'))
        {
            value = number.ToString("0.############################", CultureInfo.InvariantCulture);
        }
        if (!result.TryGetValue(path, out List<string>? list)) { result[path] = list = new(); }
        list.Add(value);
    }
}
