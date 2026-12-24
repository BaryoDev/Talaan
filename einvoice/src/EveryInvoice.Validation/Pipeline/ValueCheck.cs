using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Schema;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Checks a text against a simple type of a schema, with all its facets, the way Xerces does.
/// System.Xml differs in the size of numbers, in dates with and without a time zone, in patterns
/// before a final line feed and in what it takes for white space.
/// </summary>
internal sealed class ValueCheck
{
    private enum Space { Preserve, Replace, Collapse }

    private XmlTypeCode _code;
    private Space _space;
    private ValueCheck? _item;
    private ValueCheck[]? _members;
    private readonly List<Regex[]> _patterns = new();
    private readonly List<string[]> _enumerations = new();
    private readonly List<(XmlSchemaFacet Facet, string Value)> _limits = new();

    private ValueCheck() { }

    /// <summary>
    /// Builds the check for a simple type or a complex type with plain text content. Returns null
    /// for types that need the whole document (ID, IDREF) or that are not covered here; those
    /// stay with System.Xml.
    /// </summary>
    public static ValueCheck? Create(XmlSchemaType? type)
    {
        if (type is null) return null;
        if (type.QualifiedName.Namespace == XmlSchema.Namespace) return BuiltIn(type.TypeCode);
        switch (type)
        {
            case XmlSchemaSimpleType { Content: XmlSchemaSimpleTypeRestriction r }:
                return Create(type.BaseXmlSchemaType)?.With(r.Facets);
            case XmlSchemaSimpleType { Content: XmlSchemaSimpleTypeList list }:
                return Create(list.BaseItemType) is { } item ? new ValueCheck { _item = item, _space = Space.Collapse } : null;
            case XmlSchemaSimpleType { Content: XmlSchemaSimpleTypeUnion union }:
                var members = union.BaseMemberTypes!.Select(Create).ToArray();
                return members.Contains(null) ? null : new ValueCheck { _members = members!, _space = Space.Collapse };
            case XmlSchemaComplexType { ContentModel.Content: XmlSchemaSimpleContentExtension }:
                return Create(type.BaseXmlSchemaType);
            case XmlSchemaComplexType { ContentModel.Content: XmlSchemaSimpleContentRestriction r }:
                return Create(r.BaseType ?? type.BaseXmlSchemaType)?.With(r.Facets);
            default:
                return null;
        }
    }

    private static ValueCheck? BuiltIn(XmlTypeCode code) => code switch
    {
        XmlTypeCode.String or XmlTypeCode.AnyAtomicType or XmlTypeCode.UntypedAtomic
            => new ValueCheck { _code = XmlTypeCode.String, _space = Space.Preserve },
        XmlTypeCode.NormalizedString => new ValueCheck { _code = XmlTypeCode.String, _space = Space.Replace },
        XmlTypeCode.Token => new ValueCheck { _code = XmlTypeCode.String, _space = Space.Collapse },
        _ when XsdLexical.Handles(code) => new ValueCheck { _code = code, _space = Space.Collapse },
        _ => null,
    };

    // A copy, because the base type is shared by other types.
    private ValueCheck? With(XmlSchemaObjectCollection facets)
    {
        var result = new ValueCheck { _code = _code, _space = _space, _item = _item, _members = _members };
        result._patterns.AddRange(_patterns);
        result._enumerations.AddRange(_enumerations);
        result._limits.AddRange(_limits);

        // Patterns of one step are alternatives; every step must be met.
        var patterns = facets.OfType<XmlSchemaPatternFacet>().Select(f => ToRegex(f.Value!)).ToArray();
        if (patterns.Length > 0) result._patterns.Add(patterns);
        foreach (var facet in facets.OfType<XmlSchemaWhiteSpaceFacet>())
            result._space = facet.Value switch { "collapse" => Space.Collapse, "replace" => Space.Replace, _ => result._space };
        var values = facets.OfType<XmlSchemaEnumerationFacet>().Select(f => Normalize(f.Value!, _space)).ToArray();
        if (values.Length > 0) result._enumerations.Add(values);
        foreach (XmlSchemaFacet facet in facets)
        {
            if (facet is XmlSchemaPatternFacet or XmlSchemaEnumerationFacet or XmlSchemaWhiteSpaceFacet) continue;
            var isOrder = facet is XmlSchemaMinInclusiveFacet or XmlSchemaMaxInclusiveFacet
                or XmlSchemaMinExclusiveFacet or XmlSchemaMaxExclusiveFacet;
            if (isOrder && (_item is not null || _members is not null || !XsdLexical.HasOrder(_code))) return null;
            result._limits.Add((facet, Normalize(facet.Value!, Space.Collapse)));
        }
        return result;
    }

