namespace EveryInvoice.Validation;

/// <summary>Names a set of rules so a report can say exactly what was checked.</summary>
/// <param name="Name">For example "EN 16931 rules (CII)".</param>
/// <param name="Version">Version as published, for example "1.3.16".</param>
public sealed record RuleSetInfo(string Name, string Version)
{
    /// <summary>First day the rules are meant for, when the publisher states one.</summary>
    public DateTime? ValidFrom { get; init; }

    /// <summary>SPDX name of the licence of the rule files, when known.</summary>
    public string? Licence { get; init; }

    /// <summary>Where the rule files were published.</summary>
    public string? Origin { get; init; }

    /// <inheritdoc/>
    public override string ToString() => Version.Length == 0 ? Name : Name + " " + Version;
}
