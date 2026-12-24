using System.Numerics;
using System.Text;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>Casts between atomic types. The Try form does not throw for malformed input, because rule files test
/// "castable as" on ordinary invoice data all the time.</summary>
internal static class Casting
{
    /// <summary>Why a cast failed.</summary>
    public readonly struct Failure
    {
        public readonly string Code;
        public readonly string Message;
        public Failure(string code, string message) { Code = code; Message = message; }
        public XPathException ToException() => new(Code, Message);
    }

    public static AtomicValue Cast(AtomicValue value, AtomicType target, Func<string, string?>? namespaces = null) =>
        TryCast(value, target, out Failure failure, namespaces) ?? throw failure.ToException();

    public static AtomicValue? TryCast(AtomicValue value, AtomicType target, out Failure failure, Func<string, string?>? namespaces = null)
    {
        failure = default;
        if (ReferenceEquals(value.Type, target)) return value;
        if (value.Primitive is Primitive.String or Primitive.Untyped) return FromString(value.StringValue, target, out failure, namespaces);
        if (value.Type.IsSubtypeOf(target)) return target.Primitive == value.Primitive ? value.WithType(target) : ToPrimitive(value, target, out failure);
        AtomicValue? result = ToPrimitive(value, target, out failure);
        return result is null ? null : Restrict(result, target, out failure);
    }

    private static AtomicValue? Fail(string code, string message, out Failure failure)
    {
        failure = new Failure(code, message);
        return null;
    }

    private static AtomicValue? NotAllowed(AtomicValue value, AtomicType target, out Failure failure) =>
        Fail("XPTY0004", "Casting from " + value.Type + " to " + target + " is not permitted.", out failure);

    private static AtomicValue? Malformed(string s, AtomicType target, out Failure failure, string code = "FORG0001") =>
        Fail(code, "Cannot convert the string \"" + Shorten(s) + "\" to " + target + ".", out failure);

    public static string Shorten(string s) => s.Length <= 60 ? s : s.Substring(0, 57) + "...";

    // Converts to the primitive type behind the target; derived types are checked afterwards.
    private static AtomicValue? ToPrimitive(AtomicValue value, AtomicType target, out Failure failure)
    {
        failure = default;
        Primitive from = value.Primitive;
        switch (target.Primitive)
        {
            case Primitive.String:
                return new StringItem(value.StringValue);
            case Primitive.Untyped:
                return StringItem.Untyped(value.StringValue);
            case Primitive.AnyUri:
                return from == Primitive.AnyUri ? value : NotAllowed(value, target, out failure);
            case Primitive.Boolean:
                if (value is BooleanItem) return value;
                return value is NumericItem n ? BooleanItem.Of(n.EffectiveBoolean) : NotAllowed(value, target, out failure);
            case Primitive.Double:
                if (value is BooleanItem b1) return new DoubleItem(b1.Value ? 1 : 0);
                return value is NumericItem n1 ? new DoubleItem(n1.ToDouble()) : NotAllowed(value, target, out failure);
            case Primitive.Float:
                if (value is BooleanItem b2) return new FloatItem(b2.Value ? 1 : 0);
                return value is NumericItem n2 ? new FloatItem((float)n2.ToDouble()) : NotAllowed(value, target, out failure);
            case Primitive.Decimal:
                if (value is BooleanItem b3) return new DecimalItem(b3.Value ? BigDecimal.One : BigDecimal.Zero);
                if (value is not NumericItem n3) return NotAllowed(value, target, out failure);
                return NotFinite(n3) ? Fail("FOCA0002", "Cannot convert " + n3.StringValue + " to xs:decimal.", out failure) : new DecimalItem(n3.ToBigDecimal());
            case Primitive.Integer:
                if (value is BooleanItem b4) return IntegerItem.Of(b4.Value ? 1 : 0);
                if (value is not NumericItem n4) return NotAllowed(value, target, out failure);
                return NotFinite(n4) ? Fail("FOCA0002", "Cannot convert " + n4.StringValue + " to xs:integer.", out failure) : IntegerItem.Of(n4 is DoubleItem or FloatItem ? BigDecimal.IntegerFromDouble(n4.ToDouble()) : n4.ToBigDecimal().Truncate());
            case Primitive.HexBinary:
                return value is BinaryItem h ? new BinaryItem(h.Value, AtomicType.HexBinary) : NotAllowed(value, target, out failure);
            case Primitive.Base64Binary:
                return value is BinaryItem b ? new BinaryItem(b.Value, AtomicType.Base64Binary) : NotAllowed(value, target, out failure);
            case Primitive.Duration:
            case Primitive.DayTimeDuration:
            case Primitive.YearMonthDuration:
                if (value is not DurationItem d) return NotAllowed(value, target, out failure);
                return new DurationItem(target,
                    target.Primitive == Primitive.DayTimeDuration ? 0 : d.Months,
                    target.Primitive == Primitive.YearMonthDuration ? BigDecimal.Zero : d.Seconds);
            case Primitive.Date:
            case Primitive.DateTime:
            case Primitive.Time:
            case Primitive.GYear:
            case Primitive.GYearMonth:
            case Primitive.GMonth:
            case Primitive.GMonthDay:
            case Primitive.GDay:
                return value is DateTimeItem t ? CastDateTime(t, target, out failure) : NotAllowed(value, target, out failure);
            case Primitive.QName:
                return value is QNameItem ? value : NotAllowed(value, target, out failure);
            default:
                return NotAllowed(value, target, out failure);
        }
    }

