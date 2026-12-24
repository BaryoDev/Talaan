using System.Text;
using System.Xml;
using System.Xml.Schema;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Validation.Tests;

/// <summary>
/// Compares <see cref="ValueCheck"/> with verdicts of Xerces, the XML parser of the official
/// checker. data/values.tsv was made with eng/oracle (generate_values.py, run-oracle.sh values).
/// Set EVERYINVOICE_VALUES to a larger file of the same form to check more.
/// </summary>
[TestClass]
public class ValueCheckTests
{
    [TestMethod]
    public void AgreesWithXerces()
    {
        var schemas = new XmlSchemaSet();
        using (var reader = XmlReader.Create(Path.Combine(AppContext.BaseDirectory, "data", "values.xsd"))) schemas.Add(null, reader);
        schemas.Compile();
        var checks = schemas.GlobalElements.Values.Cast<XmlSchemaElement>()
            .ToDictionary(e => e.Name!, e => ValueCheck.Create(e.ElementSchemaType));

        var file = Environment.GetEnvironmentVariable("EVERYINVOICE_VALUES") ?? Path.Combine(AppContext.BaseDirectory, "data", "values.tsv");
        var wrong = new List<string>();
        var count = 0;
        foreach (var line in File.ReadLines(file))
        {
            var parts = line.Split('\t');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
            var ours = checks[parts[0]]!.Check(text) is null;
            count++;
            if (ours != (parts[2] == "1")) wrong.Add($"{parts[0]} {System.Text.Json.JsonSerializer.Serialize(text)}: Xerces {parts[2]}");
        }
        Assert.IsTrue(count > 1000);
        Assert.AreEqual(0, wrong.Count, $"{wrong.Count} of {count}:\n" + string.Join("\n", wrong.OrderBy(w => w.StartsWith("anyURI")).Take(60)));
    }

    [TestMethod]
    public void ASlowPatternStillGivesTheRightAnswer()
    {
        var pattern = ValueCheck.ToRegex("(a+)+");
        Assert.IsFalse(ValueCheck.Matches(pattern, new string('a', 60) + "!"));
        Assert.IsTrue(ValueCheck.Matches(pattern, new string('a', 60)));
    }
}
