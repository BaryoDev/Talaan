using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>What an expression can refer to while it is compiled: namespace prefixes, variables and functions.</summary>
internal sealed class StaticContext
{
    private readonly Func<string, string?> _prefixes;
    private readonly Dictionary<string, GlobalDeclaration> _globals;
    private readonly Dictionary<string, FunctionDeclaration> _functions;
    private readonly List<Local> _locals = new();

    private readonly struct Local
    {
        public readonly string Name;
        public readonly int Slot;
        public readonly StaticNumber Number;
        public readonly bool AtMostOne;

        public Local(string name, int slot, StaticNumber number, bool atMostOne)
        {
            AtMostOne = atMostOne;
            Name = name;
            Slot = slot;
            Number = number;
        }
    }

    /// <summary>Number of local variable slots a frame needs.</summary>
    public int SlotCount { get; private set; }

    public StaticContext(Func<string, string?> prefixes, Dictionary<string, GlobalDeclaration>? globals = null, Dictionary<string, FunctionDeclaration>? functions = null)
    {
        _prefixes = prefixes;
        _globals = globals ?? new Dictionary<string, GlobalDeclaration>();
        _functions = functions ?? new Dictionary<string, FunctionDeclaration>();
    }

    public Dictionary<string, GlobalDeclaration> Globals => _globals;
    public Func<string, string?> Prefixes => _prefixes;

    /// <summary>A context for another scope of the same rule file.</summary>
    public StaticContext NewScope() => new(_prefixes, _globals, _functions);

    public string ResolvePrefix(string prefix)
    {
        string? uri = prefix == "xml" ? "http://www.w3.org/XML/1998/namespace" : _prefixes(prefix);
        if (uri is not null) return uri;
        switch (prefix)
        {
            case "xs": return Namespaces.Schema;
            case "fn": return Namespaces.Functions;
        }
        throw new XPathException("XPST0081", "The namespace prefix " + prefix + " is not declared.");
    }

    public static string FunctionKey(XName name, int arity) => name + "#" + arity;

    public int DeclareLocal(string name, StaticNumber number, bool atMostOne)
    {
        _locals.Add(new(name, SlotCount, number, atMostOne));
        return SlotCount++;
    }

    public int LocalMark => _locals.Count;

    /// <summary>Ends the scope of the locals declared since the mark. Their slots are not used again.</summary>
    public void ReleaseLocals(int mark) => _locals.RemoveRange(mark, _locals.Count - mark);

    public Expr Variable(XName name)
    {
        string key = name.ToString();
        for (int i = _locals.Count - 1; i >= 0; i--)
            if (_locals[i].Name == key) return new LocalVariable(_locals[i].Slot, _locals[i].Number, _locals[i].AtMostOne);
        if (_globals.TryGetValue(key, out GlobalDeclaration? g)) return new GlobalVariable(g);
        throw new XPathException("XPST0008", "The variable $" + name + " is not declared.");
    }

    public Expr Call(XName name, Expr[] args)
    {
        if (name.Namespace == Namespaces.Functions) return Functions.Create(name.Local, args, this);
        if (name.Namespace == Namespaces.Schema)
        {
            if (args.Length != 1 || !AtomicType.TryGet(name.Local, out AtomicType? type) || type.Primitive is Primitive.AnyAtomic or Primitive.Notation)
                throw new XPathException("XPST0017", "There is no constructor function xs:" + name.Local + " with " + args.Length + " arguments.");
            return new CastExpr(args[0], type, true, type.Primitive == Primitive.QName ? _prefixes : null);
        }
        if (_functions.TryGetValue(FunctionKey(name, args.Length), out FunctionDeclaration? f)) return new UserFunctionCall(f, args);
        throw new XPathException("XPST0017", "There is no function " + name + " with " + args.Length + " arguments.");
    }
}

internal static class Namespaces
{
    public const string Schema = "http://www.w3.org/2001/XMLSchema";
    public const string Functions = "http://www.w3.org/2005/xpath-functions";
    public const string Xslt = "http://www.w3.org/1999/XSL/Transform";
    public const string Schematron = "http://purl.oclc.org/dsdl/schematron";
}
