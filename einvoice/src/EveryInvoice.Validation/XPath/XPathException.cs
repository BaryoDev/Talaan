namespace EveryInvoice.Validation.XPath;

/// <summary>A static or dynamic XPath error with its W3C error code, for example FORG0001.</summary>
internal sealed class XPathException : Exception
{
    public string Code { get; }

    public XPathException(string code, string message) : base(message) => Code = code;

    /// <summary>A limit of this engine was hit. No expression may hide that.</summary>
    public bool IsLimit => Code.StartsWith("EVERYINVOICE", StringComparison.Ordinal);

    public override string ToString() => Code + ": " + Message;
}
