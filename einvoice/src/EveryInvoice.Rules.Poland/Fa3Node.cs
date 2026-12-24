using System.Globalization;
using System.Xml.Linq;

namespace EveryInvoice.Ksef;

/// <summary>
/// One element of an FA(3) file while it is read or written. Each method either writes the given
/// value and returns it, or reads the element and returns what it holds. That way the order and
/// the names of the elements stand in one place, <see cref="Fa3Xml"/>, for both directions.
/// </summary>
internal abstract class Fa3Node
{
    public abstract bool Reading { get; }

    public abstract string? Text(string name, string? value);

    public abstract T? Child<T>(string name, T? value, Action<Fa3Node, T> map) where T : class, new();

    public abstract void List<T>(string name, List<T> items, Action<Fa3Node, T> map) where T : class, new();

    public abstract void Texts(string name, List<string> items);

    /// <summary>A group element that is written when <paramref name="present"/> is true.</summary>
    public abstract void Group(string name, bool present, Action<Fa3Node> map);

    public abstract string? Attribute(string name, string? value);

    public abstract string? Content(string? value);

    /// <param name="name">Element name.</param>
    /// <param name="value">Value to write.</param>
    /// <param name="digits">Number of decimals the type allows.</param>
    public decimal? Number(string name, decimal? value, int digits = 2)
    {
        var text = Text(name, value is { } v ? Format(v, digits) : null);
        return !Reading ? value : text is null ? null
            : decimal.TryParse(text.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) ? d
            : throw Wrong(name, text, "a number");
    }

    public int? Whole(string name, int? value)
    {
        var text = Text(name, value?.ToString(CultureInfo.InvariantCulture));
        return !Reading ? value : text is null ? null
            : int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i) ? i
            : throw Wrong(name, text, "a whole number");
    }

    public DateTime? Date(string name, DateTime? value)
    {
        var text = Text(name, value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return !Reading ? value : text is null ? null
            : DateTime.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
            : throw Wrong(name, text, "a date");
    }

    /// <summary>TWybor1: the element is there with the value 1, or it is not there.</summary>
    public bool Mark(string name, bool value) => Text(name, value ? "1" : null) is not null;

    /// <summary>TWybor1_2: 1 for yes, 2 for no.</summary>
    public bool YesNo(string name, bool value) => Text(name, value ? "1" : "2")?.Trim() == "1";

    protected static FormatException Wrong(string name, string text, string expected) =>
        new($"Element {name} should hold {expected}, but it holds '{(text.Length > 60 ? text.Substring(0, 60) + "..." : text)}'.");

    // Zeros beyond the allowed decimals are cut. Digits that would change the value stay, so the
    // schema check reports them instead of the amount being rounded in silence.
    internal static string Format(decimal value, int digits)
    {
        var rounded = decimal.Round(value, digits);
        var text = (rounded == value ? rounded : value).ToString(CultureInfo.InvariantCulture);
        return digits > 2 && text.IndexOf('.') >= 0 ? text.TrimEnd('0').TrimEnd('.') : text;
    }
}

internal sealed class Fa3Writer : Fa3Node
{
    public Fa3Writer(XElement element) => Element = element;

    public XElement Element { get; }

    public override bool Reading => false;

    public override string? Text(string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) Element.Add(new XElement(Fa3Xml.Ns + name, value));
        return value;
    }

    public override T? Child<T>(string name, T? value, Action<Fa3Node, T> map) where T : class
    {
        if (value is not null) Group(name, true, n => map(n, value));
        return value;
    }

    public override void List<T>(string name, List<T> items, Action<Fa3Node, T> map)
    {
        foreach (var item in items) Child(name, item, map);
    }

    public override void Texts(string name, List<string> items)
    {
        foreach (var item in items) Text(name, item);
    }

    public override void Group(string name, bool present, Action<Fa3Node> map)
    {
        if (!present) return;
        var child = new Fa3Writer(new XElement(Fa3Xml.Ns + name));
        map(child);
        Element.Add(child.Element);
    }

    public override string? Attribute(string name, string? value)
    {
        Element.SetAttributeValue(name, value);
        return value;
    }

    public override string? Content(string? value)
    {
        Element.Add(new XText(value ?? ""));
        return value;
    }
}

internal sealed class Fa3Reader : Fa3Node
{
    private readonly XElement _element;
    private readonly HashSet<XElement> _seen = new();
    private readonly List<string> _notRead;

    public Fa3Reader(XElement element) : this(element, new List<string>()) { }

    private Fa3Reader(XElement element, List<string> notRead)
    {
        _element = element;
        _notRead = notRead;
    }

    public override bool Reading => true;

    public override string? Text(string name, string? value)
    {
        var child = _element.Elements(Fa3Xml.Ns + name).FirstOrDefault();
        if (child is null) return null;
        _seen.Add(child);
        return child.Value;
    }

    public override T? Child<T>(string name, T? value, Action<Fa3Node, T> map) where T : class
    {
        T? result = null;
        Group(name, false, n => map(n, result = new T()));
        return result;
    }

    public override void List<T>(string name, List<T> items, Action<Fa3Node, T> map)
    {
        foreach (var child in _element.Elements(Fa3Xml.Ns + name))
        {
            _seen.Add(child);
            var item = new T();
            var node = new Fa3Reader(child, _notRead);
            map(node, item);
            node.Finish();
            items.Add(item);
        }
    }

    public override void Texts(string name, List<string> items)
    {
        foreach (var child in _element.Elements(Fa3Xml.Ns + name))
        {
            _seen.Add(child);
            items.Add(child.Value);
        }
    }

    public override void Group(string name, bool present, Action<Fa3Node> map)
    {
        var child = _element.Elements(Fa3Xml.Ns + name).FirstOrDefault();
        if (child is null) return;
        _seen.Add(child);
        var node = new Fa3Reader(child, _notRead);
        map(node);
        node.Finish();
    }

    public override string? Attribute(string name, string? value) => (string?)_element.Attribute(name);

    public override string? Content(string? value) => _element.Value;

    /// <summary>Notes the children nobody asked for and returns all notes so far.</summary>
    public IReadOnlyList<string> Finish()
    {
        foreach (var child in _element.Elements())
        {
            if (_seen.Contains(child)) continue;
            var path = string.Join("/", child.AncestorsAndSelf().Reverse().Select(e => e.Name.LocalName));
            var index = child.ElementsBeforeSelf(child.Name).Count();
            _notRead.Add(index == 0 ? path : path + "[" + (index + 1) + "]");
        }
        return _notRead;
    }
}
