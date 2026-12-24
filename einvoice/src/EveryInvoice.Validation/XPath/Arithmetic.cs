using System.Numerics;

namespace EveryInvoice.Validation.XPath;

internal enum ArithmeticOp : byte { Add, Subtract, Multiply, Divide, IntegerDivide, Modulo }

internal static class Arithmetic
{
    public static AtomicValue Compute(AtomicValue a, AtomicValue b, ArithmeticOp op, Env env)
    {
        if (a.Primitive == Primitive.Untyped) a = Casting.Cast(a, AtomicType.Double);
        if (b.Primitive == Primitive.Untyped) b = Casting.Cast(b, AtomicType.Double);
        if (a is NumericItem na && b is NumericItem nb) return Numbers(na, nb, op);
        return Dates(a, b, op, env) ??
               throw new XPathException("XPTY0004", "The operator " + Symbol(op) + " is not defined for " + a.Type + " and " + b.Type + ".");
    }

    private static string Symbol(ArithmeticOp op) => op switch
    {
        ArithmeticOp.Add => "+",
        ArithmeticOp.Subtract => "-",
        ArithmeticOp.Multiply => "*",
        ArithmeticOp.Divide => "div",
        ArithmeticOp.IntegerDivide => "idiv",
        _ => "mod",
    };

    private static XPathException DivisionByZero() => new("FOAR0001", "Division by zero.");

    private static NumericItem Numbers(NumericItem a, NumericItem b, ArithmeticOp op)
    {
        if (a is DoubleItem || b is DoubleItem) return Doubles(a.ToDouble(), b.ToDouble(), op, single: false);
        if (a is FloatItem || b is FloatItem) return Doubles((float)a.ToDouble(), (float)b.ToDouble(), op, single: true);
        if (a is IntegerItem ia && b is IntegerItem ib)
        {
            BigInteger x = ia.Value, y = ib.Value;
            switch (op)
            {
                case ArithmeticOp.Add: return IntegerItem.Of(x + y);
                case ArithmeticOp.Subtract: return IntegerItem.Of(x - y);
                case ArithmeticOp.Multiply: return IntegerItem.Of(x * y);
            }
            if (y.IsZero) throw DivisionByZero();
            if (op == ArithmeticOp.Divide)
            {
                // Saxon has a fast path here that keeps an even quotient an xs:integer and rounds the others differently.
                bool small = x.Sign >= 0 && y.Sign > 0 && x <= int.MaxValue && y <= int.MaxValue;
                if (small && (x % y).IsZero) return IntegerItem.Of(x / y);
                return new DecimalItem(BigDecimal.Divide(new BigDecimal(x, 0), new BigDecimal(y, 0), small, small));
            }
            return op == ArithmeticOp.IntegerDivide ? IntegerItem.Of(BigInteger.Divide(x, y)) : IntegerItem.Of(BigInteger.Remainder(x, y));
        }
        if (op == ArithmeticOp.Divide) return DivideDecimals(a, b);
        BigDecimal p = a.ToBigDecimal(), q = b.ToBigDecimal();
        switch (op)
        {
            case ArithmeticOp.Add: return new DecimalItem(p + q);
            case ArithmeticOp.Subtract: return new DecimalItem(p - q);
            case ArithmeticOp.Multiply: return new DecimalItem(p * q);
        }
        if (q.IsZero) throw DivisionByZero();
        return op switch
        {
            ArithmeticOp.IntegerDivide => IntegerItem.Of(BigDecimal.IntegerDivide(p, q)),
            _ => new DecimalItem(BigDecimal.Remainder(p, q)),
        };
    }

    public static NumericItem DivideDecimals(NumericItem a, NumericItem b)
    {
        BigDecimal p = a.ToBigDecimal(), q = b.ToBigDecimal();
        if (q.IsZero) throw DivisionByZero();
        return new DecimalItem(BigDecimal.Divide(p, q, a is IntegerItem, b is IntegerItem));
    }

