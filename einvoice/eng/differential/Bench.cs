using System.Diagnostics;
using EveryInvoice.Validation.Schematron;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Differential;

internal static class Bench
{
    /// <summary>One check per rule file, for documents made to take long.</summary>
    public static void Once(string[] rules, string file)
    {
        var watch = Stopwatch.StartNew();
        XdmDocument d = SchematronComparison.LoadDocument(file);
        Console.Write($"{Path.GetFileName(file)}: load {watch.ElapsedMilliseconds} ms");
        foreach (string r in rules)
        {
            SchematronSchema schema = SchematronComparison.LoadSchema(r);
            watch.Restart();
            SchematronReport report = schema.Validate(d);
            Console.Write($"; {watch.ElapsedMilliseconds} ms, {report.Findings.Count} findings, {report.Steps / 1e6:0.0} M steps {report.DynamicError}");
        }
        Console.WriteLine();
    }

    public static void Run(string[] rules, string[] files)
    {
        var watch = Stopwatch.StartNew();
        SchematronSchema[] schemas = rules.Select(SchematronComparison.LoadSchema).ToArray();
        Console.WriteLine($"load rules, cold: {watch.Elapsed.TotalMilliseconds:0} ms");
        watch.Restart();
        foreach (string r in rules) SchematronComparison.LoadSchema(r);
        Console.WriteLine($"load rules, warm: {watch.Elapsed.TotalMilliseconds:0} ms");
        foreach (string file in files)
        {
            byte[] bytes = File.ReadAllBytes(file);
            string result = "";
            void Once()
            {
                using var reader = System.Xml.XmlReader.Create(new MemoryStream(bytes));
                XdmDocument d = XdmDocument.Load(reader);
                SchematronReport[] reports = Array.ConvertAll(schemas, s => s.Validate(d));
                result = reports.Sum(r => r.Findings.Count) + " findings " + string.Join(" ", reports.Select(r => r.DynamicError));
            }
            watch.Restart();
            Once();
            double first = watch.Elapsed.TotalMilliseconds;
            var until = Stopwatch.StartNew();
            while (until.ElapsedMilliseconds < 2000) Once();
            long before = GC.GetAllocatedBytesForCurrentThread();
            var times = new List<double>();
            // Processor time tells the cost on a busy machine as well.
            TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
            do
            {
                watch.Restart();
                Once();
                times.Add(watch.Elapsed.TotalMilliseconds);
            }
            while (times.Count < 1000 && until.ElapsedMilliseconds < 8000);
            long allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / times.Count / 1024;
            double cpuTime = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds / times.Count;
            times.Sort();
            Console.WriteLine($"{Path.GetFileName(file)} ({bytes.Length / 1024} KB): first {first:0.0} ms, median {times[times.Count / 2]:0.00} ms, 95% {times[times.Count * 95 / 100]:0.00} ms, processor {cpuTime:0.00} ms, {allocated} KB allocated, {result}");
        }
    }
}