    /// <summary>Null when the text is valid, otherwise the code of the broken rule and a text for people.</summary>
    public (string Code, string Message)? Check(string text)
    {
        var value = Normalize(text, _space);
        foreach (var step in _patterns)
            if (!step.Any(p => Matches(p, value)))
                return ("cvc-pattern-valid", "does not have the required form");

        var length = -1;
        if (_members is not null)
        {
            if (!_members.Any(m => m.Check(text) is null))
                return ("cvc-datatype-valid.1.2.3", "is not one of the allowed kinds of value");
        }
        else if (_item is not null)
        {
            var items = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var item in items)
                if (_item.Check(item) is { } problem) return problem;
            length = items.Length;
        }
        else if (!XsdLexical.IsValid(_code, value))
        {
            return ("cvc-datatype-valid.1.2.1", "is not a valid " + TypeName(_code));
        }

        foreach (var allowed in _enumerations)
            if (!allowed.Any(v => SameValue(v, value)))
                return ("cvc-enumeration-valid", "is not one of the allowed values");

        foreach (var (facet, limit) in _limits)
        {
            switch (facet)
            {
                case XmlSchemaLengthFacet when Length() != int.Parse(limit):
                    return ("cvc-length-valid", $"must have the length {limit}");
                case XmlSchemaMinLengthFacet when Length() < int.Parse(limit):
                    return ("cvc-minLength-valid", $"is too short; the minimum is {limit}");
                case XmlSchemaMaxLengthFacet when Length() > int.Parse(limit):
                    return ("cvc-maxLength-valid", $"is too long; the maximum is {limit}");
                case XmlSchemaTotalDigitsFacet when XsdLexical.Digits(value).Total > int.Parse(limit):
                    return ("cvc-totalDigits-valid", $"has more than {limit} digits");
                case XmlSchemaFractionDigitsFacet when XsdLexical.Digits(value).Fraction > int.Parse(limit):
                    return ("cvc-fractionDigits-valid", $"has more than {limit} digits after the point");
                // A comparison without a result, such as one of a moment with a time zone and one
                // without, breaks the rule.
                case XmlSchemaMinInclusiveFacet when XsdLexical.Compare(_code, value, limit) is not (0 or 1):
                    return ("cvc-minInclusive-valid", $"must be at least {limit}");
                case XmlSchemaMaxInclusiveFacet when XsdLexical.Compare(_code, value, limit) is not (0 or -1):
                    return ("cvc-maxInclusive-valid", $"must be at most {limit}");
                case XmlSchemaMinExclusiveFacet when XsdLexical.Compare(_code, value, limit) is not 1:
                    return ("cvc-minExclusive-valid", $"must be more than {limit}");
                case XmlSchemaMaxExclusiveFacet when XsdLexical.Compare(_code, value, limit) is not -1:
                    return ("cvc-maxExclusive-valid", $"must be less than {limit}");
            }
        }
        return null;

