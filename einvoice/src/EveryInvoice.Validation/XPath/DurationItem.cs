using System.Numerics;
using System.Text;

namespace EveryInvoice.Validation.XPath;

/// <summary>xs:duration and its two totally ordered subtypes.</summary>
internal sealed class DurationItem : AtomicValue
{
    public readonly BigInteger Months;
    public readonly BigDecimal Seconds;

    public DurationItem(AtomicType type, BigInteger months, BigDecimal seconds) : base(type)
    {
        Months = months;
        Seconds = seconds;
    }

    public static DurationItem OfSeconds(BigDecimal seconds) => new(AtomicType.DayTimeDuration, 0, seconds);
    public static DurationItem OfMonths(BigInteger months) => new(AtomicType.YearMonthDuration, months, BigDecimal.Zero);

    public override AtomicValue WithType(AtomicType type) => new DurationItem(type, Months, Seconds);

    public override string StringValue
    {
        get
        {
            var sb = new StringBuilder(24);
            if (Months.Sign < 0 || Seconds.Sign < 0) sb.Append('-');
            sb.Append('P');
            int start = sb.Length;
            BigInteger months = BigInteger.Abs(Months);
            BigDecimal seconds = Seconds.Sign < 0 ? -Seconds : Seconds;
            if (!(months / 12).IsZero) sb.Append(months / 12).Append('Y');
            if (!(months % 12).IsZero) sb.Append(months % 12).Append('M');
            BigInteger whole = seconds.Truncate();
            BigInteger days = whole / 86400;
            int rest = (int)(whole % 86400);
            int hours = rest / 3600, minutes = rest / 60 % 60;
            BigDecimal s = new BigDecimal(rest % 60, 0) + (seconds - new BigDecimal(whole, 0));
            if (!days.IsZero) sb.Append(days).Append('D');
            if (hours != 0 || minutes != 0 || !s.IsZero)
            {
                sb.Append('T');
                if (hours != 0) sb.Append(hours).Append('H');
                if (minutes != 0) sb.Append(minutes).Append('M');
                if (!s.IsZero) sb.Append(s.ToString()).Append('S');
            }
            if (sb.Length == start) sb.Append(Primitive == Primitive.YearMonthDuration ? "0M" : "T0S");
            return sb.ToString();
        }
    }

    /// <summary>Parses the lexical form (already trimmed); null when malformed for the type.</summary>
    public static DurationItem? Parse(string s, AtomicType type)
    {
        int i = 0;
        bool negative = s.Length > 0 && s[0] == '-';
        if (negative) i++;
        if (i >= s.Length || s[i] != 'P') return null;
        i++;
        BigInteger months = 0;
        BigDecimal seconds = BigDecimal.Zero;
        bool time = false, hasMonths = false, hasSeconds = false;
        // Units must come in this order, each at most once: Y M D, then after T: H M S.
        int last = -1;
        while (i < s.Length)
        {
            if (s[i] == 'T')
            {
                if (time || ++i == s.Length) return null;
                time = true;
                last = 2;
                continue;
            }
            int start = i;
            while (i < s.Length && (NumberFormat.IsDigit(s[i]) || s[i] == '.')) i++;
            if (i == start || i == s.Length || s[start] == '.' || s[i - 1] == '.') return null;
            string number = s.Substring(start, i - start);
            char unit = s[i++];
            if ((unit != 'S' && number.IndexOf('.') >= 0) || !BigDecimal.TryParse(number, out BigDecimal n)) return null;
            int rank = time
                ? unit switch { 'H' => 3, 'M' => 4, 'S' => 5, _ => -1 }
                : unit switch { 'Y' => 0, 'M' => 1, 'D' => 2, _ => -1 };
            if (rank <= last) return null;
            last = rank;
            if (rank < 2)
            {
                months += n.Truncate() * (rank == 0 ? 12 : 1);
                hasMonths = true;
            }
            else
            {
                seconds += n * new BigDecimal(rank switch { 2 => 86400, 3 => 3600, 4 => 60, _ => 1 }, 0);
                hasSeconds = true;
            }
        }
        if (!hasMonths && !hasSeconds) return null;
        if (type.Primitive == Primitive.YearMonthDuration && hasSeconds) return null;
        if (type.Primitive == Primitive.DayTimeDuration && hasMonths) return null;
        return new DurationItem(type, negative ? -months : months, negative ? -seconds : seconds);
    }
}
