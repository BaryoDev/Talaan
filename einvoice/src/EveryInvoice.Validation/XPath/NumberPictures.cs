using System.Globalization;
using System.Numerics;
using System.Text;

namespace EveryInvoice.Validation.XPath;

/// <summary>fn:format-integer and format-number, for the pictures rule files use: digits with grouping, optional
/// digits, fractions, percent, and Roman or alphabetic numbering.</summary>
internal static class NumberPictures
{
    public static string FormatInteger(BigInteger value, string picture)
    {
        int semicolon = picture.LastIndexOf(';');
        string primary = semicolon > 0 ? picture.Substring(0, semicolon) : picture;
        BigInteger abs = BigInteger.Abs(value);
        string sign = value.Sign < 0 ? "-" : "";
        switch (primary)
        {
            case "": throw BadPicture("format-integer", picture);
            case "A": return abs.IsZero ? sign + "0" : sign + Letters(abs);
            case "a": return abs.IsZero ? sign + "0" : sign + Letters(abs).ToLowerInvariant();
            case "I": return sign + Roman(abs);
            case "i": return sign + Roman(abs).ToLowerInvariant();
        }
        bool hasDigit = false;
        foreach (char c in primary)
        {
            hasDigit |= NumberFormat.IsDigit(c);
            if (char.IsLetter(c)) return sign + abs.ToString(CultureInfo.InvariantCulture);
        }
        if (!hasDigit) throw BadPicture("format-integer", picture);
        int minimum = 0;
        var separators = new List<KeyValuePair<int, char>>();
        int digits = 0;
        for (int i = primary.Length - 1; i >= 0; i--)
        {
            char c = primary[i];
            if (NumberFormat.IsDigit(c)) { digits++; minimum++; }
            else if (c == '#') digits++;
            else separators.Add(new(digits, c));
        }
        return sign + Group(abs.ToString(CultureInfo.InvariantCulture).PadLeft(minimum, '0'), separators);
    }

    // Separators are given as (digits to the right, character); equal distances repeat to the left.
    private static string Group(string digits, List<KeyValuePair<int, char>> separators)
    {
        if (separators.Count == 0) return digits;
        int step = separators[0].Key;
        bool regular = step > 0;
        for (int i = 0; i < separators.Count; i++) regular &= separators[i].Key == step * (i + 1) && separators[i].Value == separators[0].Value;
        var sb = new StringBuilder();
        for (int i = 0; i < digits.Length; i++)
        {
            int right = digits.Length - i;
            if (i > 0)
            {
                if (regular) { if (right % step == 0) sb.Append(separators[0].Value); }
                else foreach (KeyValuePair<int, char> s in separators) if (s.Key == right) sb.Append(s.Value);
            }
            sb.Append(digits[i]);
        }
        return sb.ToString();
    }

    private static string Letters(BigInteger n)
    {
        var sb = new StringBuilder();
        while (n.Sign > 0)
        {
            n -= 1;
            sb.Insert(0, (char)('A' + (int)(n % 26)));
            n /= 26;
        }
        return sb.ToString();
    }

    private static readonly int[] RomanValues = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
    private static readonly string[] RomanDigits = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };

    private static string Roman(BigInteger value)
    {
        if (value.IsZero || value > 9999) return value.ToString(CultureInfo.InvariantCulture);
        int n = (int)value;
        var sb = new StringBuilder();
        for (int i = 0; i < RomanValues.Length; i++)
            while (n >= RomanValues[i]) { sb.Append(RomanDigits[i]); n -= RomanValues[i]; }
        return sb.ToString();
    }

    private static XPathException BadPicture(string function, string picture) =>
        new(function == "format-integer" ? "FODF1310" : "XTDE1310", "Invalid picture for " + function + ": \"" + picture + "\"");

    public static string FormatNumber(NumericItem number, string picture)
    {
        double d = number.ToDouble();
        bool negative = d < 0 || (d == 0 && number is DoubleItem && 1 / d < 0);
        int semicolon = picture.IndexOf(';');
        string part = semicolon < 0 ? picture : negative ? picture.Substring(semicolon + 1) : picture.Substring(0, semicolon);
        if (double.IsNaN(d)) return "NaN";

        int start = 0, end = part.Length;
        while (start < end && !IsActive(part[start])) start++;
        while (end > start && !IsActive(part[end - 1])) end--;
        string prefix = part.Substring(0, start), suffix = part.Substring(end), body = part.Substring(start, end - start);
        if (negative && semicolon < 0) prefix = "-" + prefix;
        if (double.IsInfinity(d)) return prefix + "Infinity" + suffix;

        int point = body.IndexOf('.');
        string whole = point < 0 ? body : body.Substring(0, point), fraction = point < 0 ? "" : body.Substring(point + 1);
        if (body.IndexOf('.', point + 1) >= 0 && point >= 0) throw BadPicture("format-number", picture);
        int minWhole = 0, minFraction = 0, maxFraction = 0, digits = 0;
        var separators = new List<KeyValuePair<int, char>>();
        for (int i = whole.Length - 1; i >= 0; i--)
        {
            if (whole[i] == ',') { separators.Add(new(digits, ',')); continue; }
            digits++;
            if (whole[i] != '#') minWhole++;
        }
        foreach (char c in fraction)
        {
            if (c == ',') continue;
            maxFraction++;
            if (c != '#') minFraction++;
        }
        if (digits + maxFraction == 0) throw BadPicture("format-number", picture);
        if (minWhole == 0 && maxFraction == 0) minWhole = 1;

        BigDecimal value = number.ToBigDecimal();
        if (value.Sign < 0) value = -value;
        if (prefix.IndexOf('%') >= 0 || suffix.IndexOf('%') >= 0) value *= new BigDecimal(100, 0);
        else if (prefix.IndexOf('\u2030') >= 0 || suffix.IndexOf('\u2030') >= 0) value *= new BigDecimal(1000, 0);
        string text = value.RoundHalfToEven(maxFraction).ToString();
        int dot = text.IndexOf('.');
        string w = dot < 0 ? text : text.Substring(0, dot), f = dot < 0 ? "" : text.Substring(dot + 1);
        if (w == "0") w = "";
        w = w.PadLeft(minWhole, '0');
        f = f.PadRight(minFraction, '0');
        if (w.Length == 0 && f.Length == 0) w = "0";
        return prefix + Group(w, separators) + (f.Length == 0 ? "" : "." + f) + suffix;
    }

    private static bool IsActive(char c) => NumberFormat.IsDigit(c) || c is '#' or '.' or ',';
}
