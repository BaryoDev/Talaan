using System.Runtime.CompilerServices;
using Resibo.Validation.Xdm;

namespace Resibo.Validation.XPath;

/// <summary>What stays the same during one validation run.</summary>
internal sealed class Env
{
    /// <summary>Work allowed for one document. Every loop step and predicate test counts one; a normal invoice
    /// needs a few hundred thousand. Stops rule and document combinations with exponential or cubic cost.</summary>
    public const long DefaultBudget = 2_000_000_000;

    private const int MaxCallDepth = 5_000;

    public readonly XdmValue?[] Globals;
    public readonly XdmNode? Root;
    public readonly DateTimeOffset Now;
    /// <summary>Timezone for values without one, in minutes. Fixed to UTC so that a verdict does not depend on the machine.</summary>
    public readonly int ImplicitTimezone = 0;
    public Func<string, XdmDocument>? LoadDocument;

    private long _budget;
    private int _callDepth;

    public Env(XdmNode? root, int globalCount = 0, long budget = DefaultBudget, DateTimeOffset? now = null)
    {
        Root = root;
        Globals = new XdmValue?[globalCount];
        _budget = budget;
        Now = now ?? DateTimeOffset.UtcNow;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Spend(int steps)
    {
        if ((_budget -= steps) < 0) OutOfBudget();
    }

    private static void OutOfBudget() =>
        throw new XPathException("RESIBO0002", "The check was stopped: this document needs more work than allowed.");

    public void EnterCall()
    {
        if (++_callDepth > MaxCallDepth) throw TooDeep();
        EnsureStack();
    }

    public void LeaveCall() => _callDepth--;

    public static void EnsureStack()
    {
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
        }
        catch (InsufficientExecutionStackException)
        {
            throw TooDeep();
        }
    }

    private static XPathException TooDeep() => new("RESIBO0003", "Too many nested function calls.");
}

/// <summary>The focus (context item, position, size) and the local variables. Mutable: an expression that changes
/// the focus restores it, except when an error ends the evaluation.</summary>
internal sealed class Context
{
    public readonly Env Env;
    public Item? Item;
    public int Position = 1;
    public int Size = 1;
    /// <summary>XSLT current().</summary>
    public Item? Current;
    public XdmValue?[] Slots;

    public Context(Env env, Item? item, XdmValue?[] slots)
    {
        Env = env;
        Item = item;
        Current = item;
        Slots = slots;
    }

    public Context Snapshot() => new(Env, Item, Slots) { Position = Position, Size = Size, Current = Current };
}

/// <summary>A variable whose expression runs when it is first needed: as in Saxon, an error in a variable that no
/// rule reads is no error.</summary>
internal sealed class LazyValue : XdmValue
{
    private Expr? _expr;
    private Context? _context;
    private XdmValue? _value;
    private bool _running;

    public LazyValue(Expr expr, Context context)
    {
        _expr = expr;
        _context = context;
    }

    public XdmValue Force()
    {
        if (_value is not null) return _value;
        if (_running) throw new XPathException("XTDE0640", "A variable depends on itself.");
        _running = true;
        try
        {
            _value = _expr!.Eval(_context!);
        }
        finally
        {
            _running = false;
        }
        _expr = null;
        _context = null;
        return _value;
    }

    public override int Count => Force().Count;
    public override Item this[int index] => Force()[index];
}
