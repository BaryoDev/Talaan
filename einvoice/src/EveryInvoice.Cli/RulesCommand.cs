using System.Security.Cryptography;
using EveryInvoice.Rules;

namespace EveryInvoice.Cli;

internal static class RulesCommand
{
    public static int Run(Arguments args)
    {
        switch (args.Next())
        {
            case "list" or null:
                List();
                return 0;
            case "fetch":
                var yes = args.Flag("--yes");
                return Fetch(args.Next() ?? throw new CommandException("Name the rule set to fetch: " + string.Join(", ", RuleCatalog.All.Select(c => c.Id))), yes);
            case var other:
                throw new CommandException($"Unknown command 'rules {other}'. Use list or fetch.");
        }
    }

    private static void List()
    {
        Console.WriteLine("by-profile (default for single files)  chosen by the profile the invoice declares:");
        foreach (var set in GermanRules.All.Concat(FacturXRules.All.Reverse()))
        {
            Console.WriteLine($"  {set.Info}, valid from {set.Info.ValidFrom:yyyy-MM-dd}, {set.Info.Licence}");
            foreach (var name in set.ScenarioNames) Console.WriteLine("    " + name);
        }
        Console.WriteLine();
        Console.WriteLine("For --ruleset:");
        Console.WriteLine("  by-profile      as above");
        Console.WriteLine("  auto            the German rules alone, as the official KoSIT checker decides (default of --batch)");
        foreach (var known in RuleSets.All)
        {
            var state = known.Bundled ? "bundled"
                : RuleCatalog.ByHand.ContainsKey(known.Id) ? Directory.Exists(Path.Combine(RuleSets.CacheFolder, RuleCatalog.FolderOf(known.Id))) ? "added by hand"
                    : $"not here, how to add it: everyinvoice rules fetch {known.Id}"
                : RuleCatalog.All.FirstOrDefault(c => c.Id == known.Id) is { } entry && entry.IsPresent(RuleSets.CacheFolder) ? "fetched"
                : $"not here yet, run: everyinvoice rules fetch {known.Id}";
            Console.WriteLine($"  {known.Id,-15} {known.Description} ({state})");
        }
        Console.WriteLine();
        Console.WriteLine("Fetched rules are kept in " + RuleSets.CacheFolder);
    }

    private static int Fetch(string id, bool yes)
    {
        if (RuleSets.All.Any(k => k.Id == id && k.Bundled))
        {
            Console.WriteLine($"{id} is part of everyinvoice, there is nothing to fetch.");
            return 0;
        }
        if (RuleCatalog.ByHand.TryGetValue(id, out var how))
        {
            Console.WriteLine($"everyinvoice cannot download {id} by itself.");
            Console.WriteLine(string.Format(how, Path.Combine(RuleSets.CacheFolder, RuleCatalog.FolderOf(id))));
            return 2;
        }
        var entry = RuleCatalog.Find(id)
            ?? throw new CommandException($"'{id}' cannot be fetched. Available: {string.Join(", ", RuleCatalog.All.Select(c => c.Id).Concat(RuleCatalog.ByHand.Keys))}.");
        id = entry.Id;
        Console.WriteLine($"{entry.Title}");
        Console.WriteLine($"Publisher: {entry.Publisher}");
        Console.WriteLine($"Terms: {entry.Terms}");
        if (!yes)
        {
            Console.Write($"Download {entry.Files.Count} files for your own use? [y/N] ");
            if (Console.ReadLine()?.Trim().ToLowerInvariant() is not ("y" or "yes" or "j" or "ja")) return 2;
        }

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2), MaxResponseContentBufferSize = 50 * 1024 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("everyinvoice");
        var downloads = new List<(string Path, byte[] Bytes)>();
        foreach (var file in entry.Files)
        {
            // Files named by path only: nothing else of the repository is downloaded.
            var bytes = client.GetByteArrayAsync(entry.BaseUrl + file.Url).GetAwaiter().GetResult();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (hash != file.Sha256)
                throw new CommandException($"{file.Url} is not the file this version of everyinvoice knows (sha256 {hash}). Nothing was saved.");
            downloads.Add((file.Path, bytes));
        }
        // Only write once everything has arrived and matches.
        foreach (var (path, bytes) in downloads)
        {
            var target = Path.Combine(RuleSets.CacheFolder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
        Console.WriteLine($"{downloads.Count} files saved below {RuleSets.CacheFolder}. Use them with --ruleset {id}.");
        return 0;
    }
}