    private static bool NotFinite(NumericItem n) => n is DoubleItem or FloatItem && (double.IsNaN(n.ToDouble()) || double.IsInfinity(n.ToDouble()));

    private static AtomicValue? CastDateTime(DateTimeItem t, AtomicType target, out Failure failure)
    {
        failure = default;
        Primitive from = t.Primitive, to = target.Primitive;
        if (from == to) return t.WithType(target);
        if (from == Primitive.DateTime)
        {
            if (to == Primitive.Time) return new DateTimeItem(target, 1972, 12, 31, t.Hour, t.Minute, t.Second, t.Nanosecond, t.Offset);
        }
        else if (from != Primitive.Date || to == Primitive.Time)
        {
            return NotAllowed(t, target, out failure);
        }
        return to switch
        {
            Primitive.DateTime => new DateTimeItem(target, t.Year, t.Month, t.Day, 0, 0, 0, 0, t.Offset),
            Primitive.Date => new DateTimeItem(target, t.Year, t.Month, t.Day, 0, 0, 0, 0, t.Offset),
            Primitive.GYear => new DateTimeItem(target, t.Year, 1, 1, 0, 0, 0, 0, t.Offset),
            Primitive.GYearMonth => new DateTimeItem(target, t.Year, t.Month, 1, 0, 0, 0, 0, t.Offset),
            Primitive.GMonth => new DateTimeItem(target, 1972, t.Month, 1, 0, 0, 0, 0, t.Offset),
            Primitive.GMonthDay => new DateTimeItem(target, 1972, t.Month, t.Day, 0, 0, 0, 0, t.Offset),
            _ => new DateTimeItem(target, 1972, 12, t.Day, 0, 0, 0, 0, t.Offset),
        };
    }

    private static AtomicValue? FromString(string s, AtomicType target, out Failure failure, Func<string, string?>? namespaces)
    {
        failure = default;
        switch (target.Primitive)
        {
            case Primitive.String:
                if (ReferenceEquals(target, AtomicType.String)) return new StringItem(s);
                s = ReferenceEquals(target, AtomicType.NormalizedString) ? ReplaceWhitespace(s) : NormalizeSpace(s);
                return IsValidString(s, target) ? new StringItem(s, target) : Malformed(s, target, out failure);
            case Primitive.Untyped:
                return StringItem.Untyped(s);
            case Primitive.AnyUri:
                return new StringItem(NormalizeSpace(s), AtomicType.AnyUri);
        }
        s = Trim(s);
        switch (target.Primitive)
        {
            case Primitive.Boolean:
                return s switch
                {
                    "true" or "1" => BooleanItem.True,
                    "false" or "0" => BooleanItem.False,
                    _ => Malformed(s, target, out failure),
                };
            case Primitive.Double:
                return NumberFormat.TryParseXPathDouble(s, out double d) ? new DoubleItem(d) : Malformed(s, target, out failure);
            case Primitive.Float:
                return NumberFormat.TryParseXPathDouble(s, out double f) ? new FloatItem(ParseFloat(s, f)) : Malformed(s, target, out failure);
            case Primitive.Decimal:
                return BigDecimal.TryParse(s, out BigDecimal dec) ? new DecimalItem(dec) : Malformed(s, target, out failure);
            case Primitive.Integer:
                if (s.IndexOf('.') >= 0 || !BigDecimal.TryParse(s, out BigDecimal i)) return Malformed(s, target, out failure);
                return Restrict(IntegerItem.Of(i.Unscaled), target, out failure);
            case Primitive.Date:
            case Primitive.DateTime:
            case Primitive.Time:
            case Primitive.GYear:
            case Primitive.GYearMonth:
            case Primitive.GMonth:
            case Primitive.GMonthDay:
            case Primitive.GDay:
                return DateTimeItem.Parse(s, target, out string code) ?? Malformed(s, target, out failure, code);
            case Primitive.Duration:
            case Primitive.DayTimeDuration:
            case Primitive.YearMonthDuration:
                return DurationItem.Parse(s, target) ?? Malformed(s, target, out failure);
            case Primitive.HexBinary:
                return ParseHex(s) is { } hex ? new BinaryItem(hex, target) : Malformed(s, target, out failure);
            case Primitive.Base64Binary:
                return ParseBase64(s) is { } b64 ? new BinaryItem(b64, target) : Malformed(s, target, out failure);
            case Primitive.QName:
            {
                int colon = s.IndexOf(':');
                string prefix = colon < 0 ? "" : s.Substring(0, colon);
                string local = s.Substring(colon + 1);
                if (!XmlNames.IsNCName(local) || (colon >= 0 && !XmlNames.IsNCName(prefix))) return Malformed(s, target, out failure);
                string? ns = colon < 0 ? namespaces?.Invoke("") ?? "" : namespaces?.Invoke(prefix);
                if (ns is null) return Fail("FONS0004", "The prefix " + prefix + " is not declared.", out failure);
                return new QNameItem(new XName(ns, local), prefix);
            }
            default:
                return Fail("XPST0080", "Cannot cast to " + target + ".", out failure);
        }
    }

