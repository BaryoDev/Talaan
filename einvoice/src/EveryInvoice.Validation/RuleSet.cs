using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Validation;

/// <summary>
/// A published set of rules, ready to run. Get one from a rules package, for example
/// GermanRules.Current. A rule set is immutable, can be shared between threads, and loads its
/// files on first use.
/// </summary>
public sealed class RuleSet
{
    internal RuleSet(string id, RuleSetInfo info, IReadOnlyList<Scenario> scenarios)
    {
        Id = id;
        Info = info;
        Scenarios = scenarios;
    }

    /// <summary>Short id, as used by the command line option --ruleset.</summary>
    public string Id { get; }

    /// <summary>Name, version, licence and first valid day.</summary>
    public RuleSetInfo Info { get; }

    /// <summary>Names of the document kinds this rule set recognises.</summary>
    public IReadOnlyList<string> ScenarioNames => Scenarios.Select(s => s.Name).ToList();

    internal IReadOnlyList<Scenario> Scenarios { get; }

    /// <summary>
    /// Loads rule files from a folder. A folder with a KoSIT scenarios.xml is run as that file
    /// says. Any other folder must hold Schematron files (.sch): each one that fits the document
    /// is run, without a format check and without looking at the declared profile.
    /// </summary>
    public static RuleSet FromDirectory(string directory) => DirectoryRules.Load(directory);

    /// <inheritdoc/>
    public override string ToString() => Info.ToString();
}
