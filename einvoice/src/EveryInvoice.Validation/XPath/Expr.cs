using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>What is known about a value before it is computed.</summary>
internal enum ValueKind : byte { Unknown, Nodes, Boolean, Numeric, OtherAtomic }

/// <summary>What is known about the numbers in a value before it is computed. A Decimal may still turn out to be an
/// xs:integer, but Saxon then divides and casts it as a decimal.</summary>
internal enum StaticNumber : byte { Unknown, None, Integer, Decimal }

/// <summary>A compiled expression. Instances are immutable and shared between threads.</summary>
internal abstract class Expr
{
    public virtual ValueKind Kind => ValueKind.Unknown;
    public virtual StaticNumber Number => StaticNumber.Unknown;

    /// <summary>Whether it is known before evaluation that the value has at most one item.</summary>
    public virtual bool AtMostOne => Kind == ValueKind.Boolean;

    /// <summary>Adds the items to the list one by one, so that those before an error are there when it is raised.</summary>
    public virtual void Collect(Context c, List<Item> into) => AddTo(into, Eval(c));

    protected static void AddTo(List<Item> into, XdmValue v)
    {
        for (int i = 0, n = v.Count; i < n; i++) into.Add(v[i]);
    }

    /// <summary>The items before the first error, and that error if there is one.</summary>
    protected static List<Item> UpToError(Expr e, Context c, out XPathException? error)
    {
        var items = new List<Item>();
        var state = new Context.State(c);
        error = null;
        try
        {
            e.Collect(c, items);
        }
        catch (XPathException x) when (!x.IsLimit)
        {
            c.Restore(state);
            c.Env.SpendOnError();
            error = x;
        }
        return items;
    }

    /// <summary>Whether this is arithmetic on literals only.</summary>
    public virtual bool IsConstant => false;

    protected static StaticNumber Either(StaticNumber a, StaticNumber b) =>
        a == StaticNumber.Unknown || b == StaticNumber.Unknown ? StaticNumber.Unknown : a > b ? a : b;

    public abstract XdmValue Eval(Context c);

    /// <summary>The effective boolean value.</summary>
    public virtual bool Test(Context c) => EffectiveBoolean(Eval(c));

    /// <summary>Whether the value has at least one item.</summary>
    public virtual bool Exists(Context c) => Eval(c).Count != 0;

    /// <summary>The value as an argument of type xs:string?; null for the empty sequence.</summary>
    public virtual string? EvalString(Context c)
    {
        XdmValue v = Eval(c);
        switch (v.Count)
        {
            case 0: return null;
            case 1: return ToStringArgument(v[0]);
            default: throw TooMany();
        }
    }

    /// <summary>The value atomized, at most one item.</summary>
    public AtomicValue? EvalAtomic(Context c)
    {
        XdmValue v = Eval(c);
        switch (v.Count)
        {
            case 0: return null;
            case 1: return Atomize(v[0]);
            default: throw TooMany();
        }
    }

    protected static string ToStringArgument(Item item)
    {
        if (item is XdmNode n) return n.StringValue;
        var a = (AtomicValue)item;
        return a is StringItem s ? s.Value : throw new XPathException("XPTY0004", "Expected xs:string, found " + a.Type + ".");
    }

    protected static XPathException TooMany() =>
        new("XPTY0004", "A sequence of more than one item is not allowed here.");

    public static AtomicValue Atomize(Item item)
    {
        if (item is AtomicValue a) return a;
        var n = (XdmNode)item;
        return n.Kind is NodeKind.Comment or NodeKind.ProcessingInstruction or NodeKind.Namespace
            ? new StringItem(n.StringValue)
            : StringItem.Untyped(n.StringValue);
    }

    public static XdmValue Atomize(XdmValue value)
    {
        int n = value.Count;
        if (n == 0) return value;
        if (n == 1) return Atomize(value[0]);
        var result = new SequenceBuilder();
        for (int i = 0; i < n; i++) result.Add(Atomize(value[i]));
        return result.ToValue();
    }