    private static float ParseFloat(string s, double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d)) return (float)d;
        try
        {
            return float.Parse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (OverflowException)
        {
            return d < 0 ? float.NegativeInfinity : float.PositiveInfinity;
        }
    }

    private static readonly BigInteger s_ulongMax = ulong.MaxValue;

    // Checks the value space of a type derived from xs:integer or xs:string.
    private static AtomicValue? Restrict(AtomicValue value, AtomicType target, out Failure failure)
    {
        failure = default;
        if (ReferenceEquals(value.Type, target)) return value;
        if (value is IntegerItem i)
        {
            BigInteger v = i.Value;
            bool ok = target.Name switch
            {
                "integer" => true,
                "nonNegativeInteger" => v.Sign >= 0,
                "positiveInteger" => v.Sign > 0,
                "nonPositiveInteger" => v.Sign <= 0,
                "negativeInteger" => v.Sign < 0,
                "long" => v >= long.MinValue && v <= long.MaxValue,
                "int" => v >= int.MinValue && v <= int.MaxValue,
                "short" => v >= short.MinValue && v <= short.MaxValue,
                "byte" => v >= sbyte.MinValue && v <= sbyte.MaxValue,
                "unsignedLong" => v.Sign >= 0 && v <= s_ulongMax,
                "unsignedInt" => v.Sign >= 0 && v <= uint.MaxValue,
                "unsignedShort" => v.Sign >= 0 && v <= ushort.MaxValue,
                "unsignedByte" => v.Sign >= 0 && v <= byte.MaxValue,
                _ => false,
            };
            return ok ? i.WithType(target) : Fail("FORG0001", "The value " + Shorten(i.StringValue) + " is out of range for " + target + ".", out failure);
        }
        if (value.Primitive == Primitive.String) return FromString(value.StringValue, target, out failure, null);
        if (ReferenceEquals(target, AtomicType.DateTimeStamp))
            return value is DateTimeItem { Offset: not null } ? value.WithType(target) : Malformed(value.StringValue, target, out failure);
        return value;
    }

    private static bool IsValidString(string s, AtomicType target)
    {
        switch (target.Name)
        {
            case "normalizedString":
            case "token":
                return true;
            case "language":
            {
                string[] parts = s.Split('-');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length is < 1 or > 8) return false;
                    foreach (char c in parts[i])
                        if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' || (i > 0 && NumberFormat.IsDigit(c)))) return false;
                }
                return true;
            }
            case "NMTOKEN": return XmlNames.IsNmToken(s);
            case "Name": return XmlNames.IsName(s);
            default: return XmlNames.IsNCName(s);
        }
    }

    public static bool IsXmlSpace(char c) => c is ' ' or '\t' or '\n' or '\r';

    public static string Trim(string s)
    {
        int start = 0, end = s.Length;
        while (start < end && IsXmlSpace(s[start])) start++;
        while (end > start && IsXmlSpace(s[end - 1])) end--;
        return start == 0 && end == s.Length ? s : s.Substring(start, end - start);
    }

    private static string ReplaceWhitespace(string s) => s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    /// <summary>fn:normalize-space; returns the same string when there is nothing to do.</summary>
    public static string NormalizeSpace(string s)
    {
        bool clean = true;
        bool space = true;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c > ' ') { space = false; continue; }
            if (!IsXmlSpace(c)) { space = false; continue; }
            if (space || c != ' ') { clean = false; break; }
            space = true;
        }
        if (clean && (!space || s.Length == 0)) return s;
        var sb = new StringBuilder(s.Length);
        bool pending = false;
        foreach (char c in s)
        {
            if (IsXmlSpace(c)) { pending = sb.Length != 0; continue; }
            if (pending) { sb.Append(' '); pending = false; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static byte[]? ParseHex(string s)
    {
        if (s.Length % 2 != 0) return null;
        var bytes = new byte[s.Length / 2];
        for (int i = 0; i < s.Length; i++)
        {
            int v = s[i] switch
            {
                >= '0' and <= '9' => s[i] - '0',
                >= 'a' and <= 'f' => s[i] - 'a' + 10,
                >= 'A' and <= 'F' => s[i] - 'A' + 10,
                _ => -1,
            };
            if (v < 0) return null;
            bytes[i / 2] = (byte)(bytes[i / 2] << 4 | v);
        }
        return bytes;
    }

    private static byte[]? ParseBase64(string s)
    {
        try
        {
            return Convert.FromBase64String(s);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
