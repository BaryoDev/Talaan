using System.Globalization;
using System.Numerics;
using System.Text;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

internal abstract class AtomicValue : Item
{
    public readonly AtomicType Type;

    protected AtomicValue(AtomicType type) => Type = type;

    public Primitive Primitive => Type.Primitive;

    /// <summary>The same value under a type derived from its own, for example xs:int from xs:integer.</summary>
    public virtual AtomicValue WithType(AtomicType type) => this;

    public override string ToString() => Type + "(" + StringValue + ")";
}

/// <summary>xs:string and its derived types, xs:untypedAtomic and xs:anyURI.</summary>
internal sealed class StringItem : AtomicValue
{
    public static readonly StringItem EmptyString = new("");

    public readonly string Value;

    public StringItem(string value) : base(AtomicType.String) => Value = value;
    public StringItem(string value, AtomicType type) : base(type) => Value = value;

    public static StringItem Untyped(string value) => new(value, AtomicType.Untyped);

    public override string StringValue => Value;
    public override AtomicValue WithType(AtomicType type) => new StringItem(Value, type);
}

internal sealed class BooleanItem : AtomicValue
{
    public static readonly BooleanItem True = new(true);
    public static readonly BooleanItem False = new(false);

    public readonly bool Value;

    private BooleanItem(bool value) : base(AtomicType.Boolean) => Value = value;

    public static BooleanItem Of(bool value) => value ? True : False;

    public override string StringValue => Value ? "true" : "false";
}

internal abstract class NumericItem : AtomicValue
{
    protected NumericItem(AtomicType type) : base(type) { }

    public abstract double ToDouble();
    /// <summary>The exact decimal value; fails for NaN and the infinities.</summary>
    public abstract BigDecimal ToBigDecimal();
    public abstract bool EffectiveBoolean { get; }
}

internal sealed class IntegerItem : NumericItem
{
    private static readonly IntegerItem[] s_small = MakeSmall();

    public readonly BigInteger Value;

    private IntegerItem(BigInteger value) : base(AtomicType.Integer) => Value = value;
    public IntegerItem(BigInteger value, AtomicType type) : base(type) => Value = value;

    private static IntegerItem[] MakeSmall()
    {
        var a = new IntegerItem[256];
        for (int i = 0; i < a.Length; i++) a[i] = new IntegerItem(i);
        return a;
    }

    public static IntegerItem Of(long value) => (ulong)value < 256 ? s_small[(int)value] : new IntegerItem(value);
    public static IntegerItem Of(BigInteger value) => new(value);

    public override string StringValue => Value.ToString(CultureInfo.InvariantCulture);
    public override double ToDouble() => new BigDecimal(Value, 0).ToDouble();
    public override BigDecimal ToBigDecimal() => new(Value, 0);
    public override bool EffectiveBoolean => !Value.IsZero;
    public override AtomicValue WithType(AtomicType type) => new IntegerItem(Value, type);

    /// <summary>Functions return plain xs:integer even when they got a subtype.</summary>
    public IntegerItem WithoutSubtype() => ReferenceEquals(Type, AtomicType.Integer) ? this : new IntegerItem(Value);
}

internal sealed class DecimalItem : NumericItem
{
    public readonly BigDecimal Value;

    public DecimalItem(BigDecimal value) : base(AtomicType.Decimal) => Value = value;

    public override string StringValue => Value.ToString();
    public override double ToDouble() => Value.ToDouble();
    public override BigDecimal ToBigDecimal() => Value;
    public override bool EffectiveBoolean => !Value.IsZero;
}

internal sealed class DoubleItem : NumericItem
{
    public static readonly DoubleItem NaN = new(double.NaN);

    public readonly double Value;

    public DoubleItem(double value) : base(AtomicType.Double) => Value = value;

    public override string StringValue => NumberFormat.ToXPathString(Value);
    public override double ToDouble() => Value;
    public override BigDecimal ToBigDecimal() => FiniteDecimal(Value);
    public override bool EffectiveBoolean => Value != 0 && !double.IsNaN(Value);

    public static BigDecimal FiniteDecimal(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
            throw new XPathException("FOCA0002", "Cannot convert " + NumberFormat.ToXPathString(d) + " to a decimal.");
        return BigDecimal.FromDouble(d);
    }
}

internal sealed class FloatItem : NumericItem
{
    public readonly float Value;

    public FloatItem(float value) : base(AtomicType.Float) => Value = value;

    public override string StringValue => NumberFormat.ToXPathString(Value);
    public override double ToDouble() => Value;
    public override BigDecimal ToBigDecimal() => DoubleItem.FiniteDecimal(Value);
    public override bool EffectiveBoolean => Value != 0 && !float.IsNaN(Value);
}

internal sealed class QNameItem : AtomicValue
{
    public readonly XName Name;
    public readonly string Prefix;

    public QNameItem(XName name, string prefix) : base(AtomicType.QName)
    {
        Name = name;
        Prefix = prefix;
    }

    public override string StringValue => Prefix.Length == 0 ? Name.Local : Prefix + ":" + Name.Local;
}

internal sealed class BinaryItem : AtomicValue
{
    public readonly byte[] Value;

    public BinaryItem(byte[] value, AtomicType type) : base(type) => Value = value;

    public override string StringValue
    {
        get
        {
            if (Primitive == Primitive.Base64Binary) return Convert.ToBase64String(Value);
            var sb = new StringBuilder(Value.Length * 2);
            foreach (byte b in Value) sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    public override AtomicValue WithType(AtomicType type) => new BinaryItem(Value, type);
}
