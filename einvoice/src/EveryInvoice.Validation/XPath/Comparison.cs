using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

internal enum CompareOp : byte { Eq, Ne, Lt, Le, Gt, Ge }

internal static class Comparison
{
    private const int Unordered = 2;
    private const int MaxShortInteger = 16;

    private static bool Holds(int order, CompareOp op) => op switch
    {
        CompareOp.Eq => order == 0,
        CompareOp.Ne => order != 0,
        CompareOp.Lt => order < 0,
        CompareOp.Le => order <= 0,
        CompareOp.Gt => order == 1,
        _ => order is 0 or 1,
    };

    public static CompareOp Swap(CompareOp op) => op switch
    {
        CompareOp.Lt => CompareOp.Gt,
        CompareOp.Le => CompareOp.Ge,
        CompareOp.Gt => CompareOp.Lt,
        CompareOp.Ge => CompareOp.Le,
        _ => op,
    };

    /// <summary>One pair of a general comparison. Nodes stand for their untyped value without being atomized.
    /// manyA and manyB say whether the sides have several items.</summary>
    public static bool General(Item a, Item b, CompareOp op, Env env, bool manyA, bool manyB)
    {
        bool untypedA = IsUntyped(a), untypedB = IsUntyped(b);
        if (untypedA && untypedB) return CompareStrings(a.StringValue, b.StringValue, op);
        if (untypedA) return AgainstTyped(a.StringValue, Atom(b), Swap(op), env, manyB);
        if (untypedB) return AgainstTyped(b.StringValue, Atom(a), op, env, manyA);
        return Value(Atom(a), Atom(b), op, env);
    }

    // typed op untyped
    private static bool AgainstTyped(string untyped, AtomicValue typed, CompareOp op, Env env, bool many)
    {
        switch (typed.Primitive)
        {
            case Primitive.String:
            case Primitive.AnyUri:
                return CompareStrings(typed.StringValue, untyped, op);
            case Primitive.Integer:
            case Primitive.Decimal:
            case Primitive.Double:
            case Primitive.Float:
                if (double.IsNaN(((NumericItem)typed).ToDouble())) return op == CompareOp.Ne;
                if (!NumberFormat.TryParseXPathDouble(Casting.Trim(untyped), out double d))
                    throw new XPathException("FORG0001", "Cannot convert the string \"" + Casting.Shorten(untyped) + "\" to xs:double.");
                return AgainstUntyped((NumericItem)typed, untyped, d, op, many);
            default:
                AtomicType target = typed.Primitive is Primitive.DayTimeDuration or Primitive.YearMonthDuration ? typed.Type : PrimitiveOf(typed.Type);
                return Value(typed, Casting.Cast(StringItem.Untyped(untyped), target), op, env);
        }
    }

    private static AtomicType PrimitiveOf(AtomicType t)
    {
        while (t.Base is { } b && !ReferenceEquals(b, AtomicType.AnyAtomic)) t = b;
        return t;
    }

    private static bool IsUntyped(Item i) => i is XdmNode n
        ? n.Kind is not (NodeKind.Comment or NodeKind.ProcessingInstruction or NodeKind.Namespace)
        : ((AtomicValue)i).Primitive == Primitive.Untyped;

    private static AtomicValue Atom(Item i) => i as AtomicValue ?? new StringItem(i.StringValue);

    /// <summary>A value comparison; untyped operands count as strings.</summary>
    public static bool Value(AtomicValue a, AtomicValue b, CompareOp op, Env env)
    {
        if (a is StringItem sa && b is StringItem sb) return CompareStrings(sa.Value, sb.Value, op);
        if (a is NumericItem na && b is NumericItem nb) return Holds(CompareNumbers(na, nb), op);
        if (a is BooleanItem ba && b is BooleanItem bb) return Holds(ba.Value.CompareTo(bb.Value), op);
        if (a is DateTimeItem da && b is DateTimeItem db && da.Primitive == db.Primitive)
        {
            if (da.Primitive >= Primitive.GYear && op is not (CompareOp.Eq or CompareOp.Ne)) throw Incomparable(a, b);
            return Holds(da.CompareInstant(db, env.ImplicitTimezone), op);
        }
        if (a is DurationItem ua && b is DurationItem ub)
        {
            if (op is CompareOp.Eq or CompareOp.Ne) return (ua.Months == ub.Months && ua.Seconds.Equals(ub.Seconds)) == (op == CompareOp.Eq);
            if (ua.Primitive != ub.Primitive || ua.Primitive == Primitive.Duration) throw Incomparable(a, b);
            return Holds(ua.Primitive == Primitive.YearMonthDuration ? ua.Months.CompareTo(ub.Months) : ua.Seconds.CompareTo(ub.Seconds), op);
        }
        if (a is QNameItem qa && b is QNameItem qb && op is (CompareOp.Eq or CompareOp.Ne))
            return qa.Name.Matches(qb.Name) == (op == CompareOp.Eq);
        if (a is BinaryItem xa && b is BinaryItem xb && xa.Primitive == xb.Primitive) return Holds(CompareBytes(xa.Value, xb.Value), op);
        throw Incomparable(a, b);
    }

