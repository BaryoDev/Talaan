using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Validation.Schematron;
using EveryInvoice.Validation.XPath;

namespace EveryInvoice.Engine.Tests;

[TestClass]
public class SchematronTests
{
    private static SchematronSchema Schema(string content, Dictionary<string, string>? files = null, string? phase = null, string attributes = "")
    {
        var all = new Dictionary<string, string>(files ?? new Dictionary<string, string>())
        {
            ["rules/main.sch"] = "<schema xmlns='http://purl.oclc.org/dsdl/schematron' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' queryBinding='xslt2' " + attributes + ">" + content + "</schema>",
        };
        return SchematronSchema.Load("rules/main.sch", path => new MemoryStream(Encoding.UTF8.GetBytes(all[path])), phase);
    }

    private static string Run(SchematronSchema schema, string xml)
    {
        SchematronReport report = schema.Validate(ExpressionTests.Load(xml));
        return string.Join("; ", report.Findings.Select(f => f.Id + "@" + f.Location + (f.Message.Length == 0 ? "" : "=" + f.Message)).Append(report.DynamicError).Where(s => s is not null));
    }

    [TestMethod]
    public void OnlyTheFirstMatchingRuleOfAPatternFires()
    {
        SchematronSchema s = Schema("""
            <pattern>
              <rule context='a[@x]'><assert id='1' test='false()'/></rule>
              <rule context='a'><assert id='2' test='false()'/></rule>
            </pattern>
            <pattern><rule context='a'><assert id='3' test='false()'/></rule></pattern>
            """);
        Assert.AreEqual("2@/Q{}r[1]/Q{}a[1]; 1@/Q{}r[1]/Q{}a[2]; 3@/Q{}r[1]/Q{}a[1]; 3@/Q{}r[1]/Q{}a[2]", Run(s, "<r><a/><a x='1'/></r>"));
    }

    [TestMethod]
    public void LocationsNameEveryKindOfNode()
    {
        SchematronSchema s = Schema("<pattern><rule context='/ | @x | text() | comment() | n:b'><report id='1' test='true()'/></rule></pattern><ns prefix='n' uri='urn:n'/>");
        Assert.AreEqual("1@/; 1@/Q{}r[1]/@Q{}x; 1@/Q{}r[1]/text()[1]; 1@/Q{}r[1]/comment()[1]; 1@/Q{}r[1]/Q{urn:n}b[1]; 1@/Q{}r[1]/Q{urn:n}b[2]",
            Run(s, "<r x='1'>t<!--c--><b xmlns='urn:n'/><b/><b xmlns='urn:n'/></r>"));
    }

    [TestMethod]
    public void MessagesTakeValuesAndNames()
    {
        SchematronSchema s = Schema("<pattern><rule context='a'><let name='v' value='@x'/><assert id='1' test='$v = 1'>In <name/>: <value-of select='$v'/>, <emph>all</emph> <value-of select='../a/@x'/>.</assert></rule></pattern>");
        Assert.AreEqual("1@/Q{}r[1]/Q{}a[2]=In a: 2, all1 2.", Run(s, "<r><a x='1'/><a x='2'/></r>"));
    }

    [TestMethod]
    public void WhiteSpaceAloneBetweenTagsIsNotPartOfAMessage()
    {
        SchematronSchema s = Schema("<pattern><rule context='r'><assert id='1' test='false()'> A <value-of select='1'/> <value-of select='2'/><!-- c --> \n<emph>b </emph>\n</assert></rule></pattern>");
        Assert.AreEqual("1@/Q{}r[1]= A 12b ", Run(s, "<r/>"));
    }

    [TestMethod]
    public void AbstractPatternsAndRulesAreFilledIn()
    {
        SchematronSchema s = Schema("""
            <pattern abstract='true' id='model'><rule context='$item'><extends rule='common'/><assert id='1' test='$item_ok'>$item</assert></rule></pattern>
            <pattern is-a='model' id='real'><param name='item' value='a'/><param name='item_ok' value='@ok'/></pattern>
            <pattern><rule abstract='true' id='common'><assert id='2' test='@common'/></rule></pattern>
            """);
        Assert.AreEqual("2@/Q{}r[1]/Q{}a[1]; 1@/Q{}r[1]/Q{}a[1]=$item", Run(s, "<r><a/><b/></r>"));
    }