        int Length()
        {
            if (length < 0)
                length = _code == XmlTypeCode.Base64Binary ? XsdLexical.Base64Length(value) : value.Length;
            return length;
        }
    }

    private bool SameValue(string a, string b) =>
        _item is null && _members is null && XsdLexical.HasOrder(_code)
            ? XsdLexical.Compare(_code, a, b) == 0
            : string.Equals(a, b, StringComparison.Ordinal);

    private static string TypeName(XmlTypeCode code) => code switch
    {
        XmlTypeCode.AnyUri => "URI",
        XmlTypeCode.DateTime => "date and time",
        XmlTypeCode.Base64Binary => "base64 text",
        XmlTypeCode.Decimal => "number",
        XmlTypeCode.GYear => "year",
        XmlTypeCode.Boolean or XmlTypeCode.Date or XmlTypeCode.Time or XmlTypeCode.Language => code.ToString().ToLowerInvariant(),
        _ => "whole number in the allowed range",
    };

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\r' or '\n';

    private static string Normalize(string s, Space space)
    {
        if (space == Space.Preserve) return s;
        // Most values need no change.
        var clean = true;
        for (var i = 0; i < s.Length && clean; i++)
        {
            if (!IsSpace(s[i])) continue;
            clean = s[i] == ' ' && (space == Space.Replace || (i > 0 && i < s.Length - 1 && s[i - 1] != ' '));
        }
        if (clean) return s;
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (!IsSpace(c)) sb.Append(c);
            else if (space == Space.Replace || (sb.Length > 0 && sb[sb.Length - 1] != ' ')) sb.Append(' ');
        }
        if (space == Space.Collapse && sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
        return sb.ToString();
    }

    // The characters of XML names as the content of a character class.
    private static readonly Lazy<string> NameStart = new(() => ClassOf(c => c == ':' || XmlConvert.IsStartNCNameChar(c)));
    private static readonly Lazy<string> NameChar = new(() => ClassOf(c => c == ':' || XmlConvert.IsNCNameChar(c)));

    private static string ClassOf(Func<char, bool> contains)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 0xD800; i++)
        {
            if (!contains((char)i)) continue;
            var first = i;
            while (i + 1 < 0xD800 && contains((char)(i + 1))) i++;
            sb.Append("\\u").Append(first.ToString("X4")).Append("-\\u").Append(i.ToString("X4"));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Rewrites an XML Schema pattern for .NET: it always covers the whole value, ^ and $ are
    /// ordinary characters, and the dot, \s, \w, \i and \c have fixed meanings.
    /// </summary>
    internal static Regex ToRegex(string pattern)
    {
        // .NET counts a character beyond U+FFFF as two, XML Schema as one.
        const string surrogates = "\\uD800-\\uDFFF", orPair = "|[\\uD800-\\uDBFF][\\uDC00-\\uDFFF])";
        var sb = new StringBuilder("\\A(?:");
        var depth = 0;
        var negated = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\' && i + 1 < pattern.Length)
            {
                c = pattern[++i];
                var set = c switch
                {
                    's' or 'S' => " \\t\\r\\n",
                    'i' or 'I' => NameStart.Value,
                    'c' or 'C' => NameChar.Value,
                    'w' => "\\p{L}\\p{M}\\p{N}\\p{S}",
                    'W' => "\\p{P}\\p{Z}\\p{C}",
                    _ => null,
                };
                if (set is null) sb.Append('\\').Append(c);
                else if (c is 'S' or 'I' or 'C')
                {
                    if (depth > 0) throw new NotSupportedException($"\\{c} inside a character class is not supported: {pattern}");
                    sb.Append("(?:[^").Append(set).Append(surrogates).Append(']').Append(orPair);
                }
                else if (depth > 0) sb.Append(set);
                else if (c == 'w') sb.Append("(?:[").Append(set).Append(']').Append(orPair);
                else sb.Append('[').Append(set).Append(']');
                continue;
            }
            if (c == '[')
            {
                negated = depth++ == 0 && i + 1 < pattern.Length && pattern[i + 1] == '^';
                if (negated)
                {
                    sb.Append("(?:[^").Append(surrogates);
                    i++;
                    continue;
                }
            }
            else if (c == ']' && --depth == 0 && negated)
            {
                sb.Append(']').Append(orPair);
                continue;
            }
            else if (depth == 0 && (c is '^' or '$')) sb.Append('\\');
            else if (depth == 0 && c == '.')
            {
                sb.Append("(?:[^\\n\\r\\u2028\\u2029").Append(surrogates).Append(']').Append(orPair);
                continue;
            }
            sb.Append(c);
        }
        return new Regex(sb.Append(")\\z").ToString(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
    }

    // The time limit is clock time, so a busy machine can reach it with a harmless pattern. The
    // second try decides: in linear time where .NET offers that, otherwise with far more time.
    internal static bool Matches(Regex pattern, string value)
    {
        try
        {
            return pattern.IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
        }
#if NET8_0_OR_GREATER
        return new Regex(pattern.ToString(), pattern.Options | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout).IsMatch(value);
#else
        try
        {
            return new Regex(pattern.ToString(), pattern.Options, TimeSpan.FromSeconds(60)).IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
#endif
    }
}
