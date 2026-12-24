using System.Numerics;

namespace EveryInvoice.Validation.XPath;

/// <summary>abs, ceiling, floor, round and round-half-to-even; the result keeps the type of the argument.</summary>
internal static class Rounding
{
    public static NumericItem Abs(NumericItem n) => n switch
    {
        IntegerItem i => i.Value.Sign < 0 ? IntegerItem.Of(-i.Value) : i.WithoutSubtype(),
        DecimalItem d => d.Value.Sign < 0 ? new DecimalItem(-d.Value) : d,
        FloatItem f => new FloatItem(Math.Abs(f.Value)),
        _ => new DoubleItem(Math.Abs(n.ToDouble())),
    };

    public static NumericItem Ceiling(NumericItem n) => n switch
    {
        IntegerItem i => i.WithoutSubtype(),
        DecimalItem d => new DecimalItem(new BigDecimal(d.Value.Ceiling(), 0)),
        FloatItem f => new FloatItem((float)Math.Ceiling(f.Value)),
        _ => new DoubleItem(Math.Ceiling(n.ToDouble())),
    };

    public static NumericItem Floor(NumericItem n) => n switch
    {
        IntegerItem i => i.WithoutSubtype(),
        DecimalItem d => new DecimalItem(new BigDecimal(d.Value.Floor(), 0)),
        FloatItem f => new FloatItem((float)Math.Floor(f.Value)),
        _ => new DoubleItem(Math.Floor(n.ToDouble())),
    };

    public static NumericItem Round(NumericItem n, int digits) => n switch
    {
        IntegerItem i => digits >= 0 ? i.WithoutSubtype() : IntegerItem.Of(new BigDecimal(i.Value, 0).Round(digits).Truncate()),
        DecimalItem d => new DecimalItem(d.Value.Round(digits)),
        FloatItem f => new FloatItem(digits == 0 ? (float)RoundDouble(f.Value) : (float)RoundDouble(f.Value, digits, false)),
        _ => new DoubleItem(digits == 0 ? RoundDouble(n.ToDouble()) : RoundDouble(n.ToDouble(), digits, false)),
    };

    public static NumericItem HalfToEven(NumericItem n, int digits) => n switch
    {
        IntegerItem i => digits >= 0 ? i.WithoutSubtype() : IntegerItem.Of(new BigDecimal(i.Value, 0).RoundHalfToEven(digits).Truncate()),
        DecimalItem d => new DecimalItem(d.Value.RoundHalfToEven(digits)),
        FloatItem f => new FloatItem((float)RoundDouble(f.Value, digits, true)),
        _ => new DoubleItem(RoundDouble(n.ToDouble(), digits, true)),
    };

    /// <summary>Rounds to an integer, halves towards positive infinity; keeps NaN, the infinities and -0.</summary>
    public static double RoundDouble(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d) || d == 0) return d;
        double floor = Math.Floor(d);
        // The subtraction is exact, which d + 0.5 would not be.
        double r = d - floor >= 0.5 ? floor + 1 : floor;
        return r == 0 && d < 0 ? -0.0 : r;
    }

    private static double RoundDouble(double d, int digits, bool halfToEven)
    {
        if (double.IsNaN(d) || double.IsInfinity(d) || d == 0) return d;
        BigDecimal exact = BigDecimal.FromDouble(d);
        double r = (halfToEven ? exact.RoundHalfToEven(digits) : exact.Round(digits)).ToDouble();
        return r == 0 && d < 0 ? -0.0 : r;
    }
}