    public static bool EffectiveBoolean(XdmValue v)
    {
        int n = v.Count;
        if (n == 0) return false;
        Item first = v[0];
        if (first is XdmNode) return true;
        if (n == 1)
        {
            switch (first)
            {
                case BooleanItem b: return b.Value;
                case StringItem s: return s.Value.Length != 0;
                case NumericItem d: return d.EffectiveBoolean;
            }
        }
        throw new XPathException("FORG0006", "The effective boolean value is not defined for " +
            (n > 1 ? "a sequence of several items." : "a value of type " + ((AtomicValue)first).Type + "."));
    }
}

internal sealed class Literal : Expr
{
    public readonly XdmValue Value;

    public Literal(XdmValue value) => Value = value;

    public override bool IsConstant => true;
    public override bool AtMostOne => Value.Count <= 1;

    public override ValueKind Kind => Value switch
    {
        BooleanItem => ValueKind.Boolean,
        NumericItem => ValueKind.Numeric,
        AtomicValue => ValueKind.OtherAtomic,
        _ => ValueKind.Unknown,
    };

    public override XdmValue Eval(Context c) => Value;

    public override StaticNumber Number => Value switch
    {
        IntegerItem => StaticNumber.Integer,
        DecimalItem => StaticNumber.Decimal,
        { Count: 0 } => StaticNumber.None,
        _ => StaticNumber.Unknown,
    };
}

internal sealed class ContextItemExpr : Expr
{
    public override bool AtMostOne => true;
    public override XdmValue Eval(Context c) => c.Item ?? throw NoFocus();

    public override string? EvalString(Context c) => ToStringArgument(c.Item ?? throw NoFocus());

    public static XPathException NoFocus() => new("XPDY0002", "There is no context item.");
}

/// <summary>The leading "/": the root of the tree that holds the context node.</summary>
internal sealed class RootExpr : Expr
{
    public override bool AtMostOne => true;
    public override ValueKind Kind => ValueKind.Nodes;

    public override XdmValue Eval(Context c)
    {
        Item item = c.Item ?? throw ContextItemExpr.NoFocus();
        if (item is not XdmNode n) throw new XPathException("XPTY0020", "The context item is not a node.");
        XdmNode root = n.Root;
        return root.Kind == NodeKind.Document ? root : throw new XPathException("XPDY0050", "The tree does not start with a document node.");
    }
}

internal sealed class LocalVariable : Expr
{
    private readonly int _slot;

    public LocalVariable(int slot, StaticNumber number, bool atMostOne)
    {
        AtMostOne = atMostOne;
        _slot = slot;
        Number = number;
    }

    public override StaticNumber Number { get; }
    public override bool AtMostOne { get; }

    public override XdmValue Eval(Context c)
    {
        XdmValue v = c.Slots[_slot]!;
        return v is LazyValue lazy ? lazy.Force() : v;
    }
}

/// <summary>A variable declared outside all functions and rules.</summary>
internal sealed class GlobalDeclaration
{
    public readonly int Index;
    public readonly string Name;
    public Expr? Value;
    public int SlotCount;

    public GlobalDeclaration(int index, string name)
    {
        Index = index;
        Name = name;
    }
}

internal sealed class GlobalVariable : Expr
{
    private readonly GlobalDeclaration _declaration;

    public GlobalVariable(GlobalDeclaration declaration) => _declaration = declaration;

    public override StaticNumber Number => _declaration.Value?.Number ?? StaticNumber.Unknown;
    public override bool AtMostOne => _declaration.Value?.AtMostOne ?? false;

    public override XdmValue Eval(Context c)
    {
        XdmValue?[] globals = c.Env.Globals;
        XdmValue? v = globals[_declaration.Index];
        if (v is null)
        {
            var context = new Context(c.Env, c.Env.Root, new XdmValue?[_declaration.SlotCount]);
            globals[_declaration.Index] = v = new LazyValue(_declaration.Value!, context);
        }
        return v is LazyValue lazy ? lazy.Force() : v;
    }
}

