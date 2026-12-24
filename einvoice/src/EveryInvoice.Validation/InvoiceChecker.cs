using System.Text;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Validation;

/// <summary>
/// Checks invoices against one or more rule sets. Create one and keep it: loading the rules takes
/// far longer than a check. All members can be called from several threads at once.
/// <para>
/// Whatever is wrong with the content of an invoice ends up in the result, not in an exception.
/// Exceptions mean something else: a stream that cannot be read, or rule files that are missing
/// or damaged.
/// </para>
/// </summary>
public sealed class InvoiceChecker
{
    private readonly RuleSet[] _ruleSets;

    /// <summary>
    /// Creates a checker. For each document the first rule set that knows its profile decides, going
    /// through the rule sets in the given order. If two scenarios of the official German configuration
    /// match, or none only because a comment splits the profile id, there is no verdict and the rule sets
    /// after it are not asked: the official checker rejects such a document too.
    /// </summary>
    public InvoiceChecker(params RuleSet[] ruleSets)
    {
        if (ruleSets is null) throw new ArgumentNullException(nameof(ruleSets));
        if (ruleSets.Length == 0) throw new ArgumentException("At least one rule set is needed.", nameof(ruleSets));
        _ruleSets = (RuleSet[])ruleSets.Clone();
    }

    /// <summary>Checks an XML invoice. The stream is read to its end and not closed.</summary>
    public CheckResult Check(Stream xml)
    {
        if (xml is null) throw new ArgumentNullException(nameof(xml));
        return Check(() => InvoiceDocument.Read(xml));
    }

    /// <summary>Checks an XML invoice given as text. An encoding named in the XML is ignored.</summary>
    public CheckResult Check(string xml)
    {
        if (xml is null) throw new ArgumentNullException(nameof(xml));
        return Check(() => InvoiceDocument.FromText(xml));
    }

    private CheckResult Check(Func<InvoiceDocument> read)
    {
        try
        {
            return Check(read());
        }
        catch (UnreadableDocumentException e)
        {
            return new CheckResult
            {
                Error = "The file is not a readable XML document.",
                Findings = new[]
                {
                    new Finding("XML", Severity.Fatal, e.Message, null, "XML", e.Line) { IsFormatError = true },
                },
            };
        }
    }

    private CheckResult Check(InvoiceDocument document)
    {
        string? unclear = null;
        foreach (var ruleSet in _ruleSets)
        {
            if (ruleSet.Scenarios.FirstOrDefault(s => s.Matches(document)) is { } scenario)
            {
                if (scenario.MustMatchAlone && ruleSet.Scenarios.Count(s => s.Matches(document)) > 1)
                    return new CheckResult
                    {
                        Error = "The profile id matches more than one scenario, " + Unclear,
                        ProfileId = document.ProfileId,
                    };
                return ScenarioRunner.Run(scenario, document, advisory: false);
            }
            // Another rule set may compare the id as a whole and could call the document valid.
            if (ruleSet.Scenarios.Any(s => s.MatchesWholeId?.Invoke(document) == true))
            {
                unclear = "The profile id matches no scenario as it is written, " + Unclear;
                break;
            }
        }

        var name = document.ProfileId is { Length: > 0 } id ? $"profile '{Describe(id)}'" : $"root element '{document.RootName}' and no profile id";
        var error = unclear is not null ? new StringBuilder(unclear)
            : new StringBuilder("No scenario of the loaded rule sets covers a document with ").Append(name).Append('.');
        var general = _ruleSets.SelectMany(r => r.Scenarios).FirstOrDefault(s => s.IsGeneral && s.RootName == document.RootName);
        if (general is null) return new CheckResult { Error = error.ToString(), ProfileId = document.ProfileId };

        error.Append(" The findings come from the general EN 16931 rules, are for information only and are not a verdict on this profile.");
        var result = ScenarioRunner.Run(general, document, advisory: true);
        result.IsValid = false;
        result.Scenario = null;
        result.Error = result.Error is null ? error.ToString() : error.Append(' ').Append(result.Error).ToString();
        return result;
    }

    private const string Unclear = "so the official German checker cannot choose its rules and rejects the file. "
        + "The id is split: write it in one piece, without a comment or processing instruction inside it.";

    private static string Describe(string profileId)
    {
        var known = KnownProfiles.NameOf(profileId);
        var id = profileId.Length > 200 ? profileId.Substring(0, 200) + "..." : profileId;
        return known is null ? id : known + " (" + id + ")";
    }
}
