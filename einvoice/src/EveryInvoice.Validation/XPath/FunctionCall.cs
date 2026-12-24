using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

internal delegate XdmValue ItemFunction(Context c, Expr[] a);
internal delegate string? StringFunction(Context c, Expr[] a);
internal delegate bool BooleanFunction(Context c, Expr[] a);

/// <summary>A call of a built-in function.</summary>
internal sealed class BuiltInCall : Expr
{
    private readonly ItemFunction _function;
    private readonly Expr[] _args;
    private readonly ValueKind _kind;

    public BuiltInCall(ItemFunction function, Expr[] args, ValueKind kind, StaticNumber number, bool atMostOne)
    {
        AtMostOne = atMostOne;
        Number = number;
        _function = function;
        _args = args;
        _kind = kind;
    }

    public override ValueKind Kind => _kind;
    public override bool AtMostOne { get; }
    public override StaticNumber Number { get; }
    public override XdmValue Eval(Context c) => _function(c, _args);
}

/// <summary>A built-in that returns xs:string; callers that want the text get it without a wrapper object.</summary>
internal sealed class BuiltInStringCall : Expr
{
    private readonly StringFunction _function;
    private readonly Expr[] _args;

    public BuiltInStringCall(StringFunction function, Expr[] args)
    {
        _function = function;
        _args = args;
    }

    public override ValueKind Kind => ValueKind.OtherAtomic;
    public override bool AtMostOne => true;

    public override XdmValue Eval(Context c)
    {
        string? s = _function(c, _args);
        return s is null ? XdmValue.Empty : s.Length == 0 ? StringItem.EmptyString : new StringItem(s);
    }

    public override bool Test(Context c) => _function(c, _args) is { Length: > 0 };
    public override string? EvalString(Context c) => _function(c, _args);
}

internal sealed class BuiltInBooleanCall : Expr
{
    private readonly BooleanFunction _function;
    private readonly Expr[] _args;

    public BuiltInBooleanCall(BooleanFunction function, Expr[] args)
    {
        _function = function;
        _args = args;
    }

    public override ValueKind Kind => ValueKind.Boolean;
    public override XdmValue Eval(Context c) => BooleanItem.Of(_function(c, _args));
    public override bool Test(Context c) => _function(c, _args);
}

/// <summary>A function declared in the rule file.</summary>
internal sealed class FunctionDeclaration
{
    public readonly XName Name;
    public readonly SequenceType[] ParameterTypes;
    public readonly SequenceType ResultType;
    public Expr? Body;
    public int SlotCount;

    public FunctionDeclaration(XName name, SequenceType[] parameterTypes, SequenceType resultType)
    {
        Name = name;
        ParameterTypes = parameterTypes;
        ResultType = resultType;
    }
}

/// <summary>Applies the function conversion rules to an argument when the argument is computed.</summary>
internal sealed class ConvertExpr : Expr
{
    private readonly Expr _operand;
    private readonly SequenceType _type;
    private readonly string _role;

    public ConvertExpr(Expr operand, SequenceType type, string role)
    {
        _operand = operand;
        _type = type;
        _role = role;
    }

    public override StaticNumber Number => _type.Atomic?.StaticNumber ?? StaticNumber.Unknown;
    public override bool AtMostOne => !_type.AllowsMany;
    public override XdmValue Eval(Context c) => _type.Convert(_operand.Eval(c), _role);
}

internal sealed class UserFunctionCall : Expr
{
    private readonly FunctionDeclaration _function;
    private readonly Expr[] _args;

    public UserFunctionCall(FunctionDeclaration function, Expr[] args)
    {
        _function = function;
        _args = new Expr[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            SequenceType type = function.ParameterTypes[i];
            _args[i] = type.IsAnything ? args[i] : new ConvertExpr(args[i], type, "argument " + (i + 1) + " of " + function.Name.Local);
        }
    }

    public override ValueKind Kind => _function.ResultType is { AllowsMany: false, Atomic: { } t }
        ? t.IsNumeric ? ValueKind.Numeric : t.Primitive == Primitive.Boolean ? ValueKind.Boolean : ValueKind.Unknown
        : ValueKind.Unknown;

    public override StaticNumber Number => _function.ResultType.Atomic?.StaticNumber ?? StaticNumber.Unknown;
    public override bool AtMostOne => !_function.ResultType.AllowsMany;

    public override XdmValue Eval(Context c)
    {
        Env env = c.Env;
        env.Spend(1);
        env.EnterCall();
        var slots = new XdmValue?[_function.SlotCount];
        Context? snapshot = null;
        for (int i = 0; i < _args.Length; i++)
            slots[i] = _args[i] is Literal l ? l.Value : new LazyValue(_args[i], snapshot ??= Capture(c));
        var inner = new Context(env, null, slots);
        XdmValue result = _function.ResultType.Convert(_function.Body!.Eval(inner), "result of " + _function.Name.Local);
        env.LeaveCall();
        return result;
    }

    // Loop variables of the caller change while an unread argument waits, so the slots are copied.
    private static Context Capture(Context c)
    {
        Context s = c.Snapshot();
        s.Slots = (XdmValue?[])c.Slots.Clone();
        return s;
    }
}
