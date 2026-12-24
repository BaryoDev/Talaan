using System.Diagnostics.CodeAnalysis;

namespace EveryInvoice.Validation.XPath;

internal enum Primitive : byte
{
    AnyAtomic, Untyped, String, Boolean, Integer, Decimal, Double, Float, AnyUri, QName, Notation,
    Date, DateTime, Time, GYear, GYearMonth, GMonth, GMonthDay, GDay,
    Duration, YearMonthDuration, DayTimeDuration, HexBinary, Base64Binary,
}

/// <summary>A built-in atomic type. Integers count as their own primitive kind here because arithmetic on them
/// differs from decimals; <see cref="IsSubtypeOf"/> still knows that xs:integer is an xs:decimal.</summary>
internal sealed class AtomicType
{
    public readonly string Name;
    public readonly AtomicType? Base;
    public readonly Primitive Primitive;

    private static readonly Dictionary<string, AtomicType> s_byName = new();

    private AtomicType(string name, Primitive primitive, AtomicType? baseType)
    {
        Name = name;
        Primitive = primitive;
        Base = baseType;
        s_byName.Add(name, this);
    }

    public static readonly AtomicType AnyAtomic = new("anyAtomicType", Primitive.AnyAtomic, null);
    public static readonly AtomicType Untyped = new("untypedAtomic", Primitive.Untyped, AnyAtomic);
    public static readonly AtomicType String = new("string", Primitive.String, AnyAtomic);
    public static readonly AtomicType Boolean = new("boolean", Primitive.Boolean, AnyAtomic);
    public static readonly AtomicType Decimal = new("decimal", Primitive.Decimal, AnyAtomic);
    public static readonly AtomicType Integer = new("integer", Primitive.Integer, Decimal);
    public static readonly AtomicType Double = new("double", Primitive.Double, AnyAtomic);
    public static readonly AtomicType Float = new("float", Primitive.Float, AnyAtomic);
    public static readonly AtomicType AnyUri = new("anyURI", Primitive.AnyUri, AnyAtomic);
    public static readonly AtomicType QName = new("QName", Primitive.QName, AnyAtomic);
    public static readonly AtomicType Notation = new("NOTATION", Primitive.Notation, AnyAtomic);
    public static readonly AtomicType Date = new("date", Primitive.Date, AnyAtomic);
    public static readonly AtomicType DateTime = new("dateTime", Primitive.DateTime, AnyAtomic);
    public static readonly AtomicType DateTimeStamp = new("dateTimeStamp", Primitive.DateTime, DateTime);
    public static readonly AtomicType Time = new("time", Primitive.Time, AnyAtomic);
    public static readonly AtomicType GYear = new("gYear", Primitive.GYear, AnyAtomic);
    public static readonly AtomicType GYearMonth = new("gYearMonth", Primitive.GYearMonth, AnyAtomic);
    public static readonly AtomicType GMonth = new("gMonth", Primitive.GMonth, AnyAtomic);
    public static readonly AtomicType GMonthDay = new("gMonthDay", Primitive.GMonthDay, AnyAtomic);
    public static readonly AtomicType GDay = new("gDay", Primitive.GDay, AnyAtomic);
    public static readonly AtomicType Duration = new("duration", Primitive.Duration, AnyAtomic);
    public static readonly AtomicType YearMonthDuration = new("yearMonthDuration", Primitive.YearMonthDuration, Duration);
    public static readonly AtomicType DayTimeDuration = new("dayTimeDuration", Primitive.DayTimeDuration, Duration);
    public static readonly AtomicType HexBinary = new("hexBinary", Primitive.HexBinary, AnyAtomic);
    public static readonly AtomicType Base64Binary = new("base64Binary", Primitive.Base64Binary, AnyAtomic);

    public static readonly AtomicType NormalizedString = new("normalizedString", Primitive.String, String);
    public static readonly AtomicType Token = new("token", Primitive.String, NormalizedString);
    public static readonly AtomicType Language = new("language", Primitive.String, Token);
    public static readonly AtomicType NmToken = new("NMTOKEN", Primitive.String, Token);
    public static readonly AtomicType NameType = new("Name", Primitive.String, Token);
    public static readonly AtomicType NCName = new("NCName", Primitive.String, NameType);
    public static readonly AtomicType Id = new("ID", Primitive.String, NCName);
    public static readonly AtomicType IdRef = new("IDREF", Primitive.String, NCName);
    public static readonly AtomicType Entity = new("ENTITY", Primitive.String, NCName);

    public static readonly AtomicType NonPositiveInteger = new("nonPositiveInteger", Primitive.Integer, Integer);
    public static readonly AtomicType NegativeInteger = new("negativeInteger", Primitive.Integer, NonPositiveInteger);
    public static readonly AtomicType Long = new("long", Primitive.Integer, Integer);
    public static readonly AtomicType Int = new("int", Primitive.Integer, Long);
    public static readonly AtomicType Short = new("short", Primitive.Integer, Int);
    public static readonly AtomicType Byte = new("byte", Primitive.Integer, Short);
    public static readonly AtomicType NonNegativeInteger = new("nonNegativeInteger", Primitive.Integer, Integer);
    public static readonly AtomicType PositiveInteger = new("positiveInteger", Primitive.Integer, NonNegativeInteger);
    public static readonly AtomicType UnsignedLong = new("unsignedLong", Primitive.Integer, NonNegativeInteger);
    public static readonly AtomicType UnsignedInt = new("unsignedInt", Primitive.Integer, UnsignedLong);
    public static readonly AtomicType UnsignedShort = new("unsignedShort", Primitive.Integer, UnsignedInt);
    public static readonly AtomicType UnsignedByte = new("unsignedByte", Primitive.Integer, UnsignedShort);

    public static bool TryGet(string localName, [NotNullWhen(true)] out AtomicType? type) => s_byName.TryGetValue(localName, out type);

    public bool IsSubtypeOf(AtomicType other)
    {
        for (AtomicType? t = this; t is not null; t = t.Base)
            if (ReferenceEquals(t, other)) return true;
        return false;
    }

    public bool IsNumeric => Primitive is Primitive.Integer or Primitive.Decimal or Primitive.Double or Primitive.Float;

    public StaticNumber StaticNumber => Primitive switch
    {
        Primitive.Integer => StaticNumber.Integer,
        Primitive.Decimal => StaticNumber.Decimal,
        _ => StaticNumber.Unknown,
    };

    public override string ToString() => "xs:" + Name;
}