/// <summary>Comma: concatenates sequences.</summary>
internal sealed class SequenceExpr : Expr
{
    private readonly Expr[] _items;

    public SequenceExpr(Expr[] items) => _items = items;

    public override StaticNumber Number
    {
        get
        {
            var number = StaticNumber.None;
            foreach (Expr e in _items) number = Either(number, e.Number);
            return number;
        }
    }

    public override XdmValue Eval(Context c)
    {
        var result = new SequenceBuilder();
        foreach (Expr e in _items) result.AddRange(e.Eval(c));
        return result.ToValue();
    }

    public override void Collect(Context c, List<Item> into)
    {
        foreach (Expr e in _items) e.Collect(c, into);
    }

    public override bool Exists(Context c)
    {
        foreach (Expr e in _items)
            if (e.Exists(c)) return true;
        return false;
    }
}

/// <summary>Base of "and" and "or". As in Saxon an error in one operand does not count when another operand decides.</summary>
internal abstract class LogicalExpr : Expr
{
    /// <summary>Whether some operand has the value that settles the result.</summary>
    protected static bool Decide(Expr[] operands, bool deciding, Context c)
    {
        XPathException? error = null;
        var state = new Context.State(c);
        foreach (Expr e in operands)
        {
            try
            {
                if (e.Test(c) == deciding) return true;
            }
            catch (XPathException x) when (!x.IsLimit)
            {
                error = x;
                c.Restore(state);
                c.Env.SpendOnError();
            }
        }
        return error is null ? false : throw error;
    }
}

internal sealed class AndExpr : LogicalExpr
{
    private readonly Expr[] _operands;

    public AndExpr(Expr[] operands) => _operands = operands;

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(Test(c));

    public override bool Test(Context c) => !Decide(_operands, false, c);
}

internal sealed class OrExpr : LogicalExpr
{
    private readonly Expr[] _operands;

    public OrExpr(Expr[] operands) => _operands = operands;

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(Test(c));

    public override bool Test(Context c) => Decide(_operands, true, c);
}

internal sealed class IfExpr : Expr
{
    private readonly Expr _condition, _then, _else;

    public IfExpr(Expr condition, Expr then, Expr otherwise)
    {
        _condition = condition;
        _then = then;
        _else = otherwise;
    }

    public override ValueKind Kind => _then.Kind == _else.Kind ? _then.Kind : ValueKind.Unknown;
    public override StaticNumber Number => Either(_then.Number, _else.Number);
    public override bool AtMostOne => _then.AtMostOne && _else.AtMostOne;
    public override XdmValue Eval(Context c) => (_condition.Test(c) ? _then : _else).Eval(c);
    public override bool Test(Context c) => (_condition.Test(c) ? _then : _else).Test(c);
    public override bool Exists(Context c) => (_condition.Test(c) ? _then : _else).Exists(c);
}

internal sealed class GeneralComparison : Expr
{
    private readonly Expr _left, _right;
    private readonly CompareOp _op;
    private readonly bool _rightFirst, _stopsAtMatch;

    public GeneralComparison(Expr left, Expr right, CompareOp op)
    {
        _rightFirst = right.AtMostOne && !left.AtMostOne;
        // To put two lists in order Saxon compares their extremes, for which it reads both to the end.
        _stopsAtMatch = op is CompareOp.Eq or CompareOp.Ne || left.AtMostOne || right.AtMostOne;
        _left = left;
        _right = right;
        _op = op;
    }

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(Test(c));

