using System.Text;
using System.Xml.Linq;

namespace Compat.Tests;

using Output = KeyValuePair<string, byte[]>;

/// <summary>
/// Runs the released package and our port side by side and compares every output byte for byte.
/// Where the bytes differ, the documented differences are applied to the released document, and nothing else may be left.
/// </summary>
[TestClass]
public class EquivalenceTests
{
    private static string TestData => Path.Combine(Paths.Root, "tests", "EveryInvoice.Tests", "testdata");

    [ClassInitialize]
    public static void UseTheSameCodes(TestContext context)
    {
        New.RandomInvoice.Codes = Old.RandomInvoice.Codes;
    }

    [TestMethod]
    public void Scenarios()
    {
        Compare("scenarios", Old.Runner.FromScenarios(), New.Runner.FromScenarios(), 1000);
    }

    [TestMethod]
    public void Files()
    {
        string[] files = Directory.GetFiles(TestData, "*.xml", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(Paths.Root, "tests", "EveryInvoice.Pdf.Tests"), "*.pdf"))
            .OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Compare("files", Old.Runner.FromFiles(files), New.Runner.FromFiles(files), 500, files);
    }

    /// <summary>The same for all files of a folder: COMPAT_FILES=folder.</summary>
    [TestMethod]
    public void OtherFiles()
    {
        string folder = Environment.GetEnvironmentVariable("COMPAT_FILES");
        if (folder == null)
        {
            Assert.Inconclusive("COMPAT_FILES is not set.");
        }
        string[] files = Directory.GetFiles(folder, "*.xml", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        // Files that only one of the two can load
        string Load(IEnumerable<Output> outputs)
        {
            string text = Encoding.UTF8.GetString(outputs.First().Value);
            return text.StartsWith("EXCEPTION", StringComparison.Ordinal) ? text.Split('\n')[0] : null;
        }
        List<string> both = new List<string>(), unknown = new List<string>();
        foreach (string file in files)
        {
            string old = Load(Old.Runner.FromFiles(new[] { file })), ours = Load(New.Runner.FromFiles(new[] { file }));
            if (old == null && ours == null)
            {
                both.Add(file);
            }
            else
            {
                string difference = "not loaded: " + Path.GetFileName(file) + "\n  released: " + old + "\n  ours:     " + ours;
                Console.WriteLine(difference);
                if (!KnownDifferences.IsKnownLoadDifference(file, old, ours))
                {
                    unknown.Add(difference);
                }
            }
        }
        Assert.AreEqual(0, unknown.Count, string.Join("\n", unknown));
        files = both.ToArray();
        Compare("other files", Old.Runner.FromFiles(files), New.Runner.FromFiles(files), 1, files);
    }

    /// <summary>The rules must not hide mistakes: every value of our documents is changed, and every element left out, one after the other.</summary>
    [TestMethod]
    public void TheRulesSeeMistakes()
    {
        string folder = Environment.GetEnvironmentVariable("COMPAT_FILES") ?? Path.Combine(TestData, "demodata", "xRechnung");
        string[] files = Directory.GetFiles(folder, Environment.GetEnvironmentVariable("COMPAT_FILES") != null ? "*.xml" : "01.01*.xml", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        int seen = 0, total = 0;
        SortedDictionary<string, int> hidden = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string file in files)
        {
            KnownDifferences.SetSource(file);
            foreach ((Output old, Output ours) in Old.Runner.FromFiles(new[] { file }).Zip(New.Runner.FromFiles(new[] { file })).Where(p => p.First.Key.Contains("|Version") && !p.First.Key.EndsWith("|options", StringComparison.Ordinal)))
            {
                string before = Encoding.UTF8.GetString(old.Value), after = Encoding.UTF8.GetString(ours.Value);
                if (!IsDocument(before) || !IsDocument(after))
                {
                    continue;
                }
                HashSet<string> known = XDocument.Parse(before.TrimStart('\uFEFF')).Descendants().Where(e => !e.HasElements).Select(PathAndValue).ToHashSet(StringComparer.Ordinal);
                int leaves = XDocument.Parse(after.TrimStart('\uFEFF')).Descendants().Count(e => !e.HasElements);
                for (int i = 0; i < leaves * 2; i++)
                {
                    XDocument wrong = XDocument.Parse(after.TrimStart('\uFEFF'));
                    XElement leaf = wrong.Descendants().Where(e => !e.HasElements).ElementAt(i / 2);
                    if (i % 2 == 1 && !known.Contains(PathAndValue(leaf)))
                    {
                        continue; // The released package did not write it either.
                    }
                    string name = (i % 2 == 0 ? "changed " : "left out ") + leaf.Parent.Name.LocalName + "/" + leaf.Name.LocalName;
                    string leafText = leaf.Value;
                    if (i % 2 == 0)
                    {
                        leaf.Value = decimal.TryParse(leaf.Value, out decimal number) ? (number + 7).ToString(System.Globalization.CultureInfo.InvariantCulture) : "wrong" + leaf.Value;
                    }
                    else
                    {
                        leaf.Remove();
                    }
                    string left = "", right = "exception";
                    try
                    {
                        (left, right) = KnownDifferences.Apply(old.Key, before, wrong.ToString());
                    }
                    catch (Exception)
                    {
                        // The rules cannot handle this document, so the comparison fails.
                    }
                    total++;
                    if (left == right)
                    {
                        string key = string.Join("|", old.Key.Split('|').TakeLast(3)) + " " + name + " " + leafText + " " + KnownDifferences.RulesOfLastDocument + " " + Path.GetFileName(file);
                        hidden[key] = hidden.TryGetValue(key, out int count) ? count + 1 : 1;
                    }
                    else
                    {
                        seen++;
                    }
                }
            }
        }
        string result = seen + " of " + total + " mistakes seen\n" + string.Join("\n", hidden.Select(h => h.Value + "  " + h.Key));
        Console.WriteLine(result);
        Assert.IsTrue(total > 1000 && hidden.Count == 0, result);
    }

    /// <summary>Values that callers use for "unknown": null, the first member, numbers that are no member, Unknown.</summary>
    [TestMethod]
    public void UndefinedCodes()
    {
        Compare("undefined codes", Old.Runner.FromUndefinedCodes(), New.Runner.FromUndefinedCodes(), 1000);
    }

    /// <summary>Files in which one code is unknown, empty, missing, a number or written differently.</summary>
    [TestMethod]
    public void DamagedCodes()
    {
        string folder = Directory.CreateTempSubdirectory("everyinvoice-codes").FullName;
        try
        {
            List<string> files = new List<string>();
            foreach (Output document in Old.Runner.FromCodes())
            {
                foreach (KeyValuePair<string, string> damaged in Old.CodeWalk.Damaged(document.Value))
                {
                    files.Add(Path.Combine(folder, files.Count + " " + document.Key + " " + damaged.Key.Replace('/', '.') + ".xml"));
                    File.WriteAllText(files[^1], damaged.Value);
                }
            }
            Compare("damaged codes", Old.Runner.FromDamagedFiles(files), New.Runner.FromDamagedFiles(files), 1000, files.ToArray());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Lookups that callers write themselves: Enum.TryParse, Enum.IsDefined, ToString, a table of the EnumStringValue attributes.</summary>
    [TestMethod]
    public void CodeLookups()
    {
        Dictionary<string, string> ours = New.CodeWalk.Lookups(Old.CodeWalk.Members).ToDictionary(p => p.Key, p => p.Value);
        List<string> unknown = new List<string>();
        int total = 0;
        foreach ((string key, string before) in Old.CodeWalk.Lookups(Old.CodeWalk.Members))
        {
            total++;
            string after = ours[key];
            bool documented = before == after
                // R13: a text that was no code is one now. The list of members is longer.
                || (key.Contains("|TryParse", StringComparison.Ordinal) && before == "false" && New.CodeWalk.Members(key.Split('|')[0]).Contains(after))
                || (key.Contains("|first member with the code", StringComparison.Ordinal) && before == "none")
                || (key.EndsWith("|members without a code", StringComparison.Ordinal) && after.StartsWith(before + ",", StringComparison.Ordinal));
            if (!documented)
            {
                unknown.Add(key + ": " + before + " -> " + after);
            }
        }
        Assert.IsTrue(total > 5000, total + " lookups");
        Assert.AreEqual(0, unknown.Count, string.Join("\n", unknown));
    }

    private static string PathAndValue(XElement leaf)
    {
        return string.Join("/", leaf.AncestorsAndSelf().Reverse().Select(e => e.Name.LocalName)) + "=" + leaf.Value;
    }

    [TestMethod]
    public void PropertyByProperty()
    {
        Compare("properties", Old.Runner.FromPropertyWalk(), New.Runner.FromPropertyWalk(), 10000);
    }

    [TestMethod]
    public void Helpers()
    {
        Compare("helpers", Old.Runner.FromHelpers(), New.Runner.FromHelpers(), 50);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void RandomInvoices(int block)
    {
        const int perBlock = 125;
        Compare("random " + block, Old.Runner.FromRandom(block * perBlock, perBlock), New.Runner.FromRandom(block * perBlock, perBlock), 4000);
    }

    [TestMethod]
    public void InvoicesInsidePdf()
    {
        string source = Path.Combine(Paths.Root, "tests", "EveryInvoice.Pdf.Tests", "dummy.pdf");
        Compare("pdf", Old.Runner.FromPdf(source), New.Runner.FromPdf(source), 60);
    }

    private static void Compare(string name, IEnumerable<Output> before, IEnumerable<Output> after, int atLeast, string[] files = null)
    {
        int file = 0;
        KnownDifferences.SetSource(null);
        int total = 0, errors = 0, documents = 0, identical = 0, documented = 0, different = 0;
        HashSet<string> kinds = new HashSet<string>(StringComparer.Ordinal); // report each kind once
        byte[] lastDocument = null;
        StringBuilder report = new StringBuilder();
        using IEnumerator<Output> right = after.GetEnumerator();
        foreach (Output left in before)
        {
            Assert.IsTrue(right.MoveNext(), "Fewer outputs than the released package, first missing: " + left.Key);
            Assert.AreEqual(left.Key, right.Current.Key);
            total++;
            if (files != null && left.Key.EndsWith("|load", StringComparison.Ordinal))
            {
                KnownDifferences.SetSource(files[file++]);
            }
            string oldText = Encoding.UTF8.GetString(left.Value);
            errors += oldText.StartsWith("EXCEPTION", StringComparison.Ordinal) ? 1 : 0;
            documents += IsDocument(oldText) ? 1 : 0;
            byte[] ours = right.Current.Value;
            if (left.Key.EndsWith("|read", StringComparison.Ordinal))
            {
                // Both readers get the released document, so that a difference comes from the reader.
                ours = left.Value.Length == 0 ? left.Value : New.Runner.Read(lastDocument);
            }
            else
            {
                lastDocument = left.Value;
            }

            bool export = ExportFolder != null && IsDocument(oldText) && !left.Key.EndsWith("|options", StringComparison.Ordinal);
            if (left.Value.AsSpan().SequenceEqual(ours))
            {
                if (export)
                {
                    Export(name, total, left.Key, left.Value, null, "same");
                }
                identical++;
                continue;
            }
            string newText = Encoding.UTF8.GetString(ours);
            string first, leftBefore = "", leftAfter = "";
            if (IsDocument(oldText) && IsDocument(newText))
            {
                (string before, string after) pair = KnownDifferences.Apply(left.Key, oldText, newText);
                first = pair.before == pair.after ? null : FirstDifference(pair.before, pair.after);
                (leftBefore, leftAfter) = pair;
                if (export)
                {
                    Export(name, total, left.Key, left.Value, ours, first == null ? KnownDifferences.RulesOfLastDocument : "unknown");
                }
            }
            else
            {
                first = KnownDifferences.FirstUnknown(oldText, newText);
                leftBefore = ReportFolder == null ? "" : string.Concat(KnownDifferences.Unknown(oldText, newText));
            }
            if (first != null && ReportFolder != null)
            {
                Directory.CreateDirectory(ReportFolder);
                File.WriteAllText(Path.Combine(ReportFolder, total + ".before"), left.Key + "\n" + leftBefore);
                File.WriteAllText(Path.Combine(ReportFolder, total + ".after"), left.Key + "\n" + leftAfter);
            }
            if (first == null)
            {
                documented++;
            }
            else if (++different > 0 && kinds.Add(string.Join("\n", first.Split('\n').Skip(1))) && kinds.Count <= Kinds)
            {
                report.Append(left.Key).Append('\n').Append(first);
            }
        }
        Assert.IsFalse(right.MoveNext(), "More outputs than the released package.");
        Console.WriteLine(name + ": " + total + " outputs (" + documents + " documents, " + errors + " exceptions), "
            + identical + " identical, " + documented + " with documented differences, " + different + " different");
        Console.WriteLine(string.Join("\n", KnownDifferences.Used.Select(u => u.Value + "  " + u.Key)));
        Assert.AreEqual(0, different, report.ToString());
        Assert.IsTrue(total >= atLeast, "Only " + total + " outputs compared.");
        Assert.IsTrue(errors < total, "Nothing but exceptions compared.");
    }

    /// <summary>COMPAT_REPORT=folder: both sides of every unexplained difference, with the rules applied, to compare them with diff.</summary>
    private static readonly string ReportFolder = Environment.GetEnvironmentVariable("COMPAT_REPORT");

    // For valid-stays-valid.sh: every pair of documents as files, so that the official checkers can judge them.
    private static readonly string ExportFolder = Environment.GetEnvironmentVariable("COMPAT_EXPORT");

    /// <param name="after">null if both are the same</param>
    private static void Export(string set, int number, string key, byte[] before, byte[] after, string rules)
    {
        string[] parts = key.Split('|');
        int start = Array.FindIndex(parts, p => p.StartsWith("Version", StringComparison.Ordinal));
        string file = (set + number).Replace(" ", "-") + "." + string.Join(".", parts.Skip(start).Take(3)) + ".xml";
        Directory.CreateDirectory(Path.Combine(ExportFolder, "old"));
        Directory.CreateDirectory(Path.Combine(ExportFolder, "new"));
        File.WriteAllBytes(Path.Combine(ExportFolder, "old", file), before);
        if (after != null)
        {
            File.WriteAllBytes(Path.Combine(ExportFolder, "new", file), after);
        }
        lock (KnownDifferences.Used)
        {
            File.AppendAllText(Path.Combine(ExportFolder, "index.txt"), file + "\t" + rules + "\t" + key + "\n");
        }
    }

    private static readonly int Kinds = ExportFolder == null && Environment.GetEnvironmentVariable("COMPAT_FILES") != null ? 500 : 20;

    private static bool IsDocument(string text)
    {
        return text.TrimStart('\uFEFF').StartsWith("<", StringComparison.Ordinal);
    }

    private static string FirstDifference(string before, string after)
    {
        string[] left = before.Split('\n'), right = after.Split('\n');
        for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            string l = i < left.Length ? left[i] : "(end)", r = i < right.Length ? right[i] : "(end)";
            if (l != r)
            {
                return "  line " + (i + 1) + "\n  released: " + l + "\n  ours:     " + r + "\n";
            }
        }
        return "  same text, different bytes\n";
    }
}