    [TestMethod]
    public void IncludesResolveAgainstTheirFile()
    {
        const string Sch = " xmlns='http://purl.oclc.org/dsdl/schematron'";
        SchematronSchema s = Schema("<include href='sub/pattern.sch'/><include href='../other/all.sch#two'/>", new Dictionary<string, string>
        {
            ["rules/sub/pattern.sch"] = "<pattern" + Sch + "><include href='rule.sch'/></pattern>",
            ["rules/sub/rule.sch"] = "<rule" + Sch + " context='r'><assert id='1' test='false()'/></rule>",
            ["other/all.sch"] = "<x" + Sch + "><pattern id='one'/><pattern id='two'><rule context='r'><assert id='2' test='false()'/></rule></pattern></x>",
        });
        Assert.AreEqual("1@/Q{}r[1]; 2@/Q{}r[1]", Run(s, "<r/>"));
    }

    [TestMethod]
    public void PhasesSelectPatterns()
    {
        const string Rules = """
            <phase id='p'><active pattern='b'/><let name='v' value='2'/></phase>
            <pattern id='a'><rule context='r'><assert id='1' test='false()'/></rule></pattern>
            <pattern id='b'><rule context='r'><assert id='2' test='false()'/></rule></pattern>
            """;
        Assert.AreEqual("1@/Q{}r[1]; 2@/Q{}r[1]", Run(Schema(Rules), "<r/>"));
        Assert.AreEqual("2@/Q{}r[1]", Run(Schema(Rules, phase: "p"), "<r/>"));
        Assert.AreEqual("2@/Q{}r[1]", Run(Schema(Rules, attributes: "defaultPhase='p'"), "<r/>"));
    }

    [TestMethod]
    public void FunctionsOfTheRuleFileWork()
    {
        SchematronSchema s = Schema("""
            <ns prefix='u' uri='urn:u'/><ns prefix='xs' uri='http://www.w3.org/2001/XMLSchema'/>
            <xsl:function name='u:fact' as='xs:integer'>
              <xsl:param name='n' as='xs:integer'/>
              <xsl:choose>
                <xsl:when test='$n le 1'><xsl:sequence select='1'/></xsl:when>
                <xsl:otherwise><xsl:variable name='rest' select='u:fact($n - 1)'/><xsl:sequence select='$n * $rest'/></xsl:otherwise>
              </xsl:choose>
            </xsl:function>
            <xsl:function name='u:sum' as='xs:decimal'>
              <xsl:param name='v'/>
              <xsl:variable name='parts' as='xs:decimal*'><xsl:for-each select='$v'><xsl:sequence select='xs:decimal(.) * position()'/></xsl:for-each></xsl:variable>
              <xsl:value-of select='sum($parts)'/>
            </xsl:function>
            <pattern><rule context='r'><report id='1' test='true()'><value-of select='u:fact(20), u:sum(a)'/></report></rule></pattern>
            """);
        Assert.AreEqual("1@/Q{}r[1]=2432902008176640000 5.5", Run(s, "<r><a>1.5</a><a>2</a></r>"));
    }

    [TestMethod]
    public void VariablesAreEvaluatedOnlyWhenRead()
    {
        SchematronSchema s = Schema("<let name='bad' value='1 idiv 0'/><pattern><rule context='a'><let name='bad2' value='xs:decimal(.)'/><assert id='1' test='true() or $bad = $bad2'/></rule></pattern><ns prefix='xs' uri='http://www.w3.org/2001/XMLSchema'/>");
        Assert.AreEqual("", Run(s, "<r><a>x</a></r>"));
    }

    [TestMethod]
    public void AVariableFirstReadInsideAnotherKeepsTheContextOfTheRule()
    {
        SchematronSchema s = Schema("""
            <pattern><rule context='tax'>
              <let name='rate' value='@rate'/>
              <let name='s' value='sum(//line[@rate = $rate]/xs:decimal(@net))'/>
              <let name='rate2' value='@rate'/>
              <let name='n' value='count(//line[@net[. &gt; 10][$rate2 = ../@rate]])'/>
              <report id='1' test='true()'><value-of select='$s'/>, <value-of select='$rate'/>, <value-of select='$n'/>, <value-of select='$rate2'/></report>
            </rule></pattern>
            <ns prefix='xs' uri='http://www.w3.org/2001/XMLSchema'/>
            """);
        Assert.AreEqual("1@/Q{}r[1]/Q{}tax[1]=35, 20, 1, 20", Run(s, "<r><line rate='20' net='30'/><line rate='7' net='11'/><line rate='20' net='5'/><tax rate='20'/></r>"));
    }

