using System.Globalization;
using System.Numerics;
using System.Text;

namespace EveryInvoice.Validation.XPath;

/// <summary>xs:date, xs:time, xs:dateTime and the xs:g* types. Fields a type does not have hold the reference
/// values 1972-12-31 / 00:00:00 that the comparison rules prescribe.</summary>
internal sealed class DateTimeItem : AtomicValue
{
    public const int NanosPerSecond = 1_000_000_000;

    public readonly int Year;
    public readonly int Month;
    public readonly int Day;
    public readonly int Hour;
    public readonly int Minute;
    public readonly int Second;
    public readonly int Nanosecond;
    /// <summary>Offset from UTC in minutes, or null without a timezone.</summary>
    public readonly int? Offset;

    public DateTimeItem(AtomicType type, int year, int month, int day, int hour, int minute, int second, int nanosecond, int? offset)
        : base(type)
    {
        Year = year;
        Month = month;
        Day = day;
        Hour = hour;
        Minute = minute;
        Second = second;
        Nanosecond = nanosecond;
        Offset = offset;
    }

    // Days since 1970-01-01 in the proleptic Gregorian calendar with a year 0.
    public static long DaysFromCivil(long y, int m, int d)
    {
        y -= m <= 2 ? 1 : 0;
        long era = (y >= 0 ? y : y - 399) / 400;
        long yoe = y - era * 400;
        long doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
        long doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    public static void CivilFromDays(long z, out long year, out int month, out int day)
    {
        z += 719468;
        long era = (z >= 0 ? z : z - 146096) / 146097;
        long doe = z - era * 146097;
        long yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        long doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        long mp = (5 * doy + 2) / 153;
        day = (int)(doy - (153 * mp + 2) / 5 + 1);
        month = (int)(mp < 10 ? mp + 3 : mp - 9);
        year = yoe + era * 400 + (month <= 2 ? 1 : 0);
    }

    public static int DaysInMonth(long year, int month) => month switch
    {
        2 => (year % 4 == 0 && year % 100 != 0) || year % 400 == 0 ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        _ => 31,
    };

    /// <summary>Local clock reading in seconds since 1970-01-01T00:00:00, offset not applied.</summary>
    private long LocalSeconds => DaysFromCivil(Year, Month, Day) * 86400 + Hour * 3600 + Minute * 60 + Second;

    /// <summary>Seconds since 1970-01-01T00:00:00Z, without the fraction.</summary>
    public long ToSeconds(int implicitOffset) => LocalSeconds - (Offset ?? implicitOffset) * 60L;

    public int CompareInstant(DateTimeItem other, int implicitOffset)
    {
        int c = ToSeconds(implicitOffset).CompareTo(other.ToSeconds(implicitOffset));
        return c != 0 ? c : Nanosecond.CompareTo(other.Nanosecond);
    }

    public BigDecimal SecondsWithFraction => new BigDecimal(Second, 0) + new BigDecimal(Nanosecond, 9);

    /// <summary>Builds a value from a local clock reading.</summary>
    public static DateTimeItem FromLocalSeconds(AtomicType type, long seconds, int nanos, int? offset)
    {
        long days = seconds / 86400;
        long rest = seconds % 86400;
        if (rest < 0) { rest += 86400; days--; }
        CivilFromDays(days, out long y, out int m, out int d);
        if (y is > int.MaxValue or < int.MinValue) throw new XPathException("FODT0001", "The year is out of range.");
        if (type.Primitive == Primitive.Date) return new(type, (int)y, m, d, 0, 0, 0, 0, offset);
        if (type.Primitive == Primitive.Time) { y = 1972; m = 12; d = 31; }
        return new(type, (int)y, m, d, (int)(rest / 3600), (int)(rest / 60 % 60), (int)(rest % 60), nanos, offset);
    }

    public DateTimeItem AddSeconds(BigDecimal seconds)
    {
        BigInteger whole = seconds.Floor();
        long nanos = Nanosecond + (seconds - new BigDecimal(whole, 0)).Round(9).ToNanos();
        if (nanos >= NanosPerSecond) { nanos -= NanosPerSecond; whole += 1; }
        if (BigInteger.Abs(whole) > 1L << 56) throw new XPathException("FODT0001", "The date is out of range.");
        return FromLocalSeconds(Type, LocalSeconds + (long)whole, (int)nanos, Offset);
    }

    public DateTimeItem AddMonths(BigInteger months)
    {
        BigInteger total = (BigInteger)Year * 12 + Month - 1 + months;
        if (BigInteger.Abs(total) > 12L * int.MaxValue) throw new XPathException("FODT0001", "The date is out of range.");
        long t = (long)total;
        long year = t >= 0 ? t / 12 : -((11 - t) / 12);
        int month = (int)(t - year * 12) + 1;
        int day = Math.Min(Day, DaysInMonth(year, month));
        return new(Type, (int)year, month, day, Hour, Minute, Second, Nanosecond, Offset);
    }

    /// <summary>fn:adjust-dateTime-to-timezone and its siblings.</summary>
    public DateTimeItem AdjustTo(int? offset)
    {
        if (offset is null || Offset is null) return new(Type, Year, Month, Day, Hour, Minute, Second, Nanosecond, offset);
        return FromLocalSeconds(Type, LocalSeconds + (offset.Value - Offset.Value) * 60L, Nanosecond, offset);
    }

    public override AtomicValue WithType(AtomicType type) => new DateTimeItem(type, Year, Month, Day, Hour, Minute, Second, Nanosecond, Offset);

    public override string StringValue
    {
        get
        {
            var sb = new StringBuilder(32);
            switch (Primitive)
            {
                case Primitive.DateTime:
                    AppendYear(sb); sb.Append('-'); Two(sb, Month).Append('-'); Two(sb, Day).Append('T'); AppendTime(sb);
                    break;
                case Primitive.Date:
                    AppendYear(sb); sb.Append('-'); Two(sb, Month).Append('-'); Two(sb, Day);
                    break;
                case Primitive.Time: AppendTime(sb); break;
                case Primitive.GYear: AppendYear(sb); break;
                case Primitive.GYearMonth: AppendYear(sb); sb.Append('-'); Two(sb, Month); break;
                case Primitive.GMonth: sb.Append("--"); Two(sb, Month); break;
                case Primitive.GMonthDay: sb.Append("--"); Two(sb, Month).Append('-'); Two(sb, Day); break;
                case Primitive.GDay: sb.Append("---"); Two(sb, Day); break;
            }
            AppendOffset(sb, Offset);
            return sb.ToString();
        }
    }

    private void AppendYear(StringBuilder sb)
    {
        if (Year < 0) sb.Append('-');
        sb.Append(Math.Abs((long)Year).ToString("0000", CultureInfo.InvariantCulture));
    }

    private void AppendTime(StringBuilder sb)
    {
        Two(sb, Hour).Append(':');
        Two(sb, Minute).Append(':');
        Two(sb, Second);
        if (Nanosecond != 0) sb.Append('.').Append(Nanosecond.ToString("000000000", CultureInfo.InvariantCulture).TrimEnd('0'));
    }

    private static StringBuilder Two(StringBuilder sb, int n) => sb.Append((char)('0' + n / 10)).Append((char)('0' + n % 10));

    public static void AppendOffset(StringBuilder sb, int? offset)
    {
        if (offset is not { } o) return;
        if (o == 0) { sb.Append('Z'); return; }
        sb.Append(o < 0 ? '-' : '+');
        o = Math.Abs(o);
        Two(sb, o / 60).Append(':');
        Two(sb, o % 60);
    }

    /// <summary>Parses the lexical form of <paramref name="type"/> (already trimmed). Returns null when malformed;
    /// <paramref name="code"/> then tells a malformed value (FORG0001) from one out of range (FODT0001).</summary>
    public static DateTimeItem? Parse(string s, AtomicType type, out string code)
    {
        code = "FORG0001";
        int i = 0;
        int year = 1972, month = 12, day = 31, hour = 0, minute = 0, second = 0, nanos = 0;
        bool endOfDay = false;
        Primitive p = type.Primitive;

        if (p is Primitive.Date or Primitive.DateTime or Primitive.GYear or Primitive.GYearMonth)
        {
            bool negative = i < s.Length && s[i] == '-';
            if (negative) i++;
            int start = i;
            while (i < s.Length && NumberFormat.IsDigit(s[i])) i++;
            int length = i - start;
            if (length < 4 || (length > 4 && s[start] == '0')) return null;
            if (length > 9) { code = "FODT0001"; return null; }
            year = int.Parse(s.Substring(start, length), NumberStyles.None, CultureInfo.InvariantCulture);
            if (negative) year = -year;
            month = 1;
            day = 1;
            if (p != Primitive.GYear && (!Literal(s, ref i, '-') || !TwoDigits(s, ref i, out month))) return null;
            if (p is Primitive.Date or Primitive.DateTime && (!Literal(s, ref i, '-') || !TwoDigits(s, ref i, out day))) return null;
            if (p == Primitive.DateTime && !Literal(s, ref i, 'T')) return null;
        }
        else if (p is Primitive.GMonth or Primitive.GMonthDay)
        {
            if (!Literal(s, ref i, '-') || !Literal(s, ref i, '-') || !TwoDigits(s, ref i, out month)) return null;
            day = 1;
            if (p == Primitive.GMonthDay && (!Literal(s, ref i, '-') || !TwoDigits(s, ref i, out day))) return null;
        }
        else if (p == Primitive.GDay)
        {
            if (!Literal(s, ref i, '-') || !Literal(s, ref i, '-') || !Literal(s, ref i, '-') || !TwoDigits(s, ref i, out day)) return null;
        }
        if (month is < 1 or > 12 || day < 1 || day > DaysInMonth(year, month)) return null;

        if (p is Primitive.Time or Primitive.DateTime)
        {
            if (!TwoDigits(s, ref i, out hour) || !Literal(s, ref i, ':') || !TwoDigits(s, ref i, out minute) ||
                !Literal(s, ref i, ':') || !TwoDigits(s, ref i, out second)) return null;
            if (i < s.Length && s[i] == '.')
            {
                int start = ++i;
                int unit = NanosPerSecond / 10;
                for (; i < s.Length && NumberFormat.IsDigit(s[i]); i++)
                {
                    nanos += (s[i] - '0') * unit;
                    unit /= 10;
                }
                if (i == start) return null;
            }
            if (minute > 59 || second > 59 || hour > 24) return null;
            if (hour == 24)
            {
                if (minute != 0 || second != 0 || nanos != 0) return null;
                hour = 0;
                endOfDay = true;
            }
        }

        int? offset = null;
        if (i < s.Length)
        {
            char c = s[i++];
            if (c == 'Z')
            {
                offset = 0;
            }
            else
            {
                if (c != '+' && c != '-') return null;
                if (!TwoDigits(s, ref i, out int h) || !Literal(s, ref i, ':') || !TwoDigits(s, ref i, out int m)) return null;
                // XML Schema ends at 14:00; Saxon enforces that for xs:dateTime only.
                if (m > 59 || h > 14 || (h == 14 && m != 0 && p == Primitive.DateTime)) return null;
                offset = c == '-' ? -(h * 60 + m) : h * 60 + m;
            }
            if (i != s.Length) return null;
        }
        else if (ReferenceEquals(type, AtomicType.DateTimeStamp))
        {
            return null;
        }

        var result = new DateTimeItem(type, year, month, day, hour, minute, second, nanos, offset);
        return endOfDay && p == Primitive.DateTime ? result.AddSeconds(new BigDecimal(86400, 0)) : result;
    }

    private static bool Literal(string s, ref int i, char c)
    {
        if (i >= s.Length || s[i] != c) return false;
        i++;
        return true;
    }

    private static bool TwoDigits(string s, ref int i, out int value)
    {
        value = 0;
        if (i + 1 >= s.Length || !NumberFormat.IsDigit(s[i]) || !NumberFormat.IsDigit(s[i + 1])) return false;
        value = (s[i] - '0') * 10 + s[i + 1] - '0';
        i += 2;
        return true;
    }
}