    public override bool Test(Context c)
    {
        var state = new Context.State(c);
        XdmValue left, right;
        try
        {
            if (_rightFirst)
            {
                right = _right.Eval(c);
                if (right.Count == 0) return false;
                left = _left.Eval(c);
            }
            else
            {
                left = _left.Eval(c);
                if (left.Count == 0) return false;
                right = _right.Eval(c);
            }
        }
        catch (XPathException e) when (!e.IsLimit && _stopsAtMatch)
        {
            c.Restore(state);
            c.Env.SpendOnError();
            return TestUpToError(c);
        }
        int n = left.Count, m = right.Count;
        if (n > 1 || m > 1) c.Env.Spend(n + m);
        for (int i = 0; i < n; i++)
        {
            Item a = left[i];
            if (i != 0) c.Env.Spend(m);
            for (int j = 0; j < m; j++)
                if (Comparison.General(a, right[j], _op, c.Env, n > 1, m > 1)) return true;
        }
        return false;
    }

    // Saxon reads both sides item by item, beginning with the side that has one item, and stops at the first match. So
    // an error counts only when the comparison gets that far.
    private bool TestUpToError(Context c)
    {
        XPathException? leftError, rightError;
        List<Item> left, right;
        if (_rightFirst)
        {
            right = UpToError(_right, c, out rightError);
            if (right.Count == 0) return rightError is null ? false : throw rightError;
            left = UpToError(_left, c, out leftError);
        }
        else
        {
            left = UpToError(_left, c, out leftError);
            if (left.Count == 0) return leftError is null ? false : throw leftError;
            right = UpToError(_right, c, out rightError);
        }
        foreach (Item a in left)
        {
            c.Env.Spend(right.Count);
            foreach (Item b in right)
                if (Comparison.General(a, b, _op, c.Env, left.Count > 1, right.Count > 1)) return true;
            if (rightError is not null) throw rightError;
        }
        return leftError is null ? false : throw leftError;
    }
}

internal sealed class ValueComparison : Expr
{
    private readonly Expr _left, _right;
    private readonly CompareOp _op;

    public ValueComparison(Expr left, Expr right, CompareOp op)
    {
        _left = left;
        _right = right;
        _op = op;
    }

    public override ValueKind Kind => ValueKind.Boolean;

    public override XdmValue Eval(Context c)
    {
        AtomicValue? a = _left.EvalAtomic(c);
        if (a is null) return XdmValue.Empty;
        AtomicValue? b = _right.EvalAtomic(c);
        return b is null ? XdmValue.Empty : BooleanItem.Of(Comparison.Value(a, b, _op, c.Env));
    }
}

internal enum NodeCompareOp : byte { Is, Precedes, Follows }

internal sealed class NodeComparison : Expr
{
    private readonly Expr _left, _right;
    private readonly NodeCompareOp _op;

    public NodeComparison(Expr left, Expr right, NodeCompareOp op)
    {
        _left = left;
        _right = right;
        _op = op;
    }

    public override ValueKind Kind => ValueKind.Boolean;

    public override XdmValue Eval(Context c)
    {
        XdmNode? a = Single(_left.Eval(c)), b = Single(_right.Eval(c));
        if (a is null || b is null) return XdmValue.Empty;
        int order = XdmNode.CompareOrder(a, b);
        return BooleanItem.Of(_op switch { NodeCompareOp.Is => order == 0, NodeCompareOp.Precedes => order < 0, _ => order > 0 });
    }

    private static XdmNode? Single(XdmValue v)
    {
        if (v.Count == 0) return null;
        return v.Count == 1 && v[0] is XdmNode n ? n : throw new XPathException("XPTY0004", "A node comparison needs single nodes.");
    }
}

internal sealed class ArithmeticExpr : Expr
{
    private readonly Expr _left, _right;
    private readonly ArithmeticOp _op;
    private readonly bool _decimal;

    public ArithmeticExpr(Expr left, Expr right, ArithmeticOp op)
    {
        _left = left;
        _right = right;
        _op = op;
        Number = Either(left.Number, right.Number);
        _decimal = op == ArithmeticOp.Divide && Number == StaticNumber.Decimal;
        if (op == ArithmeticOp.IntegerDivide) Number = StaticNumber.Integer;
        else if (op == ArithmeticOp.Divide && Number == StaticNumber.Integer)
            // The quotient of constants is computed first and then has the type of its value.
            Number = left.IsConstant && right.IsConstant ? StaticNumber.Unknown : StaticNumber.Decimal;
    }