    private static NumericItem Doubles(double x, double y, ArithmeticOp op, bool single)
    {
        double r;
        switch (op)
        {
            case ArithmeticOp.Add: r = x + y; break;
            case ArithmeticOp.Subtract: r = x - y; break;
            case ArithmeticOp.Multiply: r = x * y; break;
            case ArithmeticOp.Divide: r = x / y; break;
            case ArithmeticOp.Modulo: r = x % y; break;
            default:
                if (y == 0) throw DivisionByZero();
                if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x))
                    throw new XPathException("FOAR0002", "idiv has no integer result for " + NumberFormat.ToXPathString(x) + " and " + NumberFormat.ToXPathString(y) + ".");
                return IntegerItem.Of(BigDecimal.IntegerFromDouble(single ? (float)x / (float)y : x / y));
        }
        return single ? new FloatItem((float)r) : new DoubleItem(r);
    }

    public static NumericItem Negate(NumericItem n) => n switch
    {
        IntegerItem i => IntegerItem.Of(-i.Value),
        DecimalItem d => new DecimalItem(-d.Value),
        FloatItem f => new FloatItem(-f.Value),
        _ => new DoubleItem(-n.ToDouble()),
    };

    private static AtomicValue? Dates(AtomicValue a, AtomicValue b, ArithmeticOp op, Env env)
    {
        switch (op)
        {
            case ArithmeticOp.Add:
                if (a is DurationItem && b is DateTimeItem) return Dates(b, a, op, env);
                if (a is DateTimeItem d1 && b is DurationItem u1) return AddDuration(d1, u1, 1);
                if (a is DurationItem x1 && b is DurationItem y1 && SameOrdered(x1, y1)) return new DurationItem(x1.Type, x1.Months + y1.Months, x1.Seconds + y1.Seconds);
                return null;
            case ArithmeticOp.Subtract:
                if (a is DateTimeItem d2 && b is DurationItem u2) return AddDuration(d2, u2, -1);
                if (a is DurationItem x2 && b is DurationItem y2 && SameOrdered(x2, y2)) return new DurationItem(x2.Type, x2.Months - y2.Months, x2.Seconds - y2.Seconds);
                if (a is DateTimeItem p && b is DateTimeItem q && p.Primitive == q.Primitive && p.Primitive < Primitive.GYear)
                {
                    long seconds = p.ToSeconds(env.ImplicitTimezone) - q.ToSeconds(env.ImplicitTimezone);
                    return DurationItem.OfSeconds(new BigDecimal(seconds, 0) + new BigDecimal((long)p.Nanosecond - q.Nanosecond, 9));
                }
                return null;
            case ArithmeticOp.Multiply:
                if (a is NumericItem && b is DurationItem) return Dates(b, a, op, env);
                return a is DurationItem m && b is NumericItem f && m.Primitive != Primitive.Duration ? Scale(m, f, false) : null;
            case ArithmeticOp.Divide:
                if (a is not DurationItem n || n.Primitive == Primitive.Duration) return null;
                if (b is NumericItem g) return Scale(n, g, true);
                if (b is not DurationItem o || !SameOrdered(n, o)) return null;
                BigDecimal top = n.Primitive == Primitive.YearMonthDuration ? new BigDecimal(n.Months, 0) : n.Seconds;
                BigDecimal bottom = o.Primitive == Primitive.YearMonthDuration ? new BigDecimal(o.Months, 0) : o.Seconds;
                if (bottom.IsZero) throw DivisionByZero();
                return new DecimalItem(BigDecimal.Divide(top, bottom));
            default:
                return null;
        }
    }

    private static bool SameOrdered(DurationItem a, DurationItem b) => a.Primitive == b.Primitive && a.Primitive != Primitive.Duration;

    private static AtomicValue? AddDuration(DateTimeItem d, DurationItem u, int sign)
    {
        if (u.Primitive == Primitive.Duration || d.Primitive >= Primitive.GYear) return null;
        if (u.Primitive == Primitive.YearMonthDuration)
            return d.Primitive == Primitive.Time ? null : d.AddMonths(sign * u.Months);
        return d.AddSeconds(sign < 0 ? -u.Seconds : u.Seconds);
    }

    private static DurationItem Scale(DurationItem d, NumericItem factor, bool divide)
    {
        double f = factor.ToDouble();
        if (double.IsNaN(f)) throw new XPathException("FOCA0005", "A duration cannot be multiplied or divided by NaN.");
        if (divide && f == 0) throw new XPathException("FODT0002", "A duration cannot be divided by zero.");
        if (double.IsInfinity(f))
        {
            if (!divide) throw new XPathException("FODT0002", "A duration cannot be multiplied by infinity.");
            return new DurationItem(d.Type, 0, BigDecimal.Zero);
        }
        BigDecimal value = d.Primitive == Primitive.YearMonthDuration ? new BigDecimal(d.Months, 0) : d.Seconds;
        // Saxon multiplies by the double 1/n and keeps nanoseconds, so a third of 26 hours is short of 8:40 by one.
        BigDecimal result = value * BigDecimal.ShortestFromDouble(divide ? 1 / f : f);
        return d.Primitive == Primitive.YearMonthDuration
            ? DurationItem.OfMonths(result.Round(0).Truncate())
            : DurationItem.OfSeconds(result.TruncateToNanos());
    }
}
