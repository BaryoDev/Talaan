using System.Diagnostics;
using System.Text;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Engine.Tests;

[TestClass]
public class HostileInputTests
{
    private static string Repeat(string s, int n) => new StringBuilder(s.Length * n).Insert(0, s, n).ToString();

    [TestMethod]
    public void DeepXmlIsRefused()
    {
        const int Depth = 200_000;
        Assert.ThrowsExactly<XmlException>(() => ExpressionTests.Load(Repeat("<a>", Depth) + Repeat("</a>", Depth)));
    }

    [TestMethod]
    public void DocumentTypesAreRefused()
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
        using XmlReader reader = XmlReader.Create(new StringReader("<!DOCTYPE r [<!ENTITY e 'x'>]><r>&e;</r>"), settings);
        Assert.ThrowsExactly<XmlException>(() => EveryInvoice.Validation.Xdm.XdmDocument.Load(reader));
    }

    [TestMethod]
    [DataRow("(", ")")]
    [DataRow("not(", ")")]
    [DataRow("a[", "]")]
    [DataRow("-", "")]
    [DataRow("if (1) then 1 else ", "")]
    public void DeepExpressionsDoNotOverflowTheStack(string open, string close)
    {
        string result = "";
        // A small stack, as on a web server thread.
        var thread = new Thread(() => result = ExpressionTests.Evaluate(ExpressionTests.Load("<r/>"), Repeat(open, 100_000) + "1" + Repeat(close, 100_000)), 512 * 1024);
        thread.Start();
        thread.Join();
        // Signs are read in a loop, so that expression has a value; the nested ones are refused.
        if (open == "-") Assert.AreEqual("integer:1", result);
        else StringAssert.StartsWith(result, "ERR ");
    }

    [TestMethod]
    public void HugeNumbersAreRefusedQuickly()
    {
        var watch = Stopwatch.StartNew();
        var document = ExpressionTests.Load("<r>" + new string('9', 5_000_000) + "</r>");
        StringAssert.StartsWith(ExpressionTests.Evaluate(document, "xs:decimal(/r) > 1"), "ERR EVERYINVOICE");
        Assert.AreEqual("boolean:true", ExpressionTests.Evaluate(document, "/r > 1"));
        Assert.IsTrue(watch.ElapsedMilliseconds < 60_000);
    }

    [TestMethod]
    public void EndlessWorkIsStopped()
    {
        var document = ExpressionTests.Load("<r>" + Repeat("<a/>", 5_000) + "</r>");
        StringAssert.StartsWith(ExpressionTests.Evaluate(document, "every $x in //a, $y in //a, $z in //a satisfies $x = $y and $y = $z", budget: 10_000_000), "ERR EVERYINVOICE0002");
        StringAssert.StartsWith(ExpressionTests.Evaluate(document, "count(1 to 100000000000)"), "ERR XPDY0130");
    }

    [TestMethod]
    public void SlowRegularExpressionsGetAnAnswerAnyway()
    {
        var document = ExpressionTests.Load("<r><a>" + new string('a', 60) + "!</a><a>" + new string('a', 70) + "!</a><a>" + new string('a', 50) + "</a></r>");
        Assert.AreEqual("boolean:false | boolean:false | boolean:true", ExpressionTests.Evaluate(document, "for $x in //a return matches($x, '^(a+)+$')"));
        Assert.AreEqual("string:b!", ExpressionTests.Evaluate(document, "replace('aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!', '^(a+)+!$', 'b!')"));
    }

    [TestMethod]
    public void LimitsCannotBeHiddenByOr()
    {
        var document = ExpressionTests.Load("<r>" + new string('9', 30_000) + "</r>");
        StringAssert.StartsWith(ExpressionTests.Evaluate(document, "xs:decimal(/r) = 1 or true()"), "ERR EVERYINVOICE0001");
    }
}
