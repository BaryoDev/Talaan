namespace EveryInvoice.Validation.Schematron;

/// <summary>What one rule file said about one document.</summary>
internal sealed class SchematronReport
{
    public SchematronReport(IReadOnlyList<SchematronFinding> findings, string? dynamicError)
    {
        Findings = findings;
        DynamicError = dynamicError;
    }

    /// <summary>Pattern by pattern, inside a pattern in document order, as the official XSLT emits them. After a
    /// dynamic error: the findings made before it.</summary>
    public IReadOnlyList<SchematronFinding> Findings { get; }

    /// <summary>Code and text of the XPath error that ended the check; null when the check ran to its end.</summary>
    public string? DynamicError { get; }

    /// <summary>Work done, in the unit of the limit in <see cref="XPath.Env.DefaultBudget"/>.</summary>
    public long Steps { get; init; }
}

/// <summary>A failed assert or a successful report.</summary>
internal sealed record SchematronFinding(string? Id, string? Flag, string? Role, bool IsReport,
                                         string Location, string Message, string Test, int? Line = null)
{
    /// <summary>Texts of the diagnostics the rule refers to.</summary>
    public IReadOnlyList<string> Diagnostics { get; init; } = Array.Empty<string>();
}
