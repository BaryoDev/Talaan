using System.Runtime.CompilerServices;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>What stays the same during one validation run.</summary>
internal sealed class Env
{
    /// <summary>Work allowed for a small document. Every loop step and predicate test counts one; a typical invoice
    /// needs some ten thousand. Stops documents that make the rules take quadratic time or worse.</summary>
    public const long DefaultBudget = 200_000_000;

    /// <summary>Invoices with ten thousand lines need about 30 steps per node, so this much more is allowed for each.</summary>
    public const int BudgetPerNode = 100;

    private const int MaxSlowRegexSeconds = 60;
    private const int MaxCallDepth = 5_000;

    public readonly XdmValue?[] Globals;
    public readonly XdmNode? Root;
    public readonly DateTimeOffset Now;
    /// <summary>Timezone for values without one, in minutes. Fixed to UTC so that a verdict does not depend on the machine.</summary>
    public readonly int ImplicitTimezone = 0;
    public Func<string, XdmDocument>? LoadDocument;

    private readonly Dictionary<AbsolutePathExpr, AbsolutePathExpr.Memory?> _paths = new();
    private long _budget;
    private TimeSpan _slowRegex;
    public int CallDepth;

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

    /// <summary>What is left of the work allowed.</summary>
    public long Budget => _budget;

    /// <summary>Where the value of an absolute path is kept; null on its first use and in another document.</summary>
    public AbsolutePathExpr.Memory? Remember(AbsolutePathExpr path, Item? item)
    {
        if (item is not XdmNode n || Root is null || !ReferenceEquals(n.Document, Root.Document)) return null;
        if (!_paths.TryGetValue(path, out AbsolutePathExpr.Memory? m))
        {
            _paths.Add(path, null);
            return null;
        }
        return m ?? (_paths[path] = new AbsolutePathExpr.Memory());
    }

    /// <summary>Charge for an error that an expression hides: raising one costs as much time as thousands of steps.</summary>
    public void SpendOnError() => Spend(10_000);

    private static void OutOfBudget() =>
        throw new XPathException("EVERYINVOICE0002", "The check was stopped: this document needs more work than allowed.");

    /// <summary>Adds up matches that took remarkably long; many of them together must not run for hours.</summary>
    public void SpendOnRegex(TimeSpan time)
    {
        if (time.TotalSeconds >= 1 && (_slowRegex += time).TotalSeconds > MaxSlowRegexSeconds) throw GuardedRegex.TooSlow();
    }

    public void EnterCall()
    {
        if (++CallDepth > MaxCallDepth) throw TooDeep();
        EnsureStack();
    }

    public void LeaveCall() => CallDepth--;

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

    private static XPathException TooDeep() => new("EVERYINVOICE0003", "Too many nested function calls.");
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

    /// <summary>What to put back when an error is caught inside an expression.</summary>
    public readonly struct State
    {
        public readonly Item? Item, Current;
        public readonly int Position, Size, CallDepth;

        public State(Context c)
        {
            Item = c.Item;
            Current = c.Current;
            Position = c.Position;
            Size = c.Size;
            CallDepth = c.Env.CallDepth;
        }
    }

    public void Restore(in State s)
    {
        Item = s.Item;
        Current = s.Current;
        Position = s.Position;
        Size = s.Size;
        Env.CallDepth = s.CallDepth;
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
            // On a copy: other values share this context, and one of them may be read while this one has moved the focus.
            _value = _expr!.Eval(_context!.Snapshot());
        }
        catch (XPathException)
        {
            // Another expression may hide the error and ask again.
            _running = false;
            throw;
        }
        _running = false;
        _expr = null;
        _context = null;
        return _value;
    }

    public override int Count => Force().Count;
    public override Item this[int index] => Force()[index];
}
