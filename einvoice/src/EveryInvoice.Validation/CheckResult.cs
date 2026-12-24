namespace EveryInvoice.Validation;

/// <summary>
/// What was checked and what was found. It says which rules an invoice passed or broke. It is not
/// a statement about tax or legal compliance.
/// </summary>
public sealed class CheckResult
{
    internal CheckResult() { }

    /// <summary>
    /// True when a scenario matched, the format check passed and no finding is an error.
    /// </summary>
    public bool IsValid { get; internal set; }

    /// <summary>Name of the matched scenario, for example "EN16931 XRechnung (CII)", or null.</summary>
    public string? Scenario { get; internal set; }

    /// <summary>True when the file is well-formed and passed the XML Schema.</summary>
    public bool SchemaValid { get; internal set; }

    /// <summary>All findings, in the order the official checker lists them.</summary>
    public IReadOnlyList<Finding> Findings { get; internal set; } = Array.Empty<Finding>();

    /// <summary>
    /// The rules that were really run, with their versions. When the format check fails, the
    /// business rules are not run and are not listed.
    /// </summary>
    public IReadOnlyList<RuleSetInfo> RulesChecked { get; internal set; } = Array.Empty<RuleSetInfo>();

    /// <summary>Why the check could not be completed, or null.</summary>
    public string? Error { get; internal set; }

    /// <summary>The profile id the document declares (BT-24), or null.</summary>
    public string? ProfileId { get; internal set; }

    /// <summary>Format errors only: the file does not follow the XML Schema of its format.</summary>
    public IEnumerable<Finding> FormatErrors => Findings.Where(f => f.IsFormatError);

    /// <summary>Business rule findings only.</summary>
    public IEnumerable<Finding> RuleFindings => Findings.Where(f => !f.IsFormatError);
}
