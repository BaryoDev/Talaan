using System.Text.Json;
using System.Xml;
using EveryInvoice.Validation.XPath;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Differential;

internal static class ExpressionComparison
{
    private static string? Prefix(string p) => p switch { "p" => "urn:p", "xs" => "http://www.w3.org/2001/XMLSchema", "" => "", _ => null };

    private static XdmDocument Load(string xml)
    {
        using XmlReader r = XmlReader.Create(new StringReader(xml));
        return XdmDocument.Load(r);
    }

    public static string Evaluate(string xml, string expression) => Evaluate(Load(xml), expression);

    /// <summary>The value in the notation SaxonOracle uses.</summary>
    public static string Evaluate(XdmDocument document, string expression)
    {
        try
        {
            var context = new StaticContext(Prefix);
            Expr e = Parser.Parse(expression, context);
            XdmValue v = e.Eval(new Context(new Env(document.Root), document.Root, new XdmValue?[context.SlotCount]));
            var parts = new List<string>();
            for (int i = 0; i < v.Count; i++)
            {
                parts.Add(v[i] switch
                {
                    XdmNode n => (n.Kind == NodeKind.ProcessingInstruction ? "PROCESSING_INSTRUCTION" : n.Kind.ToString().ToUpperInvariant()) + ":" + n.Name.Local + ":" + n.StringValue,
                    AtomicValue a => TypeName(a.Type) + ":" + a.StringValue,
                    _ => "?",
                });
            }
            return string.Join(" | ", parts);
        }
        catch (XPathException e)
        {
            return "ERR " + e.Code;
        }
    }

    private static string TypeName(AtomicType t)
    {
        while (t.Name is not ("integer" or "dayTimeDuration" or "yearMonthDuration") && t.Base is { Name: not "anyAtomicType" } b) t = b;
        return t.Name;
    }

    public static int Run(string input, string oracle, int show)
    {
        int total = 0, values = 0, onlySaxon = 0, onlyHere = 0, codes = 0, errors = 0;
        using var answers = new StreamReader(oracle);
        foreach (string line in File.ReadLines(input))
        {
            string[] q = JsonSerializer.Deserialize<string[]>(line)!;
            string[] a = JsonSerializer.Deserialize<string[]>(answers.ReadLine()!)!;
            XdmDocument document = Load(q[0]);
            for (int i = 1; i < q.Length; i++)
            {
                total++;
                string mine = Evaluate(document, q[i]), theirs = a[i - 1];
                bool theirsFails = theirs.StartsWith("ERR", StringComparison.Ordinal);
                if (theirsFails) errors++;
                if (mine == theirs) continue;
                bool mineFails = mine.StartsWith("ERR", StringComparison.Ordinal);
                if (theirsFails && mineFails) { codes++; continue; }
                // Where only one side fails, the order of evaluation or a check before evaluation usually explains it.
                int seen = theirsFails ? ++onlySaxon : mineFails ? ++onlyHere : ++values;
                if (seen <= show) Console.WriteLine($"{q[i]}\n   on    {q[0]}\n   Saxon {theirs}\n   here  {mine}");
            }
        }
        Console.WriteLine($"{total} expressions, {errors} of them errors in Saxon: {values} other value, {onlySaxon} fail only in Saxon, {onlyHere} fail only here, {codes} fail in both with another error code");
        return values == 0 ? 0 : 1;
    }
}
