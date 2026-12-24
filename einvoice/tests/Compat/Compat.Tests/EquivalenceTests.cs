using System.Text;

namespace Compat.Tests;

using Output = KeyValuePair<string, byte[]>;

/// <summary>
/// Runs the released package and our port side by side and compares every output byte for byte.
/// Where the bytes differ, the documented differences are applied to the released document, and nothing else may be left.
/// </summary>
[TestClass]
public class EquivalenceTests
{
    private static string TestData => Path.Combine(Paths.Root, "tests", "Resibo.Tests", "testdata");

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
            .Concat(Directory.GetFiles(Path.Combine(Paths.Root, "tests", "Resibo.Pdf.Tests"), "*.pdf"))
            .OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Compare("files", Old.Runner.FromFiles(files), New.Runner.FromFiles(files), 500);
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
        List<string> both = new List<string>();
        foreach (string file in files)
        {
            string old = Load(Old.Runner.FromFiles(new[] { file })), ours = Load(New.Runner.FromFiles(new[] { file }));
            if (old == null && ours == null)
            {
                both.Add(file);
            }
            else
            {
                Console.WriteLine("not loaded: " + Path.GetFileName(file) + "\n  released: " + old + "\n  ours:     " + ours);
            }
        }
        files = both.ToArray();
        Compare("other files", Old.Runner.FromFiles(files), New.Runner.FromFiles(files), 1);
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
        string source = Path.Combine(Paths.Root, "tests", "Resibo.Pdf.Tests", "dummy.pdf");
        Compare("pdf", Old.Runner.FromPdf(source), New.Runner.FromPdf(source), 60);
    }

    private static void Compare(string name, IEnumerable<Output> before, IEnumerable<Output> after, int atLeast)
    {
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
            string first;
            if (IsDocument(oldText) && IsDocument(newText))
            {
                (string before, string after) pair = KnownDifferences.Apply(left.Key, oldText, newText);
                first = pair.before == pair.after ? null : FirstDifference(pair.before, pair.after);
                if (export)
                {
                    Export(name, total, left.Key, left.Value, ours, first == null ? KnownDifferences.RulesOfLastDocument : "unknown");
                }
            }
            else
            {
                first = KnownDifferences.FirstUnknown(oldText, newText);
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
