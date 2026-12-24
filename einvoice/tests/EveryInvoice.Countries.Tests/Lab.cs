using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EveryInvoice.Countries.Tests;

/// <summary>
/// Access to the test lab: rule files and sample invoices that may not be put in this repository.
/// Tests that need it are skipped when EVERYINVOICE_LAB does not point to it.
/// </summary>
internal static class Lab
{
    public static readonly string Root = Environment.GetEnvironmentVariable("EVERYINVOICE_LAB") ?? "/home/user/einvoice-lab";

    /// <summary>How many mutated files each comparison makes. Raise it for a long run.</summary>
    public static readonly int Mutations =
        int.TryParse(Environment.GetEnvironmentVariable("EVERYINVOICE_MUTATIONS"), out var n) ? n : 300;

    public static readonly int Seed =
        int.TryParse(Environment.GetEnvironmentVariable("EVERYINVOICE_SEED"), out var n) ? n : 1;

    public static string Rules => Path.Combine(Root, "rules");

    public static string Require(string relative)
    {
        var path = Path.Combine(Root, relative);
        if (!Path.Exists(path)) Assert.Inconclusive("The test lab is not here: " + path);
        return path;
    }

    public static string[] XmlFiles(string relative) =>
        Directory.GetFiles(Require(relative), "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();

    /// <summary>An empty folder for generated files.</summary>
    public static string WorkFolder(string name)
    {
        var folder = Path.Combine(Environment.GetEnvironmentVariable("EVERYINVOICE_WORK") ?? Path.GetTempPath(), "everyinvoice-countries", name);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        return folder;
    }

    public static void Java(params string[] arguments) => Run("java", new[] { "-Xmx2g", "-Xss16m" }.Concat(arguments));

    /// <summary>Runs compiled Schematron files with Saxon, see eng/oracle/run-oracle.sh.</summary>
    public static void Saxon(string xslts, string list, string output, [System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Run("bash", new[] { Path.Combine(Path.GetDirectoryName(here)!, "../../eng/oracle/run-oracle.sh"), "xslt", xslts, list, output, "2" });

    private static void Run(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true };
        start.Environment["LC_ALL"] = "C.UTF-8";
        start.Environment["EVERYINVOICE_LAB"] = Root;
        start.Environment.TryAdd("ORACLE_JAVA_OPTS", "-Xmx900m -Xss16m");
        foreach (var a in arguments) start.ArgumentList.Add(a);
        Process process;
        try { process = Process.Start(start)!; }
        catch (System.ComponentModel.Win32Exception) { Assert.Inconclusive(program + " is not installed."); throw; }
        using (process)
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromMinutes(20)))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail(program + " did not finish within 20 minutes. " + errors.Result);
            }
            Assert.AreEqual(0, process.ExitCode, output.Result + errors.Result);
        }
    }

    /// <summary>The Java programs next to these sources.</summary>
    public static string Oracle(string file, [System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "oracle", file);
}