    public override StaticNumber Number { get; }
    public override bool IsConstant => _left.IsConstant && _right.IsConstant;
    public override bool AtMostOne => true;

    public override ValueKind Kind => _left.Kind == ValueKind.Numeric && _right.Kind == ValueKind.Numeric ? ValueKind.Numeric : ValueKind.Unknown;

    public override XdmValue Eval(Context c)
    {
        AtomicValue? a = _left.EvalAtomic(c);
        if (a is null) return XdmValue.Empty;
        AtomicValue? b = _right.EvalAtomic(c);
        return b is null ? XdmValue.Empty : _decimal ? Arithmetic.DivideDecimals((NumericItem)a, (NumericItem)b) : Arithmetic.Compute(a, b, _op, c.Env);
    }
}

internal sealed class UnaryExpr : Expr
{
    private readonly Expr _operand;
    private readonly bool _negate;

    public UnaryExpr(Expr operand, bool negate)
    {
        _operand = operand;
        _negate = negate;
    }

    public override ValueKind Kind => ValueKind.Numeric;
    public override StaticNumber Number => _operand.Number;
    public override bool IsConstant => _operand.IsConstant;
    public override bool AtMostOne => true;

    public override XdmValue Eval(Context c)
    {
        AtomicValue? a = _operand.EvalAtomic(c);
        if (a is null) return XdmValue.Empty;
        if (a.Primitive == Primitive.Untyped) a = Casting.Cast(a, AtomicType.Double);
        if (a is not NumericItem n) throw new XPathException("XPTY0004", "Unary minus or plus needs a number, found " + a.Type + ".");
        return _negate ? Arithmetic.Negate(n) : n;
    }
}

/// <summary>A run of integers that is not written out.</summary>
internal sealed class IntegerRange : XdmValue
{
    private readonly long _from;
    private readonly int _count;

    public IntegerRange(long from, int count)
    {
        _from = from;
        _count = count;
    }

    public override int Count => _count;
    public override Item this[int index] => IntegerItem.Of(_from + index);
}

internal sealed class RangeExpr : Expr
{
    /// <summary>Longest range accepted; text in a document cannot ask for more memory than this.</summary>
    private const int MaxLength = 50_000_000;

    private readonly Expr _from, _to;

    public override StaticNumber Number => StaticNumber.Integer;

    public RangeExpr(Expr from, Expr to)
    {
        _from = from;
        _to = to;
    }

    public override XdmValue Eval(Context c)
    {
        IntegerItem? from = Bound(_from.EvalAtomic(c)), to = Bound(_to.EvalAtomic(c));
        if (from is null || to is null || to.Value < from.Value) return XdmValue.Empty;
        System.Numerics.BigInteger count = to.Value - from.Value + 1;
        if (count > MaxLength || from.Value < long.MinValue || to.Value > long.MaxValue)
            throw new XPathException("XPDY0130", "The range is too long.");
        return count.IsOne ? from : new IntegerRange((long)from.Value, (int)count);
    }

    private static IntegerItem? Bound(AtomicValue? v) => v switch
    {
        null => null,
        IntegerItem i => i,
        { Primitive: Primitive.Untyped } => (IntegerItem)Casting.Cast(v, AtomicType.Integer),
        _ => throw new XPathException("XPTY0004", "The operator \"to\" needs integers, found " + v.Type + "."),
    };
}

internal sealed class ConcatExpr : Expr
{
    private readonly Expr _left, _right;

    public ConcatExpr(Expr left, Expr right)
    {
        _left = left;
        _right = right;
    }