    private static XPathException Incomparable(AtomicValue a, AtomicValue b) =>
        new("XPTY0004", "Cannot compare " + a.Type + " to " + b.Type + ".");

    private static int CompareBytes(byte[] a, byte[] b)
    {
        for (int i = 0; i < a.Length && i < b.Length; i++)
            if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
        return a.Length.CompareTo(b.Length);
    }

    private static bool CompareStrings(string a, string b, CompareOp op) => op switch
    {
        CompareOp.Eq => a == b,
        CompareOp.Ne => a != b,
        _ => Holds(Math.Sign(CompareCodepoints(a, b)), op),
    };

    /// <summary>Codepoint order; differs from UTF-16 order when surrogates meet characters above U+D7FF.</summary>
    public static int CompareCodepoints(string a, string b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            char x = a[i], y = b[i];
            if (x == y) continue;
            bool sx = char.IsSurrogate(x), sy = char.IsSurrogate(y);
            if (sx != sy) return sx ? 1 : -1;
            return x < y ? -1 : 1;
        }
        return a.Length.CompareTo(b.Length);
    }

    private static int CompareDoubles(double a, double b) =>
        a < b ? -1 : a > b ? 1 : a == b ? 0 : Unordered;

    // Follows Saxon, whose verdicts are the reference, and not the letter of XPath: with untyped text on one side -0 is
    // below 0 and the text "NaN" above any single number (but not above one of several: Saxon then compares extremes). Only short whole numbers against an xs:integer compare as integers.
    private static bool AgainstUntyped(NumericItem typed, string text, double value, CompareOp op, bool many)
    {
        double number = typed.ToDouble();
        if (double.IsNaN(value)) return many ? op == CompareOp.Ne : Holds(-1, op);
        int order = CompareDoubles(number, value);
        if (order == 0 && number == 0 && !(typed is IntegerItem && IsShortInteger(Casting.Trim(text)))) order = (1 / number).CompareTo(1 / value);
        return Holds(order, op);
    }

    private static bool IsShortInteger(string s)
    {
        if (s.Length > MaxShortInteger) return false;
        for (int i = s[0] == '-' ? 1 : 0; i < s.Length; i++)
            if (s[i] is < '0' or > '9') return false;
        return true;
    }

    public static int CompareNumbers(NumericItem a, NumericItem b)
    {
        if (a is IntegerItem ia && b is IntegerItem ib) return Math.Sign(ia.Value.CompareTo(ib.Value));
        if (a is DoubleItem || b is DoubleItem) return CompareDoubles(a.ToDouble(), b.ToDouble());
        if (a is FloatItem || b is FloatItem) return CompareDoubles((float)a.ToDouble(), (float)b.ToDouble());
        return Math.Sign(a.ToBigDecimal().CompareTo(b.ToBigDecimal()));
    }

    /// <summary>Equality as fn:distinct-values and fn:index-of see it: values of unrelated types differ, NaN equals NaN.</summary>
    public static bool SameValue(AtomicValue a, AtomicValue b, Env env, bool nanEqual)
    {
        if (a is NumericItem na && b is NumericItem nb)
            return CompareNumbers(na, nb) == 0 || (nanEqual && double.IsNaN(na.ToDouble()) && double.IsNaN(nb.ToDouble()));
        if (a is StringItem && b is StringItem) return a.StringValue == b.StringValue;
        if (a.GetType() != b.GetType()) return false;
        if (a is DateTimeItem or BinaryItem && a.Primitive != b.Primitive) return false;
        return Value(a, b, CompareOp.Eq, env);
    }
}
