using System.Globalization;
using System.Numerics;

namespace EveryInvoice.Validation.XPath;

/// <summary>Arbitrary-precision decimal: Unscaled / 10^Scale, always kept without trailing zeros.</summary>
internal readonly struct BigDecimal : IEquatable<BigDecimal>, IComparable<BigDecimal>
{
    /// <summary>Longest digit string accepted. Real amounts have about ten; parsing time grows with the square.</summary>
    public const int MaxDigits = 20_000;

    /// <summary>Digits kept after the point when a division does not come out even (the value Saxon uses).</summary>
    public const int DivisionPrecision = 18;

    public static readonly BigDecimal Zero = new(BigInteger.Zero, 0);
    public static readonly BigDecimal One = new(BigInteger.One, 0);

    public readonly BigInteger Unscaled;
    public readonly int Scale;

    public BigDecimal(BigInteger unscaled, int scale)
    {
        if (scale < 0)
        {
            unscaled *= Pow10(-scale);
            scale = 0;
        }
        if (scale > 0) Strip(ref unscaled, ref scale);
        Unscaled = unscaled;
        Scale = scale;
    }

    private static void Strip(ref BigInteger unscaled, ref int scale)
    {
        if (unscaled.IsZero) { scale = 0; return; }
        if (unscaled >= long.MinValue && unscaled <= long.MaxValue)
        {
            long v = (long)unscaled;
            if (v % 10 != 0) return;
            do { v /= 10; scale--; } while (scale > 0 && v % 10 == 0);
            unscaled = v;
            return;
        }
        // Growing steps, so that a long run of zeros does not cost one big division per zero.
        bool progress = true;
        while (progress)
        {
            progress = false;
            for (int step = 1; step <= scale; step *= 2)
            {
                BigInteger q = BigInteger.DivRem(unscaled, Pow10(step), out BigInteger rem);
                if (!rem.IsZero) break;
                unscaled = q;
                scale -= step;
                progress = true;
            }
        }
    }

    private static readonly BigInteger Ten = 10;
    private static readonly BigInteger[] s_powers = MakePowers();

    private static BigInteger[] MakePowers()
    {
        var p = new BigInteger[64];
        p[0] = BigInteger.One;
        for (int i = 1; i < p.Length; i++) p[i] = p[i - 1] * 10;
        return p;
    }

    public static BigInteger Pow10(int n) => n < s_powers.Length ? s_powers[n] : BigInteger.Pow(Ten, n);

    public bool IsZero => Unscaled.IsZero;
    public bool IsInteger => Scale == 0;
    public int Sign => Unscaled.Sign;

    public static BigDecimal operator +(BigDecimal a, BigDecimal b)
    {
        if (a.Scale == b.Scale) return new(a.Unscaled + b.Unscaled, a.Scale);
        return a.Scale > b.Scale
            ? new(a.Unscaled + b.Unscaled * Pow10(a.Scale - b.Scale), a.Scale)
            : new(a.Unscaled * Pow10(b.Scale - a.Scale) + b.Unscaled, b.Scale);
    }

    public static BigDecimal operator -(BigDecimal a) => new(-a.Unscaled, a.Scale);
    public static BigDecimal operator -(BigDecimal a, BigDecimal b) => a + -b;
    public static BigDecimal operator *(BigDecimal a, BigDecimal b) => new(a.Unscaled * b.Unscaled, a.Scale + b.Scale);

    /// <summary>Division as Saxon does it, since rules round and compare the result: 18 digits after the point plus the
    /// scale of a minus the scale of b, never below 18, half rounded towards zero. The scale of a decimal such as 700 is
    /// -2 there; <paramref name="wholeA"/> and <paramref name="wholeB"/> say that an operand is an xs:integer with scale 0.</summary>
    public static BigDecimal Divide(BigDecimal a, BigDecimal b, bool wholeA = false, bool wholeB = false)
    {
        int scale = DivisionPrecision + Math.Max(0, (wholeA ? 0 : a.StrippedScale()) - (wholeB ? 0 : b.StrippedScale()));
        int shift = scale - a.Scale + b.Scale;
        BigInteger numerator = a.Unscaled, denominator = b.Unscaled;
        if (shift >= 0) numerator *= Pow10(shift); else denominator *= Pow10(-shift);
        BigInteger q = BigInteger.DivRem(numerator, denominator, out BigInteger rem);
        if (!rem.IsZero && BigInteger.Abs(rem) * 2 > BigInteger.Abs(denominator))
            q += numerator.Sign * denominator.Sign;
        return new(q, scale);
    }

    /// <summary>The scale without trailing zeros, below zero for multiples of ten.</summary>
    private int StrippedScale()
    {
        if (Scale != 0 || Unscaled.IsZero || !(Unscaled % 10).IsZero) return Scale;
        string digits = Unscaled.ToString(CultureInfo.InvariantCulture);
        return digits.TrimEnd('0').Length - digits.Length;
    }

    /// <summary>The integer part of a / b, truncated towards zero.</summary>
    public static BigInteger IntegerDivide(BigDecimal a, BigDecimal b)
    {
        Align(a, b, out BigInteger x, out BigInteger y, out _);
        return BigInteger.Divide(x, y);
    }

    public static BigDecimal Remainder(BigDecimal a, BigDecimal b)
    {
        Align(a, b, out BigInteger x, out BigInteger y, out int scale);
        return new(BigInteger.Remainder(x, y), scale);
    }

    private static void Align(BigDecimal a, BigDecimal b, out BigInteger x, out BigInteger y, out int scale)
    {
        scale = Math.Max(a.Scale, b.Scale);
        x = a.Unscaled * Pow10(scale - a.Scale);
        y = b.Unscaled * Pow10(scale - b.Scale);
    }

    public BigInteger Truncate() => Scale == 0 ? Unscaled : BigInteger.Divide(Unscaled, Pow10(Scale));

    public BigInteger Floor()
    {
        if (Scale == 0) return Unscaled;
        BigInteger q = BigInteger.DivRem(Unscaled, Pow10(Scale), out BigInteger rem);
        return rem.Sign < 0 ? q - 1 : q;
    }

    public BigInteger Ceiling()
    {
        if (Scale == 0) return Unscaled;
        BigInteger q = BigInteger.DivRem(Unscaled, Pow10(Scale), out BigInteger rem);
        return rem.Sign > 0 ? q + 1 : q;
    }

    /// <summary>fn:round: halves go towards positive infinity.</summary>
    public BigDecimal Round(int digits)
    {
        if (digits >= Scale) return this;
        if (TooCoarse(digits)) return Zero;
        BigInteger unit = Pow10(Scale - digits);
        BigInteger q = BigInteger.DivRem(Unscaled, unit, out BigInteger rem);
        if (rem.Sign < 0) { q -= 1; rem += unit; }
        if (rem * 2 >= unit) q += 1;
        return new(q, digits);
    }

    /// <summary>fn:round-half-to-even.</summary>
    public BigDecimal RoundHalfToEven(int digits)
    {
        if (digits >= Scale) return this;
        if (TooCoarse(digits)) return Zero;
        BigInteger unit = Pow10(Scale - digits);
        BigInteger q = BigInteger.DivRem(Unscaled, unit, out BigInteger rem);
        if (rem.Sign < 0) { q -= 1; rem += unit; }
        int c = (rem * 2).CompareTo(unit);
        if (c > 0 || (c == 0 && !q.IsEven)) q += 1;
        return new(q, digits);
    }

    // round(x, -1000000000) must not build a power of ten with a billion digits.
    private bool TooCoarse(int digits) => digits < 0 && -(long)digits > MaxDigits * 4L;

    /// <summary>Cuts to nine digits after the point.</summary>
    public BigDecimal TruncateToNanos() => Scale <= 9 ? this : new(BigInteger.Divide(Unscaled, Pow10(Scale - 9)), 9);

    public int CompareTo(BigDecimal other)
    {
        if (Scale == other.Scale) return Unscaled.CompareTo(other.Unscaled);
        int s = Sign.CompareTo(other.Sign);
        if (s != 0) return s;
        return Scale > other.Scale
            ? Unscaled.CompareTo(other.Unscaled * Pow10(Scale - other.Scale))
            : (Unscaled * Pow10(other.Scale - Scale)).CompareTo(other.Unscaled);
    }

    public bool Equals(BigDecimal other) => Scale == other.Scale && Unscaled == other.Unscaled;
    public override bool Equals(object? obj) => obj is BigDecimal d && Equals(d);
    public override int GetHashCode() => unchecked(Unscaled.GetHashCode() * 31 + Scale);

    /// <summary>Parses the xs:decimal lexical form (already trimmed): sign, digits, one point; no exponent.</summary>
    public static bool TryParse(string s, out BigDecimal value)
    {
        value = Zero;
        int i = 0, n = s.Length;
        bool negative = false;
        if (n > 0 && (s[0] == '-' || s[0] == '+')) { negative = s[0] == '-'; i = 1; }
        int digits = 0, scale = 0;
        bool point = false;
        long small = 0;
        for (int j = i; j < n; j++)
        {
            char c = s[j];
            if (c == '.')
            {
                if (point) return false;
                point = true;
                continue;
            }
            if (c < '0' || c > '9') return false;
            digits++;
            if (point) scale++;
            if (digits <= 18) small = small * 10 + (c - '0');
        }
        if (digits == 0) return false;
        if (digits <= 18)
        {
            value = new BigDecimal(negative ? -small : small, scale);
            return true;
        }
        if (digits > MaxDigits)
            throw new XPathException("EVERYINVOICE0001", "A number with more than " + MaxDigits + " digits is not accepted.");
        string plain = point ? s.Substring(i).Replace(".", "") : s.Substring(i);
        BigInteger big = BigInteger.Parse(plain, NumberStyles.None, CultureInfo.InvariantCulture);
        value = new BigDecimal(negative ? -big : big, scale);
        return true;
    }

    /// <summary>The exact value of a finite double.</summary>
    public static BigDecimal FromDouble(double d)
    {
        if (d == 0) return Zero;
        long bits = BitConverter.DoubleToInt64Bits(d);
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0) exponent++; else mantissa |= 1L << 52;
        exponent -= 1075;
        while ((mantissa & 1) == 0) { mantissa >>= 1; exponent++; }
        BigInteger m = bits < 0 ? -mantissa : mantissa;
        return exponent >= 0
            ? new(m << exponent, 0)
            : new(m * BigInteger.Pow(5, -exponent), -exponent);
    }

    /// <summary>The value of the shortest decimal form that reads back as this double, which is not its exact value.</summary>
    public static BigDecimal ShortestFromDouble(double d)
    {
        string s = d.ToString("R", CultureInfo.InvariantCulture);
        if (double.Parse(s, CultureInfo.InvariantCulture) != d) s = d.ToString("E16", CultureInfo.InvariantCulture);
        int e = s.IndexOf('E');
        if (!TryParse(e < 0 ? s : s.Substring(0, e), out BigDecimal value)) return FromDouble(d);
        return e < 0 ? value : new(value.Unscaled, value.Scale - int.Parse(s.Substring(e + 1), CultureInfo.InvariantCulture));
    }

    /// <summary>The whole number xs:integer makes of a double: beyond the range of a long, Saxon reads the shortest
    /// decimal form and fills up with zeros instead of taking the exact value.</summary>
    public static BigInteger IntegerFromDouble(double d) => Math.Abs(d) < 9.2e18 ? (long)d : ShortestFromDouble(d).Truncate();

    /// <summary>For a value in [0, 1] with at most nine digits after the point: that fraction in billionths.</summary>
    public long ToNanos() => (long)(Unscaled * Pow10(9 - Scale));

    private static readonly double[] s_doublePowers =
    {
        1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
        1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22,
    };

    /// <summary>The nearest double.</summary>
    public double ToDouble()
    {
        // Both operands are exact, so the one division rounds correctly.
        if (Scale < s_doublePowers.Length && Unscaled >= -(1L << 53) && Unscaled <= 1L << 53)
            return (double)(long)Unscaled / s_doublePowers[Scale];
        return NumberFormat.ParseDouble(Unscaled.ToString(CultureInfo.InvariantCulture) + "E-" + Scale.ToString(CultureInfo.InvariantCulture));
    }

    public override string ToString()
    {
        string digits = BigInteger.Abs(Unscaled).ToString(CultureInfo.InvariantCulture);
        if (Scale > 0)
        {
            if (digits.Length <= Scale) digits = new string('0', Scale - digits.Length + 1) + digits;
            digits = digits.Substring(0, digits.Length - Scale) + "." + digits.Substring(digits.Length - Scale);
        }
        return Unscaled.Sign < 0 ? "-" + digits : digits;
    }
}
