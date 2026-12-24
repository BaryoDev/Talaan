using System.Xml.Schema;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Value checks for the XML Schema types where System.Xml and Xerces (the parser behind the
/// official KoSIT validator) disagree. These follow Xerces:
/// <list type="bullet">
/// <item>decimal and integer have no size limit; System.Xml fails beyond the range of System.Decimal.</item>
/// <item>a moment with a time zone and one without have no order when less than 14 hours apart.</item>
/// <item>date, time and dateTime allow years outside 1 to 9999, except year 0.</item>
/// <item>base64Binary must have whole groups of four and clean padding bits.</item>
/// <item>anyURI is checked with the rules of RFC 2396 after escaping, not with System.Uri.</item>
/// </list>
/// </summary>
internal static class XsdLexical
{
    public static bool Handles(XmlTypeCode code) => code is XmlTypeCode.Decimal or XmlTypeCode.Date
        or XmlTypeCode.Time or XmlTypeCode.DateTime or XmlTypeCode.Base64Binary or XmlTypeCode.AnyUri
        or XmlTypeCode.Boolean or XmlTypeCode.GYear or XmlTypeCode.Language || IsInteger(code);

    /// <summary>Whether <see cref="Compare"/> knows the type.</summary>
    public static bool HasOrder(XmlTypeCode code) => code is XmlTypeCode.Decimal or XmlTypeCode.Date
        or XmlTypeCode.DateTime or XmlTypeCode.Time or XmlTypeCode.GYear || IsInteger(code);

    /// <summary>The white space facet must have been applied to the text already.</summary>
    public static bool IsValid(XmlTypeCode code, string value) => code switch
    {
        XmlTypeCode.Decimal => IsDecimal(value),
        XmlTypeCode.Date => ReadMoment(value, true, false, out _),
        XmlTypeCode.Time => ReadMoment(value, false, true, out _),
        XmlTypeCode.DateTime => ReadMoment(value, true, true, out _),
        XmlTypeCode.GYear => ReadMoment(value, true, false, out _, yearOnly: true),
        XmlTypeCode.Boolean => value is "true" or "false" or "1" or "0",
        XmlTypeCode.AnyUri => XercesUri.IsValid(value),
        XmlTypeCode.Base64Binary => IsBase64(value),
        XmlTypeCode.Language => IsLanguage(value),
        _ when IsInteger(code) => IsDecimal(value) && value.IndexOf('.') < 0 && InRange(code, value),
        _ => true,
    };

    private static bool IsInteger(XmlTypeCode code) => code is XmlTypeCode.Integer or XmlTypeCode.NonNegativeInteger
        or XmlTypeCode.PositiveInteger or XmlTypeCode.NonPositiveInteger or XmlTypeCode.NegativeInteger
        or XmlTypeCode.Long or XmlTypeCode.Int or XmlTypeCode.Short or XmlTypeCode.Byte
        or XmlTypeCode.UnsignedLong or XmlTypeCode.UnsignedInt or XmlTypeCode.UnsignedShort or XmlTypeCode.UnsignedByte;

    private static bool InRange(XmlTypeCode code, string value)
    {
        (string? min, string? max) = code switch
        {
            XmlTypeCode.NonNegativeInteger => ("0", null),
            XmlTypeCode.PositiveInteger => ("1", null),
            XmlTypeCode.NonPositiveInteger => (null, "0"),
            XmlTypeCode.NegativeInteger => (null, "-1"),
            XmlTypeCode.Long => ("-9223372036854775808", "9223372036854775807"),
            XmlTypeCode.Int => ("-2147483648", "2147483647"),
            XmlTypeCode.Short => ("-32768", "32767"),
            XmlTypeCode.Byte => ("-128", "127"),
            XmlTypeCode.UnsignedLong => ("0", "18446744073709551615"),
            XmlTypeCode.UnsignedInt => ("0", "4294967295"),
            XmlTypeCode.UnsignedShort => ("0", "65535"),
            XmlTypeCode.UnsignedByte => ("0", "255"),
            _ => ((string?)null, (string?)null),
        };
        return (min is null || CompareDecimals(value, min) >= 0) && (max is null || CompareDecimals(value, max) <= 0);
    }

    /// <summary>
    /// -1, 0 or 1; null when the two have no order, which happens for moments less than 14 hours
    /// apart of which only one has a time zone. Both texts must be valid.
    /// </summary>
    public static int? Compare(XmlTypeCode code, string a, string b)
    {
        if (code == XmlTypeCode.Decimal || IsInteger(code)) return CompareDecimals(a, b);
        var date = code != XmlTypeCode.Time;
        var time = code is XmlTypeCode.Time or XmlTypeCode.DateTime;
        ReadMoment(a, date, time, out var x, code == XmlTypeCode.GYear);
        ReadMoment(b, date, time, out var y, code == XmlTypeCode.GYear);
        if (x.HasZone == y.HasZone) return x.CompareTo(y, 0);
        const int widest = 14 * 3600;
        // Read as +14:00 a moment is earliest, read as -14:00 it is latest.
        if (x.HasZone)
            return x.CompareTo(y, -widest) < 0 ? -1 : x.CompareTo(y, widest) > 0 ? 1 : null;
        return -Compare(code, b, a);
    }

    /// <summary>Number of digits that count, without leading zeros and zeros at the end of the fraction.</summary>
    public static (int Total, int Fraction) Digits(string value)
    {
        var (_, whole, fraction) = Split(value);
        return (whole.Length + fraction.Length, fraction.Length);
    }

    private static (bool Negative, string Whole, string Fraction) Split(string s)
    {
        var start = s[0] is '+' or '-' ? 1 : 0;
        var point = s.IndexOf('.');
        var whole = (point < 0 ? s.Substring(start) : s.Substring(start, point - start)).TrimStart('0');
        var fraction = point < 0 ? "" : s.Substring(point + 1).TrimEnd('0');
        return (s[0] == '-' && whole.Length + fraction.Length > 0, whole, fraction);
    }

    private static int CompareDecimals(string a, string b)
    {
        var x = Split(a);
        var y = Split(b);
        if (x.Negative != y.Negative) return x.Negative ? -1 : 1;
        var result = x.Whole.Length != y.Whole.Length ? x.Whole.Length.CompareTo(y.Whole.Length) : string.CompareOrdinal(x.Whole, y.Whole);
        if (result == 0) result = string.CompareOrdinal(x.Fraction, y.Fraction);
        return Math.Sign(x.Negative ? -result : result);
    }

    private static bool IsLanguage(string s)
    {
        // [a-zA-Z]{1,8}(-[a-zA-Z0-9]{1,8})*
        var parts = s.Split('-');
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length is < 1 or > 8) return false;
            foreach (var c in parts[i])
                if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' || (i > 0 && Digit(c)))) return false;
        }
        return true;
    }

    /// <summary>Number of bytes in a valid base64 text.</summary>
    public static int Base64Length(string s)
    {
        int count = 0, padding = 0;
        foreach (var c in s)
        {
            if (c is ' ' or '\t' or '\r' or '\n') continue;
            count++;
            if (c == '=') padding++;
        }
        return count / 4 * 3 - padding;
    }

    private static bool Digit(char c) => c is >= '0' and <= '9';

    private static bool IsDecimal(string s)
    {
        var i = s.Length > 0 && s[0] is '+' or '-' ? 1 : 0;
        var digits = 0;
        for (; i < s.Length && Digit(s[i]); i++) digits++;
        if (i < s.Length && s[i] == '.')
            for (i++; i < s.Length && Digit(s[i]); i++) digits++;
        return i == s.Length && digits > 0;
    }

    private static bool IsBase64(string s)
    {
        int count = 0, padding = 0, last = 0;
        foreach (var c in s)
        {
            if (c is ' ' or '\t' or '\r' or '\n') continue;
            count++;
            if (c == '=') { padding++; continue; }
            var v = c switch
            {
                >= 'A' and <= 'Z' => c - 'A',
                >= 'a' and <= 'z' => c - 'a' + 26,
                >= '0' and <= '9' => c - '0' + 52,
                '+' => 62,
                '/' => 63,
                _ => -1,
            };
            if (v < 0 || padding > 0) return false;
            last = v;
        }
        if (count % 4 != 0 || padding > 2) return false;
        // The bits that the padding cuts off must be zero.
        return padding == 0 || (last & (padding == 1 ? 0x3 : 0xF)) == 0;
    }

    /// <summary>A point in time, in seconds with the digits of the fraction beside it.</summary>
    private struct Moment
    {
        public long Seconds;
        public string Fraction;
        public bool HasZone;

        // The shift is a number of seconds to add to the other moment first.
        public int CompareTo(Moment other, int shift)
        {
            var result = Seconds.CompareTo(other.Seconds + shift);
            return Math.Sign(result != 0 ? result : string.CompareOrdinal(Fraction, other.Fraction));
        }
    }

    // Days up to the start of the year, also right for years before year 1.
    private static long DaysBefore(long year)
    {
        var y = year - 1;
        return y * 365 + Floor(y, 4) - Floor(y, 100) + Floor(y, 400);
        static long Floor(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    }

    private static bool ReadMoment(string s, bool date, bool time, out Moment moment, bool yearOnly = false)
    {
        moment = new Moment { Fraction = "" };
        var i = 0;
        if (date)
        {
            var negative = s.Length > 0 && s[0] == '-';
            if (negative) i++;
            var start = i;
            while (i < s.Length && Digit(s[i])) i++;
            var length = i - start;
            if (length < 4 || (length > 4 && s[start] == '0')) return false;
            if (!int.TryParse(s.Substring(start, length), out var year) || year == 0) return false;
            if (negative) year = -year;
            int month = 1, day = 1;
            if (!yearOnly && (!Char(s, ref i, '-') || !Two(s, ref i, out month) || !Char(s, ref i, '-') || !Two(s, ref i, out day)))
                return false;
            if (month is < 1 or > 12 || day < 1 || day > DaysInMonth(year, month)) return false;
            if (time && !Char(s, ref i, 'T')) return false;
            var days = DaysBefore(year) + day;
            for (var m = 1; m < month; m++) days += DaysInMonth(year, m);
            moment.Seconds = days * 86400;
        }
        if (time)
        {
            if (!Two(s, ref i, out var hour) || !Char(s, ref i, ':') || !Two(s, ref i, out var minute)
                || !Char(s, ref i, ':') || !Two(s, ref i, out var second)) return false;
            var fraction = false;
            if (i < s.Length && s[i] == '.')
            {
                var start = ++i;
                for (; i < s.Length && Digit(s[i]); i++) fraction |= s[i] != '0';
                if (i == start) return false;
                moment.Fraction = s.Substring(start, i - start).TrimEnd('0');
            }
            if (minute > 59 || second > 59) return false;
            if (hour > 24 || (hour == 24 && (minute != 0 || second != 0 || fraction))) return false;
            moment.Seconds += hour * 3600 + minute * 60 + second;
        }
        if (i == s.Length) return true;
        moment.HasZone = true;
        if (s[i] == 'Z') return i + 1 == s.Length;
        if (s[i] is not ('+' or '-')) return false;
        var east = s[i] == '+';
        i++;
        if (!Two(s, ref i, out var zoneHour) || !Char(s, ref i, ':') || !Two(s, ref i, out var zoneMinute)) return false;
        moment.Seconds -= (east ? 1 : -1) * (zoneHour * 3600 + zoneMinute * 60);
        return i == s.Length && zoneMinute <= 59 && (zoneHour < 14 || (zoneHour == 14 && zoneMinute == 0));
    }

    private static int DaysInMonth(int year, int month) => month switch
    {
        2 => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        _ => 31,
    };

    private static bool Char(string s, ref int i, char expected)
    {
        if (i >= s.Length || s[i] != expected) return false;
        i++;
        return true;
    }

    private static bool Two(string s, ref int i, out int value)
    {
        value = 0;
        if (i + 2 > s.Length || !Digit(s[i]) || !Digit(s[i + 1])) return false;
        value = (s[i] - '0') * 10 + s[i + 1] - '0';
        i += 2;
        return true;
    }
}