    [TestMethod]
    public void ADynamicErrorEndsTheCheckAndKeepsWhatWasFound()
    {
        SchematronSchema s = Schema("<pattern><rule context='a'><assert id='1' test=\". = 'x'\"/><assert id='2' test='. &gt; 5'/></rule></pattern><pattern><rule context='r'><assert id='3' test='false()'/></rule></pattern>");
        SchematronReport report = s.Validate(ExpressionTests.Load("<r><a>7</a><a>y</a></r>"));
        Assert.AreEqual(2, report.Findings.Count);
        StringAssert.StartsWith(report.DynamicError, "FORG0001");
    }

    [TestMethod]
    [DataRow("<pattern><rule context='r'><assert id='1' test='foo('/></rule></pattern>")]
    [DataRow("<pattern><rule context='r'><assert id='1' test='$x'/></rule></pattern>")]
    [DataRow("<pattern><rule context='r'><assert id='1' test='q:x'/></rule></pattern>")]
    [DataRow("<pattern><rule context='r'><extends rule='missing'/></rule></pattern>")]
    [DataRow("<pattern is-a='missing'/>")]
    [DataRow("<pattern documents='x'><rule context='r'/></pattern>")]
    [DataRow("<xsl:function name='u:f' xmlns:u='urn:u'><xsl:apply-templates/></xsl:function>")]
    [DataRow("<xsl:key name='k' match='a' use='b'/>")]
    public void WhatTheEngineCannotDoIsRefusedOnLoading(string rules) => Assert.ThrowsExactly<XPathException>(() => Schema(rules));

    [TestMethod]
    public void FindingsCarryTheirLine()
    {
        SchematronSchema s = Schema("<pattern><rule context='a'><assert id='1' test='false()'/></rule></pattern>");
        Assert.AreEqual(3, s.Validate(ExpressionTests.Load("<r>\n\n<a/></r>")).Findings[0].Line);
    }

    [TestMethod]
    public void WideDocumentsGiveTheSameAnswersAsNarrowOnes()
    {
        SchematronSchema s = Schema("""
            <pattern><rule context='line'>
              <assert id='1' test='xs:decimal(../period) = 7 and exists(../period) and ../line[2]/@n = 2 and count(../line) = count(//line) - 1'/>
              <assert id='2' test='@n != 99'/>
              <assert id='3' test='/r/line[@n = 100] and /r/line/@n = current()/@n and not(/r/none)'/>
              <report id='4' test='@n = 98 and (/r/line[@n = 98]/@n, /r/line[@n = current()/@n]/@n, /r/line[1]/../line[3]/@n) != 98'/>
            </rule></pattern>
            <ns prefix='xs' uri='http://www.w3.org/2001/XMLSchema'/>
            """);
        string xml = "<r><wrap><line n='0'/></wrap>" + string.Concat(Enumerable.Range(1, 100).Select(i => $"<line n='{i}'/>")) + "<period>7</period></r>";
        Assert.AreEqual("1@/Q{}r[1]/Q{}wrap[1]/Q{}line[1]; 3@/Q{}r[1]/Q{}wrap[1]/Q{}line[1]; 4@/Q{}r[1]/Q{}line[98]; 2@/Q{}r[1]/Q{}line[99]", Run(s, xml));
    }

    [TestMethod]
    public void OneSchemaServesManyThreads()
    {
        SchematronSchema s = Schema("<let name='n' value='count(//a)'/><pattern><rule context='a'><let name='p' value='count(preceding-sibling::a) + 1'/><assert id='1' test='$p != $n'><value-of select='$p'/></assert></rule></pattern>");
        Parallel.For(1, 200, i =>
        {
            string xml = "<r>" + string.Concat(Enumerable.Repeat("<a/>", i)) + "</r>";
            Assert.AreEqual($"1@/Q{{}}r[1]/Q{{}}a[{i}]={i}", Run(s, xml));
        });
    }
}
