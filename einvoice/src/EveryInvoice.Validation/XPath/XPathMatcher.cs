using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>One XPath condition on a whole document, for example the match expression of a validation scenario.</summary>
internal sealed class XPathMatcher
{
    private readonly Expr _expr;
    private readonly int _slots;

    private XPathMatcher(Expr expr, int slots)
    {
        _expr = expr;
        _slots = slots;
    }

    public static XPathMatcher Compile(string xpath, IReadOnlyDictionary<string, string> namespaces)
    {
        var context = new StaticContext(p => namespaces.TryGetValue(p, out string? uri) ? uri : null);
        Expr expr = Parser.Parse(xpath, context);
        return new XPathMatcher(expr, context.SlotCount);
    }

    /// <summary>The effective boolean value with the document node as context item. Throws <see cref="XPathException"/>
    /// on a dynamic error.</summary>
    public bool Matches(XdmDocument document) =>
        _expr.Test(new Context(new Env(document.Root), document.Root, new XdmValue?[_slots]));
}
