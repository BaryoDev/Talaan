using EveryInvoice.Validation.Schematron;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>One Schematron file, loaded on first use and then shared by all threads.</summary>
internal sealed class SchematronStep
{
    private readonly Lazy<SchematronSchema> _schema;

    public SchematronStep(RuleFiles files, string path, RuleSetInfo info)
    {
        Info = info;
        Source = path.Substring(path.LastIndexOf('/') + 1);
        _schema = new Lazy<SchematronSchema>(() => SchematronSchema.Load(path, files.Open));
    }

    public RuleSetInfo Info { get; }

    /// <summary>File name, shown with each finding.</summary>
    public string Source { get; }

    public SchematronReport Validate(InvoiceDocument document) => _schema.Value.Validate(document.Tree);
}

/// <summary>
/// What to run for one kind of document: a match condition, an XML Schema, Schematron files in
/// order, and the severity overrides the publisher configured.
/// </summary>
internal sealed class Scenario
{
    private static readonly IReadOnlyDictionary<string, Severity> NoLevels = new Dictionary<string, Severity>();

    public Scenario(string name, Func<InvoiceDocument, bool> matches)
    {
        Name = name;
        Matches = matches;
    }

    public string Name { get; }

    public Func<InvoiceDocument, bool> Matches { get; }

    /// <summary>
    /// The KoSIT validator uses no scenario when two of its file match. That happens when a comment
    /// splits the profile id into pieces of which one is the id of another profile.
    /// </summary>
    public bool MustMatchAlone { get; init; }

    /// <summary>
    /// For scenarios of a KoSIT file: whether the document has the root element and the profile id of
    /// this scenario when the id is read as a whole, without the comments in it.
    /// </summary>
    public Func<InvoiceDocument, bool>? MatchesWholeId { get; init; }

    /// <summary>The format check, or null when the scenario has none.</summary>
    public Lazy<SchemaStep>? Schema { get; init; }

    public RuleSetInfo? SchemaInfo { get; init; }

    public IReadOnlyList<SchematronStep> Schematrons { get; init; } = Array.Empty<SchematronStep>();

    /// <summary>Rule id to severity, replacing what the rule file says.</summary>
    public IReadOnlyDictionary<string, Severity> CustomLevels { get; init; } = NoLevels;

    /// <summary>
    /// False as in the official German checker: once the format check fails, no rules are run.
    /// </summary>
    public bool SchematronAfterSchemaFailure { get; init; }

    /// <summary>Checks written in C#, run even when the format check failed.</summary>
    public Func<InvoiceDocument, IEnumerable<Finding>>? Extra { get; init; }

    public RuleSetInfo? ExtraInfo { get; init; }

    /// <summary>
    /// True for the plain EN 16931 scenarios. When no scenario matches, the one for the same
    /// root element is run for information only.
    /// </summary>
    public bool IsGeneral { get; init; }

    /// <summary>Root element name this scenario is for; only needed when IsGeneral is true.</summary>
    public string RootName { get; init; } = "";
}
