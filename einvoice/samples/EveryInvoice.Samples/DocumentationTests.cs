using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace EveryInvoice.Samples;

/// <summary>
/// Keeps the guides honest. Every code block in them carries a comment such as
/// &lt;!-- snippet: check --&gt; and must equal the tested code of that name. To copy changed code
/// into the guides, run the tests with UPDATE_DOCS=1.
/// </summary>
[TestClass]
public class DocumentationTests
{
    public static readonly bool Update = Environment.GetEnvironmentVariable("UPDATE_DOCS") == "1";

    private static readonly string Root = Path.GetFullPath(Path.Combine(Source("."), "../.."));

    /// <summary>A file next to this one.</summary>
    public static string Source(string name, [CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, name);

    private static string Read(string path) => File.ReadAllText(path).ReplaceLineEndings("\n");

    private static string[] Guides(string language) => Directory.GetFiles(Path.Combine(Root, "docs", language), "*.md").Order(StringComparer.Ordinal).ToArray();

    private static IEnumerable<string> AllPages() =>
        Guides("en").Concat(Guides("de")).Concat(new[] { "README.md", "README.de.md", "SECURITY.md", "src/EveryInvoice/README.md" }.Select(f => Path.Combine(Root, f)));

    private static readonly Regex Block = new(@"(?:<!-- snippet: (?<name>[^ ]+) -->\n)?```(?<language>\w*)\n(?<code>.*?)\n```", RegexOptions.Singleline);

    [TestMethod]
    public void CodeInTheGuidesIsTheTestedCode()
    {
        var known = Snippets();
        var problems = new List<string>();
        foreach (var page in AllPages())
        {
            var before = Read(page);
            var after = Block.Replace(before, m =>
            {
                var name = m.Groups["name"].Value;
                if (name.Length == 0)
                {
                    if (m.Groups["language"].Value is "csharp" or "console" && !page.Contains("src")) problems.Add($"{page}: a code block without a snippet name: {m.Groups["code"].Value.Split('\n')[0]}");
                    return m.Value;
                }
                if (!known.TryGetValue(name, out var code))
                {
                    problems.Add($"{page}: there is no snippet {name}");
                    return m.Value;
                }
                return $"<!-- snippet: {name} -->\n```{m.Groups["language"].Value}\n{code}\n```";
            });
            if (before == after) continue;
            if (Update) File.WriteAllText(page, after);
            else problems.Add($"{page}: differs from the tested code. Run the tests with UPDATE_DOCS=1 to copy it.");
        }
        // The text for nuget.org carries no comments, because nuget.org would show them.
        if (!Read(Path.Combine(Root, "eng/package-readme.md")).Contains(known["check-short"])) problems.Add("eng/package-readme.md: must contain the snippet check-short.");
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    /// <summary>The German guides have the same pages, sections, tables and code as the English ones.</summary>
    [TestMethod]
    public void BothLanguagesSayTheSame()
    {
        CollectionAssert.AreEqual(Guides("en").Select(Path.GetFileName).ToArray(), Guides("de").Select(Path.GetFileName).ToArray());
        foreach (var (english, german) in Guides("en").Zip(Guides("de")).Append((Path.Combine(Root, "README.md"), Path.Combine(Root, "README.de.md"))))
            Assert.AreEqual(Outline(english), Outline(german), german);

        static string Outline(string page) => string.Join("\n", Regex.Matches(Block.Replace(Read(page), "\n$0\n"),
            "^(#+) |^<!-- snippet: (.+) -->|^```(\\w+)$|^\\|-", RegexOptions.Multiline).Select(m => m.Groups[1].Value + m.Groups[2].Value.Replace("-german", "") + m.Groups[3].Value + (m.Value == "|-" ? "table" : "")));
    }

    [TestMethod]
    public void LinksLeadSomewhere()
    {
        var problems = new List<string>();
        foreach (var page in AllPages())
            foreach (Match link in Regex.Matches(Block.Replace(Read(page), ""), @"\]\((?!https?:|mailto:)([^)#]*)(?:#([^)]*))?\)"))
            {
                var target = link.Groups[1].Length == 0 ? page : Path.Combine(Path.GetDirectoryName(page)!, link.Groups[1].Value);
                if (!Path.Exists(target)) problems.Add($"{page}: {link.Value}");
                else if (link.Groups[2].Success && !Anchors(target).Contains(link.Groups[2].Value)) problems.Add($"{page}: no such heading {link.Value}");
            }
        Assert.IsEmpty(problems, string.Join("\n", problems));

        // The way GitHub makes them: lower case, no punctuation, spaces become hyphens.
        static HashSet<string> Anchors(string page) => Regex.Matches(Read(page), "^#+ (.+)$", RegexOptions.Multiline)
            .Select(m => Regex.Replace(m.Groups[1].Value.ToLowerInvariant(), @"[^\p{L}\p{N}\- ]", "").Replace(' ', '-')).ToHashSet();
    }

    /// <summary>Package names and the version in the guides are those of the projects.</summary>
    [TestMethod]
    public void PackagesInTheGuidesExist()
    {
        var version = Regex.Match(Read(Path.Combine(Root, "Directory.Build.props")), "<Version>(.+?)</Version>").Groups[1].Value;
        var problems = new List<string>();
        foreach (var page in AllPages())
            foreach (Match m in Regex.Matches(Read(page), @"(?:PackageReference|PackageVersion) Include=""([^""]+)""(?: Version=""([^""]+)"")?|dotnet (?:add package|tool install) (?:--global )?([^\s-][^\s]*)(?: --version (\S+))?"))
            {
                var id = m.Groups[1].Value + m.Groups[3].Value;
                var used = m.Groups[2].Value + m.Groups[4].Value;
                if (id.StartsWith("ZUGFeRD", StringComparison.Ordinal)) continue;
                if (!Directory.Exists(Path.Combine(Root, "src", id))) problems.Add($"{page}: unknown package {id}");
                if (used.Length > 0 && used != version) problems.Add($"{page}: {id} {used}, but the current version is {version}");
            }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    /// <summary>Regions of the C# files by name, and the files in cli/ and the rule file by file name.</summary>
    private static Dictionary<string, string> Snippets()
    {
        var result = new Dictionary<string, string> { ["own-rule.sch"] = Read(Source("own-rule.sch")).TrimEnd() };
        foreach (var file in Directory.GetFiles(Source("cli"), "*.txt")) result.Add("cli/" + Path.GetFileNameWithoutExtension(file), Read(file).TrimEnd());
        foreach (var file in Directory.GetFiles(Source("."), "*.cs"))
        {
            string? name = null;
            var lines = new List<string>();
            foreach (var line in Read(file).Split('\n'))
            {
                if (line.Trim() is var text && text.StartsWith("#region ", StringComparison.Ordinal)) (name, lines) = (text[8..], new List<string>());
                else if (text == "#endregion")
                {
                    result.Add(name!, Tidy(lines));
                    name = null;
                }
                else if (name is not null) lines.Add(line);
            }
            Assert.IsNull(name, $"{file}: region {name} has no end.");
        }
        return result;
    }

    private static string Tidy(List<string> lines)
    {
        var indent = lines.Where(l => l.Trim().Length > 0).Min(l => l.Length - l.TrimStart().Length);
        return string.Join('\n', lines.Select(l => l.Length > indent ? l[indent..] : "")).Trim('\n');
    }
}
