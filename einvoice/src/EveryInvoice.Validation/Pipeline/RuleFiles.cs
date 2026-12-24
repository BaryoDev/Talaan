using System.IO.Compression;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>Read-only access to rule files by relative path, always with forward slashes.</summary>
internal abstract class RuleFiles
{
    public abstract IEnumerable<string> Paths { get; }

    /// <summary>Opens a file, or returns null when it does not exist.</summary>
    public abstract Stream? TryOpen(string path);

    public Stream Open(string path) =>
        TryOpen(path) ?? throw new FileNotFoundException("Rule file not found: " + path);

    /// <summary>Resolves "../x/y.sch" against the folder of another rule file.</summary>
    public static string Combine(string basePath, string relative)
    {
        var parts = new List<string>(basePath.Split('/'));
        if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
        foreach (var part in relative.Replace('\\', '/').Split('/'))
        {
            if (part is "" or ".") continue;
            if (part == "..")
            {
                if (parts.Count == 0) throw new FileNotFoundException("Rule file path leaves its folder: " + relative);
                parts.RemoveAt(parts.Count - 1);
            }
            else parts.Add(part);
        }
        return string.Join("/", parts);
    }
}

/// <summary>Rule files in a zip, normally an embedded resource.</summary>
internal sealed class ZipRuleFiles : RuleFiles
{
    private readonly Func<Stream> _open;
    private readonly Lazy<Dictionary<string, ZipArchiveEntry>> _entries;
    private readonly object _gate = new();

    public ZipRuleFiles(Func<Stream> open)
    {
        _open = open;
        _entries = new Lazy<Dictionary<string, ZipArchiveEntry>>(() =>
            new ZipArchive(_open(), ZipArchiveMode.Read).Entries.ToDictionary(e => e.FullName, StringComparer.Ordinal));
    }

    public override IEnumerable<string> Paths => _entries.Value.Keys;

    public override Stream? TryOpen(string path)
    {
        if (!_entries.Value.TryGetValue(path, out var entry)) return null;
        var copy = new MemoryStream((int)entry.Length);
        lock (_gate) // ZipArchive is not thread-safe.
        {
            using var stream = entry.Open();
            stream.CopyTo(copy);
        }
        copy.Position = 0;
        return copy;
    }
}

/// <summary>Rule files in a folder on disk.</summary>
internal sealed class DirectoryRuleFiles : RuleFiles
{
    private readonly string _root;

    public DirectoryRuleFiles(string root) => _root = Path.GetFullPath(root);

    public override IEnumerable<string> Paths =>
        Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(f => f.Substring(_root.Length).TrimStart(Path.DirectorySeparatorChar, '/').Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal);

    public override Stream? TryOpen(string path)
    {
        var full = Path.Combine(_root, Combine("", path));
        return File.Exists(full) ? File.OpenRead(full) : null;
    }
}

/// <summary>Several sources behind one path scheme: the first prefix that fits decides.</summary>
internal sealed class MappedRuleFiles : RuleFiles
{
    private readonly (string Prefix, RuleFiles Files, string Target)[] _map;

    public MappedRuleFiles(params (string Prefix, RuleFiles Files, string Target)[] map) => _map = map;

    public override IEnumerable<string> Paths =>
        _map.SelectMany(m => m.Files.Paths.Where(p => p.StartsWith(m.Target, StringComparison.Ordinal))
            .Select(p => m.Prefix + p.Substring(m.Target.Length)));

    public override Stream? TryOpen(string path)
    {
        foreach (var (prefix, files, target) in _map)
            if (path.StartsWith(prefix, StringComparison.Ordinal)
                && files.TryOpen(target + path.Substring(prefix.Length)) is { } stream)
                return stream;
        return null;
    }
}