    public override ValueKind Kind => ValueKind.OtherAtomic;
    public override XdmValue Eval(Context c) => new StringItem(EvalString(c));
    public override string EvalString(Context c) => _left.EvalAtomic(c)?.StringValue + _right.EvalAtomic(c)?.StringValue;
}

/// <summary>for $x in A return B, and let $x := A return B.</summary>
internal sealed class ForExpr : Expr
{
    private readonly int _slot;
    private readonly Expr _in, _body;

    public ForExpr(int slot, Expr input, Expr body)
    {
        _slot = slot;
        _in = input;
        _body = body;
    }

    public override ValueKind Kind => _body.Kind is ValueKind.Nodes or ValueKind.Unknown ? _body.Kind : ValueKind.Unknown;
    public override StaticNumber Number => _body.Number;

    public override XdmValue Eval(Context c)
    {
        XdmValue items = _in.Eval(c);
        int n = items.Count;
        if (n == 0) return items;
        XdmValue? outer = c.Slots[_slot];
        var result = new SequenceBuilder();
        for (int i = 0; i < n; i++)
        {
            c.Env.Spend(1);
            c.Slots[_slot] = items[i];
            XdmValue v = _body.Eval(c);
            if (n == 1) { c.Slots[_slot] = outer; return v; }
            c.Env.Spend(v.Count);
            result.AddRange(v);
        }
        c.Slots[_slot] = outer;
        return result.ToValue();
    }
}

internal sealed class LetExpr : Expr
{
    private readonly int _slot;
    private readonly Expr _value, _body;

    public LetExpr(int slot, Expr value, Expr body)
    {
        _slot = slot;
        _value = value;
        _body = body;
    }

    public override ValueKind Kind => _body.Kind;
    public override StaticNumber Number => _body.Number;

    private void Bind(Context c) => c.Slots[_slot] = _value is Literal l ? l.Value : new LazyValue(_value, c.Snapshot());

    public override XdmValue Eval(Context c)
    {
        Bind(c);
        return _body.Eval(c);
    }

    public override bool Test(Context c)
    {
        Bind(c);
        return _body.Test(c);
    }
}

internal sealed class QuantifiedExpr : Expr
{
    private readonly int _slot;
    private readonly Expr _in, _condition;
    private readonly bool _every;

    public QuantifiedExpr(int slot, Expr input, Expr condition, bool every)
    {
        _slot = slot;
        _in = input;
        _condition = condition;
        _every = every;
    }

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(Test(c));

    public override bool Test(Context c)
    {
        XdmValue items = _in.Eval(c);
        XdmValue? outer = c.Slots[_slot];
        bool result = _every;
        for (int i = 0, n = items.Count; i < n; i++)
        {
            c.Env.Spend(1);
            c.Slots[_slot] = items[i];
            if (_condition.Test(c) != _every) { result = !_every; break; }
        }
        c.Slots[_slot] = outer;
        return result;
    }
}

internal enum SetOp : byte { Union, Intersect, Except }

internal sealed class SetExpr : Expr
{
    public readonly Expr[] Operands;
    private readonly SetOp _op;

    public SetExpr(Expr[] operands, SetOp op)
    {
        Operands = operands;
        _op = op;
    }

    public override ValueKind Kind => ValueKind.Nodes;

    public override XdmValue Eval(Context c)
    {
        var result = new SequenceBuilder();
        if (_op == SetOp.Union)
        {
            bool ordered = true;
            XdmNode? last = null;
            foreach (Expr e in Operands)
            {
                XdmValue v = e.Eval(c);
                int n = v.Count;
                if (n == 0) continue;
                RequireNodes(v);
                if (ordered && last is not null && XdmNode.CompareOrder(last, (XdmNode)v[0]) >= 0) ordered = false;
                result.AddRange(v);
                last = (XdmNode)v[n - 1];
            }
            return ordered && result.Count <= 1 ? result.ToValue() : result.ToDocumentOrder();
        }
        XdmValue left = Operands[0].Eval(c), right = Operands[1].Eval(c);
        RequireNodes(left);
        RequireNodes(right);
        var known = new HashSet<XdmNode>();
        for (int i = 0, n = right.Count; i < n; i++) known.Add((XdmNode)right[i]);
        for (int i = 0, n = left.Count; i < n; i++)
            if (known.Contains((XdmNode)left[i]) == (_op == SetOp.Intersect)) result.Add(left[i]);
        return result.ToDocumentOrder();
    }

