namespace EveryInvoice.Validation;

/// <summary>How serious a finding is. <see cref="Error"/> and <see cref="Fatal"/> make an invoice fail.</summary>
public enum Severity
{
    /// <summary>For information only.</summary>
    Information,

    /// <summary>Allowed, but the rule files advise against it.</summary>
    Warning,

    /// <summary>The invoice is rejected.</summary>
    Error,

    /// <summary>The invoice is rejected; the official rule marks this as fatal.</summary>
    Fatal,
}
