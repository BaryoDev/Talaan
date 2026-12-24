using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Validation.Xdm;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Engine.Tests;

[TestClass]
public class ExpressionTests
{
    private static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", name));

    internal static XdmDocument Load(string xml)
    {
        using var reader = System.Xml.XmlReader.Create(new StringReader(xml));
        return XdmDocument.Load(reader);
    }

    internal static string Evaluate(XdmDocument document, string expression, long budget = Env.DefaultBudget)
    {
        try
        {
            var context = new StaticContext(p => p switch { "p" => "urn:p", "xs" => Namespaces.Schema, "" => "", _ => null });
            Expr e = Parser.Parse(expression, context);
            XdmValue v = e.Eval(new Context(new Env(document.Root, 0, budget), document.Root, new XdmValue?[context.SlotCount]));
            return string.Join(" | ", Enumerable.Range(0, v.Count).Select(i => Show(v[i])));
        }
        catch (XPathException e)
        {
            return "ERR " + e.Code;
        }
    }

    private static string Show(Item item)
    {
        if (item is XdmNode n)
            return (n.Kind == NodeKind.ProcessingInstruction ? "PROCESSING_INSTRUCTION" : n.Kind.ToString().ToUpperInvariant()) + ":" + n.Name.Local + ":" + n.StringValue;
        AtomicType t = ((AtomicValue)item).Type;
        while (t.Name is not ("integer" or "dayTimeDuration" or "yearMonthDuration") && t.Base is { Name: not "anyAtomicType" } b) t = b;
        return t.Name + ":" + item.StringValue;
    }

    public static IEnumerable<object[]> Expressions() =>
        from line in Data("expressions.txt").Split('\n')
        let i = line.LastIndexOf("  =>  ", StringComparison.Ordinal)
        where i > 0 && line[0] != '#'
        select new object[] { line.Substring(0, i), line.Substring(i + 6).Replace("\\n", "\n") };

    [TestMethod]
    [DynamicData(nameof(Expressions))]
    public void GivesTheValueSaxonGives(string expression, string expected)
    {
        string actual = Evaluate(Load(Data("document.xml")), expression);
        if (expected == "ERR") StringAssert.StartsWith(actual, "ERR ");
        else Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("a[")]
    [DataRow("a]")]
    [DataRow("'open")]
    [DataRow("(: open")]
    [DataRow("a//")]
    [DataRow("for $x in 1")]
    [DataRow("if (1) then 2")]
    [DataRow("a b")]
    [DataRow("@")]
    [DataRow("")]
    public void RejectsBrokenSyntax(string expression) => Assert.AreEqual("ERR XPST0003", Evaluate(Load("<r/>"), expression));

    [TestMethod]
    public void MatcherAnswersForADocument()
    {
        XPathMatcher m = XPathMatcher.Compile("/i:Invoice[starts-with(i:ID, 'A')]", new Dictionary<string, string> { ["i"] = "urn:i" });
        Assert.IsTrue(m.Matches(Load("<Invoice xmlns='urn:i'><ID>A1</ID></Invoice>")));
        Assert.IsFalse(m.Matches(Load("<Invoice xmlns='urn:i'><ID>B1</ID></Invoice>")));
        Assert.IsFalse(m.Matches(Load("<Invoice><ID>A1</ID></Invoice>")));
    }
}