    public override bool Exists(Context c)
    {
        if (_op != SetOp.Union) return Eval(c).Count != 0;
        foreach (Expr e in Operands)
            if (e.Exists(c)) return true;
        return false;
    }

    public override bool Test(Context c) => Exists(c);

    private static void RequireNodes(XdmValue v)
    {
        for (int i = 0, n = v.Count; i < n; i++)
            if (v[i] is not XdmNode) throw new XPathException("XPTY0004", "Union, intersect and except need nodes.");
    }
}

internal sealed class InstanceOfExpr : Expr
{
    private readonly Expr _operand;
    private readonly SequenceType _type;

    public InstanceOfExpr(Expr operand, SequenceType type)
    {
        _operand = operand;
        _type = type;
    }

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(_type.Matches(_operand.Eval(c)));
}

internal sealed class TreatExpr : Expr
{
    private readonly Expr _operand;
    private readonly SequenceType _type;

    public override StaticNumber Number => _type.Atomic?.StaticNumber ?? StaticNumber.Unknown;

    public TreatExpr(Expr operand, SequenceType type)
    {
        _operand = operand;
        _type = type;
    }

    public override XdmValue Eval(Context c)
    {
        XdmValue v = _operand.Eval(c);
        return _type.Matches(v) ? v : throw new XPathException("XPDY0050", "The value does not have the type " + _type + ".");
    }
}

internal sealed class CastExpr : Expr
{
    private readonly Expr _operand;
    private readonly AtomicType _type;
    private readonly bool _allowsEmpty;
    private readonly Func<string, string?>? _namespaces;

    public CastExpr(Expr operand, AtomicType type, bool allowsEmpty, Func<string, string?>? namespaces)
    {
        _operand = operand;
        _type = type;
        _allowsEmpty = allowsEmpty;
        _namespaces = namespaces;
    }

    public override ValueKind Kind => _type.IsNumeric ? ValueKind.Numeric : _type.Primitive == Primitive.Boolean ? ValueKind.Boolean : ValueKind.OtherAtomic;
    public override StaticNumber Number => _type.StaticNumber;
    public override bool AtMostOne => true;

    public override XdmValue Eval(Context c)
    {
        AtomicValue? a = _operand.EvalAtomic(c);
        if (a is null) return _allowsEmpty ? XdmValue.Empty : throw new XPathException("XPTY0004", "An empty sequence cannot be cast to " + _type + ".");
        // Saxon drops a cast to xs:decimal of something it knows to be a decimal, even if that is an xs:integer now.
        if (_operand.Number == StaticNumber.Decimal && ReferenceEquals(_type, AtomicType.Decimal)) return a;
        return Casting.Cast(a, _type, _namespaces);
    }
}

internal sealed class CastableExpr : Expr
{
    private readonly Expr _operand;
    private readonly AtomicType _type;
    private readonly bool _allowsEmpty;
    private readonly Func<string, string?>? _namespaces;

    public CastableExpr(Expr operand, AtomicType type, bool allowsEmpty, Func<string, string?>? namespaces)
    {
        _operand = operand;
        _type = type;
        _allowsEmpty = allowsEmpty;
        _namespaces = namespaces;
    }

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(Test(c));

    public override bool Test(Context c)
    {
        XdmValue v = _operand.Eval(c);
        return v.Count switch
        {
            0 => _allowsEmpty,
            1 => Casting.TryCast(Atomize(v[0]), _type, out _, _namespaces) is not null,
            _ => false,
        };
    }
}
