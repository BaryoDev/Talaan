using System.Globalization;
using System.Text;

namespace EveryInvoice.Validation.XPath;

/// <summary>Conversion between xs:double / xs:float and text, following the XPath rules.</summary>
internal static class NumberFormat
{
    public static string ToXPathString(double d)
    {
        if (double.IsNaN(d)) return "NaN";
        if (double.IsPositiveInfinity(d)) return "INF";
        if (double.IsNegativeInfinity(d)) return "-INF";
        if (d == 0) return 1 / d < 0 ? "-0" : "0";
        double abs = Math.Abs(d);
        if (abs < 1e6 && abs == Math.Floor(abs)) return ((long)d).ToString(CultureInfo.InvariantCulture);
        return Format(d.ToString("R", CultureInfo.InvariantCulture), abs >= 1e-6 && abs < 1e6);
    }

    public static string ToXPathString(float f)
    {
        if (float.IsNaN(f)) return "NaN";
        if (float.IsPositiveInfinity(f)) return "INF";
        if (float.IsNegativeInfinity(f)) return "-INF";
        if (f == 0) return 1 / f < 0 ? "-0" : "0";
        float abs = Math.Abs(f);
        return Format(f.ToString("R", CultureInfo.InvariantCulture), abs >= 1e-6f && abs < 1e6f);
    }

    // Takes the shortest round-trip text of the runtime apart and writes it in XPath notation.
    private static string Format(string r, bool plain)
    {
        bool negative = r[0] == '-';
        int e = r.IndexOf('E');
        int exponent = e < 0 ? 0 : int.Parse(r.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        string mantissa = r.Substring(negative ? 1 : 0, (e < 0 ? r.Length : e) - (negative ? 1 : 0));
        int point = mantissa.IndexOf('.');
        string digits = point < 0 ? mantissa : mantissa.Remove(point, 1);
        int pointAt = (point < 0 ? mantissa.Length : point) + exponent;
        string trimmed = digits.TrimStart('0');
        pointAt -= digits.Length - trimmed.Length;
        digits = trimmed.TrimEnd('0');

        var sb = new StringBuilder(32);
        if (negative) sb.Append('-');
        if (plain)
        {
            if (pointAt <= 0) sb.Append("0.").Append('0', -pointAt).Append(digits);
            else if (pointAt >= digits.Length) sb.Append(digits).Append('0', pointAt - digits.Length);
            else sb.Append(digits, 0, pointAt).Append('.').Append(digits, pointAt, digits.Length - pointAt);
        }
        else
        {
            sb.Append(digits[0]).Append('.');
            if (digits.Length == 1) sb.Append('0'); else sb.Append(digits, 1, digits.Length - 1);
            sb.Append('E').Append((pointAt - 1).ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    /// <summary>Parses the xs:double lexical form (already trimmed).</summary>
    public static bool TryParseXPathDouble(string s, out double value)
    {
        value = 0;
        switch (s)
        {
            case "INF":
            case "+INF":
                value = double.PositiveInfinity;
                return true;
            case "-INF":
                value = double.NegativeInfinity;
                return true;
            case "NaN":
                value = double.NaN;
                return true;
        }
        if (!IsDoubleLexical(s)) return false;
        value = ParseDouble(s);
        return true;
    }

    private static bool IsDoubleLexical(string s)
    {
        int i = 0, n = s.Length, digits = 0;
        if (i < n && (s[i] == '-' || s[i] == '+')) i++;
        while (i < n && IsDigit(s[i])) { i++; digits++; }
        if (i < n && s[i] == '.')
        {
            i++;
            while (i < n && IsDigit(s[i])) { i++; digits++; }
        }
        if (digits == 0) return false;
        if (i == n) return true;
        if (s[i] != 'e' && s[i] != 'E') return false;
        i++;
        if (i < n && (s[i] == '-' || s[i] == '+')) i++;
        int start = i;
        while (i < n && IsDigit(s[i])) i++;
        return i > start && i == n;
    }

    public static bool IsDigit(char c) => (uint)(c - '0') <= 9;

    /// <summary>Parses text already known to be a valid number; overflow gives an infinity on every framework.</summary>
    public static double ParseDouble(string s)
    {
        try
        {
            double d = double.Parse(ClampExponent(s), NumberStyles.Float, CultureInfo.InvariantCulture);
            // .NET Framework loses the sign of zero.
            return d == 0 && s[0] == '-' ? -0.0 : d;
        }
        catch (OverflowException)
        {
            return s[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
        }
    }

    // The runtime's parser overflows its exponent counter on absurd exponents such as 1E99999999999.
    private static string ClampExponent(string s)
    {
        int e = s.IndexOfAny(ExponentChars);
        if (e < 0 || s.Length - e < 9) return s;
        bool negative = s[e + 1] == '-';
        string digits = s.Substring(e + 1).TrimStart('+', '-').TrimStart('0');
        if (digits.Length > 7) digits = "9999999";
        else if (digits.Length == 0) digits = "0";
        return s.Substring(0, e) + (negative ? "E-" : "E") + digits;
    }

    private static readonly char[] ExponentChars = { 'e', 'E' };
}
