namespace EveryInvoice.Validation;

/// <summary>One message from one rule. A rule that fires three times gives three findings.</summary>
/// <param name="RuleId">Official rule id such as BR-DE-15. Format errors use the cvc-* codes of the XML Schema standard.</param>
/// <param name="Severity">Severity after the overrides of the scenario, so this decides the verdict.</param>
/// <param name="Message">The official text of the rule, unchanged.</param>
/// <param name="Location">XPath of the place in the invoice, when known.</param>
/// <param name="Source">The rule file or schema that raised it.</param>
/// <param name="Line">Line in the XML, counted from 1, when known.</param>
public sealed record Finding(string RuleId, Severity Severity, string Message, string? Location,
                             string Source, int? Line)
{
    /// <summary>
    /// True for a format error: the file breaks the XML Schema. False for a business rule error.
    /// </summary>
    public bool IsFormatError { get; init; }

    /// <summary>
    /// True when the finding is extra help and not part of the verdict. This happens when no
    /// scenario matched the document and the general rules were run anyway.
    /// </summary>
    public bool IsAdvisory { get; init; }

    /// <summary>Our own short explanation in English, for the most common rules. Not official text.</summary>
    public string? Hint { get; init; }

    /// <summary>The same explanation in German.</summary>
    public string? HintGerman { get; init; }

    /// <summary>True when this finding alone is enough to reject the invoice.</summary>
    public bool IsBlocking => !IsAdvisory && Severity >= Severity.Error;
}
