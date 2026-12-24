using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

/// <summary>The function library: XPath 2.0, the XSLT functions that make sense in a rule, and the small 3.x
/// additions that newer rule files use because Saxon offers them.</summary>
internal static class Functions
{
    private sealed class Entry
    {
        public int Min, Max;
        /// <summary>With no argument the function works on the context item.</summary>
        public bool DefaultsToContext;
        public Func<Expr[], StaticContext, Expr> Create = null!;
    }

    private static readonly Dictionary<string, Entry> s_functions = Build();

    public static Expr Create(string name, Expr[] args, StaticContext context)
    {
        if (!s_functions.TryGetValue(name, out Entry? e) || args.Length < e.Min || args.Length > e.Max)
            throw new XPathException("XPST0017", "There is no function " + name + " with " + args.Length + " arguments.");
        if (args.Length == 0 && e.DefaultsToContext) args = new Expr[] { new ContextItemExpr() };
        return e.Create(args, context);
    }

    private static StaticNumber NumberOf(string name, Expr[] a)
    {
        switch (name)
        {
            case "count" or "string-length" or "position" or "last" or "string-to-codepoints" or "index-of":
                return StaticNumber.Integer;
            case "abs" or "ceiling" or "floor" or "round" or "round-half-to-even" or "max" or "min" or "data" or "distinct-values" or "reverse"
                or "subsequence" or "remove" or "unordered" or "head" or "tail" or "zero-or-one" or "one-or-more" or "exactly-one":
                return a.Length == 0 ? StaticNumber.Unknown : a[0].Number;
            case "avg":
                return a[0].Number == StaticNumber.Decimal ? StaticNumber.Decimal : StaticNumber.Unknown;
            case "sum":
                StaticNumber n = a[0].Number, zero = a.Length == 1 ? StaticNumber.Integer : a[1].Number;
                return n == StaticNumber.Unknown || zero == StaticNumber.Unknown ? StaticNumber.Unknown : n > zero ? n : zero;
            default:
                return StaticNumber.Unknown;
        }
    }

    private static bool AtMostOne(string name, Expr[] a) => name switch
    {
        "tokenize" or "string-to-codepoints" or "index-of" or "insert-before" or "in-scope-prefixes" or "id" => false,
        "data" or "distinct-values" or "reverse" or "subsequence" or "remove" or "unordered" or "tail" or "one-or-more" or "trace" or "document" => a.Length == 0 || a[0].AtMostOne,
        _ => true,
    };

    private static Dictionary<string, Entry> Build()
    {
        var t = new Dictionary<string, Entry>();
        void Item(string name, int min, int max, ItemFunction f, ValueKind kind = ValueKind.Unknown, bool context = false) =>
            t.Add(name, new Entry { Min = min, Max = max, DefaultsToContext = context, Create = (a, _) => new BuiltInCall(f, a, kind, NumberOf(name, a), AtMostOne(name, a)) });
        void Text(string name, int min, int max, StringFunction f, bool context = false) =>
            t.Add(name, new Entry { Min = min, Max = max, DefaultsToContext = context, Create = (a, _) => new BuiltInStringCall(f, a) });
        void Bool(string name, int min, int max, BooleanFunction f, bool context = false) =>
            t.Add(name, new Entry { Min = min, Max = max, DefaultsToContext = context, Create = (a, _) => new BuiltInBooleanCall(f, a) });
        const ValueKind Numeric = ValueKind.Numeric, Atomic = ValueKind.OtherAtomic;

        // Booleans
        Bool("true", 0, 0, (_, _) => true);
        Bool("false", 0, 0, (_, _) => false);
        Bool("not", 1, 1, (c, a) => !a[0].Test(c));
        Bool("boolean", 1, 1, (c, a) => a[0].Test(c));
        Bool("exists", 1, 1, (c, a) => a[0].Exists(c));
        Bool("empty", 1, 1, (c, a) => !a[0].Exists(c));

        // Strings
        Text("string", 0, 1, StringOf, context: true);
        Text("concat", 2, int.MaxValue, Concat);
        Text("string-join", 1, 2, StringJoin);
        Text("substring", 2, 3, Substring);
        Item("string-length", 0, 1, (c, a) => IntegerItem.Of(LengthInCodepoints(ContextualString(c, a))), Numeric);
        Text("normalize-space", 0, 1, (c, a) => Casting.NormalizeSpace(ContextualString(c, a)));
        Text("normalize-unicode", 1, 2, NormalizeUnicode);
        Text("upper-case", 1, 1, (c, a) => CaseMapping.ToUpper(Str(c, a, 0)));
        Text("lower-case", 1, 1, (c, a) => CaseMapping.ToLower(Str(c, a, 0)));
        Text("translate", 3, 3, (c, a) => Translate(Str(c, a, 0), RequiredStr(c, a, 1), RequiredStr(c, a, 2)));
        Bool("contains", 2, 3, (c, a) => { Collation(c, a, 2); string s = Str(c, a, 0); return s.IndexOf(Str(c, a, 1), StringComparison.Ordinal) >= 0; });
        Bool("starts-with", 2, 3, (c, a) => { Collation(c, a, 2); string s = Str(c, a, 0); return s.StartsWith(Str(c, a, 1), StringComparison.Ordinal); });
        Bool("ends-with", 2, 3, (c, a) => { Collation(c, a, 2); string s = Str(c, a, 0); return s.EndsWith(Str(c, a, 1), StringComparison.Ordinal); });
        Text("substring-before", 2, 3, (c, a) =>
        {
            Collation(c, a, 2);
            string s = Str(c, a, 0);
            int i = s.IndexOf(Str(c, a, 1), StringComparison.Ordinal);
            return i <= 0 ? "" : s.Substring(0, i);
        });
        Text("substring-after", 2, 3, (c, a) =>
        {
            Collation(c, a, 2);
            string s = Str(c, a, 0), part = Str(c, a, 1);
            int i = s.IndexOf(part, StringComparison.Ordinal);
            return i < 0 ? "" : s.Substring(i + part.Length);
        });
        Bool("contains-token", 2, 3, (c, a) =>
        {
            Collation(c, a, 2);
            string token = Casting.Trim(RequiredStr(c, a, 1));
            XdmValue v = a[0].Eval(c);
            for (int i = 0; i < v.Count; i++)
                if (token.Length != 0 && (" " + Casting.NormalizeSpace(ArgumentString(v[i])) + " ").Contains(" " + token + " ")) return true;
            return false;
        });
        Item("compare", 2, 3, (c, a) =>
        {
            Collation(c, a, 2);
            string? x = a[0].EvalString(c), y = a[1].EvalString(c);
            return x is null || y is null ? XdmValue.Empty : IntegerItem.Of(Math.Sign(Comparison.CompareCodepoints(x, y)));
        }, Numeric);
        Item("codepoint-equal", 2, 2, (c, a) =>
        {
            string? x = a[0].EvalString(c), y = a[1].EvalString(c);
            return x is null || y is null ? XdmValue.Empty : BooleanItem.Of(x == y);
        }, ValueKind.Boolean);
        Text("codepoints-to-string", 1, 1, CodepointsToString);
        Item("string-to-codepoints", 1, 1, StringToCodepoints);
        Text("encode-for-uri", 1, 1, (c, a) => Percent(Str(c, a, 0), static ch => ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_' or '.' or '~'));
        Text("iri-to-uri", 1, 1, (c, a) => Percent(Str(c, a, 0), static ch => ch is > ' ' and < '\x7F' && "<>\"{}|\\^`".IndexOf(ch) < 0));
        Text("escape-html-uri", 1, 1, (c, a) => Percent(Str(c, a, 0), static ch => ch is >= ' ' and < '\x7F'));

        // Regular expressions
        Add(t, "matches", 2, 3, (a, _) => new BuiltInBooleanCall(new RegexUser(a, 1, 2).Matches, a));
        Add(t, "replace", 3, 4, (a, _) => new BuiltInStringCall(new RegexUser(a, 1, 3).Replace, a));
        Add(t, "tokenize", 1, 3, (a, _) => new BuiltInCall(a.Length == 1 ? TokenizeSpace : new RegexUser(a, 1, 2).Tokenize, a, ValueKind.Unknown, StaticNumber.Unknown, false));

        // Numbers
        Item("number", 0, 1, Number, Numeric, context: true);
        Item("abs", 1, 1, (c, a) => OnNumber(c, a, Rounding.Abs), Numeric);
        Item("ceiling", 1, 1, (c, a) => OnNumber(c, a, Rounding.Ceiling), Numeric);
        Item("floor", 1, 1, (c, a) => OnNumber(c, a, Rounding.Floor), Numeric);
        Item("round", 1, 2, (c, a) => { int digits = Digits(c, a); return OnNumber(c, a, n => Rounding.Round(n, digits)); }, Numeric);
        Item("round-half-to-even", 1, 2, (c, a) => { int digits = Digits(c, a); return OnNumber(c, a, n => Rounding.HalfToEven(n, digits)); }, Numeric);
        Text("format-integer", 2, 3, (c, a) => a[0].EvalAtomic(c) is { } v ? NumberPictures.FormatInteger(ToInteger(v), RequiredStr(c, a, 1)) : "");
        Text("format-number", 2, 3, (c, a) => NumberPictures.FormatNumber(OptionalNumber(a[0].EvalAtomic(c)) ?? DoubleItem.NaN, RequiredStr(c, a, 1)));

        // Aggregates
        Item("count", 1, 1, (c, a) => IntegerItem.Of(a[0].Eval(c).Count), Numeric);
        Item("sum", 1, 2, Sum);
        Item("avg", 1, 1, Average);
        Item("max", 1, 2, (c, a) => { Collation(c, a, 1); return Extreme(a[0].Eval(c), c.Env, 1); });
        Item("min", 1, 2, (c, a) => { Collation(c, a, 1); return Extreme(a[0].Eval(c), c.Env, -1); });

        // Sequences
        Item("data", 0, 1, (c, a) => Expr.Atomize(a[0].Eval(c)), context: true);
        Item("distinct-values", 1, 2, DistinctValues);
        Item("index-of", 2, 3, IndexOf);
        Item("reverse", 1, 1, (c, a) => Reverse(c, a[0].Eval(c)));
        Item("subsequence", 2, 3, Subsequence);
        Item("insert-before", 3, 3, InsertBefore);
        Item("remove", 2, 2, Remove);
        Item("unordered", 1, 1, (c, a) => a[0].Eval(c));
        Item("head", 1, 1, (c, a) => a[0].Eval(c) is { Count: > 0 } v ? v[0] : XdmValue.Empty);
        Item("tail", 1, 1, (c, a) => Slice(c, a[0].Eval(c), 1, int.MaxValue));
        Item("zero-or-one", 1, 1, (c, a) => a[0].Eval(c) is { Count: <= 1 } v ? v : throw new XPathException("FORG0003", "zero-or-one was called with several items."));
        Item("one-or-more", 1, 1, (c, a) => a[0].Eval(c) is { Count: >= 1 } v ? v : throw new XPathException("FORG0004", "one-or-more was called with nothing."));
        Item("exactly-one", 1, 1, (c, a) => a[0].Eval(c) is { Count: 1 } v ? v : throw new XPathException("FORG0005", "exactly-one was not called with exactly one item."));
        Bool("deep-equal", 2, 3, (c, a) => { Collation(c, a, 2); return DeepEqual(a[0].Eval(c), a[1].Eval(c), c.Env); });

        // Nodes
        Text("name", 0, 1, (c, a) => Node(c, a)?.QualifiedName ?? "", context: true);
        Text("local-name", 0, 1, (c, a) => Node(c, a)?.Name.Local ?? "", context: true);
        Item("namespace-uri", 0, 1, (c, a) => new StringItem(Node(c, a) is { Kind: not NodeKind.Namespace } n ? n.Name.Namespace : "", AtomicType.AnyUri), Atomic, context: true);
        Item("node-name", 0, 1, (c, a) => Node(c, a) is { Name.Local.Length: > 0 } n ? new QNameItem(n.Name, n.Prefix) : XdmValue.Empty, Atomic, context: true);
        Item("nilled", 0, 1, (c, a) => Node(c, a) is { Kind: NodeKind.Element } ? BooleanItem.False : XdmValue.Empty, ValueKind.Boolean, context: true);
        Item("root", 0, 1, (c, a) => Node(c, a)?.Root ?? XdmValue.Empty, ValueKind.Nodes, context: true);
        Bool("has-children", 0, 1, (c, a) => Node(c, a)?.FirstChild is not null, context: true);
        Item("base-uri", 0, 1, (c, a) => Node(c, a)?.Document.BaseUri is { } u ? new StringItem(u, AtomicType.AnyUri) : XdmValue.Empty, Atomic, context: true);
        Item("document-uri", 0, 1, (c, a) => Node(c, a) is { Kind: NodeKind.Document, Document.BaseUri: { } u } ? new StringItem(u, AtomicType.AnyUri) : XdmValue.Empty, Atomic, context: true);
        Text("generate-id", 0, 1, (c, a) => Node(c, a) is { } n ? "d" + n.Document.Sequence + "e" + n.Order + (n.Kind == NodeKind.Namespace ? "n" + n.Name.Local : "") : "", context: true);
        Bool("lang", 1, 2, Lang);
        Item("id", 1, 2, Id, ValueKind.Nodes);
        Item("position", 0, 0, (c, _) => IntegerItem.Of(c.Item is null ? throw ContextItemExpr.NoFocus() : c.Position), Numeric);
        Item("last", 0, 0, (c, _) => IntegerItem.Of(c.Item is null ? throw ContextItemExpr.NoFocus() : c.Size), Numeric);
        Item("current", 0, 0, (c, _) => c.Current ?? throw ContextItemExpr.NoFocus());
        Item("doc", 1, 1, Doc, ValueKind.Nodes);
        Item("document", 1, 2, Doc, ValueKind.Nodes);
        Bool("doc-available", 1, 1, (c, a) =>
        {
            try { return Doc(c, a).Count != 0; }
            catch (XPathException e) when (e.Code == "FODC0002") { return false; }
        });
        Item("in-scope-prefixes", 1, 1, (c, a) =>
        {
            var r = new SequenceBuilder();
            foreach (KeyValuePair<string, string> ns in Element(a[0].Eval(c)).InScopeNamespaces()) r.Add(new StringItem(ns.Key));
            return r.ToValue();
        });
        Item("namespace-uri-for-prefix", 2, 2, (c, a) => Element(a[1].Eval(c)).LookupNamespace(Str(c, a, 0)) is { Length: > 0 } u ? new StringItem(u, AtomicType.AnyUri) : XdmValue.Empty, Atomic);

        // Qualified names
        Item("QName", 2, 2, (c, a) =>
        {
            string name = RequiredStr(c, a, 1), uri = Str(c, a, 0);
            int colon = name.IndexOf(':');
            if (!XmlNames.IsNCName(name.Substring(colon + 1)) || (colon >= 0 && (!XmlNames.IsNCName(name.Substring(0, colon)) || uri.Length == 0)))
                throw new XPathException("FOCA0002", "Not a valid QName: " + Casting.Shorten(name));
            return new QNameItem(new XName(uri, name.Substring(colon + 1)), colon < 0 ? "" : name.Substring(0, colon));
        }, Atomic);
        Item("resolve-QName", 2, 2, (c, a) =>
        {
            XdmNode element = Element(a[1].Eval(c));
            return a[0].EvalString(c) is { } s ? Casting.Cast(new StringItem(s), AtomicType.QName, element.LookupNamespace) : XdmValue.Empty;
        }, Atomic);
        Item("local-name-from-QName", 1, 1, (c, a) => a[0].EvalAtomic(c) is { } v ? new StringItem(Qualified(v).Name.Local, AtomicType.NCName) : XdmValue.Empty, Atomic);
        Item("prefix-from-QName", 1, 1, (c, a) => a[0].EvalAtomic(c) is { } v && Qualified(v).Prefix.Length != 0 ? new StringItem(Qualified(v).Prefix, AtomicType.NCName) : XdmValue.Empty, Atomic);
        Item("namespace-uri-from-QName", 1, 1, (c, a) => a[0].EvalAtomic(c) is { } v ? new StringItem(Qualified(v).Name.Namespace, AtomicType.AnyUri) : XdmValue.Empty, Atomic);

        DateFunctions(Item);

        // Miscellaneous
        Item("error", 0, 3, (c, a) =>
        {
            AtomicValue? code = a.Length > 0 ? a[0].EvalAtomic(c) : null;
            throw new XPathException(code is QNameItem q ? q.Name.Local : "FOER0000", a.Length > 1 ? Str(c, a, 1) : "Error signalled by the rule file.");
        });
        Item("trace", 1, 2, (c, a) => a[0].Eval(c));
        Text("default-collation", 0, 0, (_, _) => CodepointCollation);
        Item("static-base-uri", 0, 0, (_, _) => XdmValue.Empty, Atomic);
        Text("system-property", 1, 1, (c, a) => RequiredStr(c, a, 0) switch
        {
            "xsl:version" => "3.0",
            "xsl:vendor" => "EveryInvoice",
            "xsl:product-name" => "EveryInvoice",
            _ => "",
        });
        return t;
    }

    private static void Add(Dictionary<string, Entry> t, string name, int min, int max, Func<Expr[], StaticContext, Expr> create) =>
        t.Add(name, new Entry { Min = min, Max = max, Create = create });

    private delegate void Register(string name, int min, int max, ItemFunction f, ValueKind kind = ValueKind.Unknown, bool context = false);

    private static void DateFunctions(Register item)
    {
        const ValueKind Numeric = ValueKind.Numeric, Atomic = ValueKind.OtherAtomic;

        void Part(string name, Primitive type, Func<DateTimeItem, XdmValue> get, ValueKind kind = Numeric) => item(name, 1, 1, (c, a) =>
        {
            AtomicValue? v = a[0].EvalAtomic(c);
            if (v is null) return XdmValue.Empty;
            if (v.Primitive == Primitive.Untyped) v = Casting.Cast(v, type switch { Primitive.Date => AtomicType.Date, Primitive.Time => AtomicType.Time, _ => AtomicType.DateTime });
            return v is DateTimeItem d && d.Primitive == type ? get(d) : throw WrongType(v, name);
        }, kind);
        static XdmValue Zone(DateTimeItem d) => d.Offset is { } o ? DurationItem.OfSeconds(new BigDecimal(o * 60, 0)) : XdmValue.Empty;

        Part("year-from-dateTime", Primitive.DateTime, d => IntegerItem.Of(d.Year));
        Part("month-from-dateTime", Primitive.DateTime, d => IntegerItem.Of(d.Month));
        Part("day-from-dateTime", Primitive.DateTime, d => IntegerItem.Of(d.Day));
        Part("hours-from-dateTime", Primitive.DateTime, d => IntegerItem.Of(d.Hour));
        Part("minutes-from-dateTime", Primitive.DateTime, d => IntegerItem.Of(d.Minute));
        Part("seconds-from-dateTime", Primitive.DateTime, d => new DecimalItem(d.SecondsWithFraction));
        Part("timezone-from-dateTime", Primitive.DateTime, Zone, Atomic);
        Part("year-from-date", Primitive.Date, d => IntegerItem.Of(d.Year));
        Part("month-from-date", Primitive.Date, d => IntegerItem.Of(d.Month));
        Part("day-from-date", Primitive.Date, d => IntegerItem.Of(d.Day));
        Part("timezone-from-date", Primitive.Date, Zone, Atomic);
        Part("hours-from-time", Primitive.Time, d => IntegerItem.Of(d.Hour));
        Part("minutes-from-time", Primitive.Time, d => IntegerItem.Of(d.Minute));
        Part("seconds-from-time", Primitive.Time, d => new DecimalItem(d.SecondsWithFraction));
        Part("timezone-from-time", Primitive.Time, Zone, Atomic);

        void Length(string name, Func<DurationItem, NumericItem> get) => item(name, 1, 1, (c, a) =>
        {
            AtomicValue? v = a[0].EvalAtomic(c);
            if (v is null) return XdmValue.Empty;
            if (v.Primitive == Primitive.Untyped) v = Casting.Cast(v, AtomicType.Duration);
            return v is DurationItem d ? get(d) : throw WrongType(v, name);
        }, Numeric);

        Length("years-from-duration", d => IntegerItem.Of(d.Months / 12));
        Length("months-from-duration", d => IntegerItem.Of(d.Months % 12));
        Length("days-from-duration", d => IntegerItem.Of(d.Seconds.Truncate() / 86400));
        Length("hours-from-duration", d => IntegerItem.Of(d.Seconds.Truncate() / 3600 % 24));
        Length("minutes-from-duration", d => IntegerItem.Of(d.Seconds.Truncate() / 60 % 60));
        Length("seconds-from-duration", d => new DecimalItem(BigDecimal.Remainder(d.Seconds, new BigDecimal(60, 0))));

        item("dateTime", 2, 2, (c, a) =>
        {
            AtomicValue? x = a[0].EvalAtomic(c), y = a[1].EvalAtomic(c);
            if (x is null || y is null) return XdmValue.Empty;
            if (x.Primitive == Primitive.Untyped) x = Casting.Cast(x, AtomicType.Date);
            if (y.Primitive == Primitive.Untyped) y = Casting.Cast(y, AtomicType.Time);
            if (x is not DateTimeItem { Primitive: Primitive.Date } d) throw WrongType(x, "dateTime");
            if (y is not DateTimeItem { Primitive: Primitive.Time } t) throw WrongType(y, "dateTime");
            if (d.Offset is not null && t.Offset is not null && d.Offset != t.Offset)
                throw new XPathException("FORG0008", "The date and the time have different timezones.");
            return new DateTimeItem(AtomicType.DateTime, d.Year, d.Month, d.Day, t.Hour, t.Minute, t.Second, t.Nanosecond, d.Offset ?? t.Offset);
        }, Atomic);

        void Adjust(string name, AtomicType type) => item(name, 1, 2, (c, a) =>
        {
            AtomicValue? v = a[0].EvalAtomic(c);
            if (v is null) return XdmValue.Empty;
            if (v.Primitive == Primitive.Untyped) v = Casting.Cast(v, type);
            if (v is not DateTimeItem d || d.Primitive != type.Primitive) throw WrongType(v, name);
            int? offset = c.Env.ImplicitTimezone;
            if (a.Length == 2)
            {
                AtomicValue? z = a[1].EvalAtomic(c);
                if (z is null) offset = null;
                else if (z is DurationItem { Primitive: Primitive.DayTimeDuration } u && u.Seconds.IsInteger && BigInteger.Abs(u.Seconds.Unscaled) <= 14 * 3600 && (u.Seconds.Unscaled % 60).IsZero)
                    offset = (int)(u.Seconds.Unscaled / 60);
                else throw new XPathException("FODT0003", "Invalid timezone.");
            }
            return d.AdjustTo(offset);
        }, Atomic);
        Adjust("adjust-dateTime-to-timezone", AtomicType.DateTime);
        Adjust("adjust-date-to-timezone", AtomicType.Date);
        Adjust("adjust-time-to-timezone", AtomicType.Time);

        static DateTimeItem Now(Context c)
        {
            DateTimeOffset n = c.Env.Now.ToOffset(TimeSpan.FromMinutes(c.Env.ImplicitTimezone));
            return new DateTimeItem(AtomicType.DateTime, n.Year, n.Month, n.Day, n.Hour, n.Minute, n.Second, (int)(n.Ticks % 10_000_000) * 100, c.Env.ImplicitTimezone);
        }
        item("current-dateTime", 0, 0, (c, _) => Now(c), Atomic);
        item("current-date", 0, 0, (c, _) => Casting.Cast(Now(c), AtomicType.Date), Atomic);
        item("current-time", 0, 0, (c, _) => Casting.Cast(Now(c), AtomicType.Time), Atomic);
        item("implicit-timezone", 0, 0, (c, _) => DurationItem.OfSeconds(new BigDecimal(c.Env.ImplicitTimezone * 60, 0)), Atomic);
    }

    private static XPathException WrongType(AtomicValue v, string function) =>
        new("XPTY0004", "The function " + function + " does not accept a value of type " + v.Type + ".");

    // ---- arguments ----

    private static string ArgumentString(Item item) => item is XdmNode n ? n.StringValue
        : item is StringItem s ? s.Value
        : throw new XPathException("XPTY0004", "Expected xs:string, found " + ((AtomicValue)item).Type + ".");

    private static string Str(Context c, Expr[] a, int i) => a[i].EvalString(c) ?? "";

    private static string RequiredStr(Context c, Expr[] a, int i) =>
        a[i].EvalString(c) ?? throw new XPathException("XPTY0004", "Argument " + (i + 1) + " must not be empty.");

    // string-length() and normalize-space() without argument take string(.), whatever the type of the context item.
    private static string ContextualString(Context c, Expr[] a) =>
        a.Length != 0 ? a[0].EvalString(c) ?? "" : (c.Item ?? throw ContextItemExpr.NoFocus()).StringValue;

    private static XdmNode? Node(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        return v.Count switch
        {
            0 => null,
            1 when v[0] is XdmNode n => n,
            _ => throw new XPathException("XPTY0004", "Expected at most one node."),
        };
    }

    private static XdmNode Element(XdmValue v) => v is XdmNode { Kind: NodeKind.Element } n ? n : throw new XPathException("XPTY0004", "Expected one element.");

    private static QNameItem Qualified(AtomicValue v) => v as QNameItem ?? throw new XPathException("XPTY0004", "Expected xs:QName, found " + v.Type + ".");

    public const string CodepointCollation = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static void Collation(Context c, Expr[] a, int i)
    {
        if (a.Length > i && RequiredStr(c, a, i) != CodepointCollation)
            throw new XPathException("FOCH0002", "Only the codepoint collation is supported.");
    }

    private static NumericItem? OptionalNumber(AtomicValue? v) => v switch
    {
        null => null,
        NumericItem n => n,
        { Primitive: Primitive.Untyped } => (NumericItem)Casting.Cast(v, AtomicType.Double),
        _ => throw new XPathException("XPTY0004", "Expected a number, found " + v.Type + "."),
    };

    private static BigInteger ToInteger(AtomicValue v) => v switch
    {
        IntegerItem i => i.Value,
        { Primitive: Primitive.Untyped } => ((IntegerItem)Casting.Cast(v, AtomicType.Integer)).Value,
        _ => throw new XPathException("XPTY0004", "Expected xs:integer, found " + v.Type + "."),
    };

    private static XdmValue OnNumber(Context c, Expr[] a, Func<NumericItem, NumericItem> f) =>
        OptionalNumber(a[0].EvalAtomic(c)) is { } n ? f(n) : XdmValue.Empty;

    private static int Digits(Context c, Expr[] a)
    {
        if (a.Length < 2) return 0;
        AtomicValue v = a[1].EvalAtomic(c) ?? throw new XPathException("XPTY0004", "The precision must not be empty.");
        BigInteger i = ToInteger(v);
        return i > 1_000_000 ? 1_000_000 : i < -1_000_000 ? -1_000_000 : (int)i;
    }

    // ---- strings ----

    private static string StringOf(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        return v.Count switch
        {
            0 => "",
            1 => v[0].StringValue,
            _ => throw new XPathException("XPTY0004", "string() was called with a sequence of several items."),
        };
    }

    private static string Concat(Context c, Expr[] a)
    {
        var parts = new string[a.Length];
        for (int i = 0; i < a.Length; i++) parts[i] = a[i] is Literal { Value: StringItem s } ? s.Value : a[i].EvalAtomic(c)?.StringValue ?? "";
        return string.Concat(parts);
    }

    private static string StringJoin(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        string separator = a.Length > 1 ? RequiredStr(c, a, 1) : "";
        if (v.Count == 1) return v[0].StringValue;
        var sb = new StringBuilder();
        for (int i = 0, n = v.Count; i < n; i++)
        {
            if (i != 0) sb.Append(separator);
            sb.Append(v[i].StringValue);
        }
        return sb.ToString();
    }

    private static bool HasSurrogates(string s)
    {
        foreach (char ch in s)
            if (char.IsSurrogate(ch)) return true;
        return false;
    }

    private static int LengthInCodepoints(string s)
    {
        int n = s.Length;
        for (int i = 1; i < s.Length; i++)
            if (char.IsSurrogatePair(s[i - 1], s[i])) n--;
        return n;
    }

    private static string Substring(Context c, Expr[] a)
    {
        string s = Str(c, a, 0);
        double start = RoundedDouble(a[1].EvalAtomic(c), out double exact);
        double end = a.Length > 2 ? start + RoundedDouble(a[2].EvalAtomic(c), out _) : double.PositiveInfinity;
        // Positions p with p >= start and p < end; every comparison with NaN is false.
        if (double.IsNaN(start) || double.IsNaN(end) || s.Length == 0) return "";
        int length = LengthInCodepoints(s);
        // Saxon compares before it rounds: substring('b', 1.4) is empty there.
        if (exact > length) return "";
        int from = start <= 1 ? 0 : start > length ? length : (int)start - 1;
        int to = end > length ? length : end <= 1 ? 0 : (int)end - 1;
        if (to <= from) return "";
        if (length == s.Length) return from == 0 && to == length ? s : s.Substring(from, to - from);
        int i = UnitIndex(s, 0, from);
        return s.Substring(i, UnitIndex(s, i, to - from) - i);
    }

    private static int UnitIndex(string s, int start, int codepoints)
    {
        int i = start;
        for (; codepoints > 0; codepoints--) i += char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
        return i;
    }

    private static double RoundedDouble(AtomicValue? v, out double exact)
    {
        NumericItem n = OptionalNumber(v) ?? throw new XPathException("XPTY0004", "substring needs a number.");
        exact = n.ToDouble();
        return n is IntegerItem ? exact : Rounding.RoundDouble(exact);
    }

    private static string Translate(string s, string from, string to)
    {
        if (s.Length == 0 || from.Length == 0) return s;
        if (HasSurrogates(from) || HasSurrogates(to)) return TranslateCodepoints(s, from, to);
        StringBuilder? sb = null;
        for (int i = 0; i < s.Length; i++)
        {
            int at = from.IndexOf(s[i]);
            if (at < 0)
            {
                sb?.Append(s[i]);
                continue;
            }
            sb ??= new StringBuilder(s, 0, i, s.Length);
            if (at < to.Length) sb.Append(to[at]);
        }
        return sb?.ToString() ?? s;
    }

    private static string TranslateCodepoints(string s, string from, string to)
    {
        List<int> source = Codepoints(from), target = Codepoints(to);
        var sb = new StringBuilder(s.Length);
        foreach (int cp in Codepoints(s))
        {
            int at = source.IndexOf(cp);
            if (at < 0) AppendCodepoint(sb, cp);
            else if (at < target.Count) AppendCodepoint(sb, target[at]);
        }
        return sb.ToString();
    }

    private static List<int> Codepoints(string s)
    {
        var list = new List<int>(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                list.Add(char.ConvertToUtf32(s[i], s[i + 1]));
                i++;
            }
            else
            {
                list.Add(s[i]);
            }
        }
        return list;
    }

    private static void AppendCodepoint(StringBuilder sb, int cp)
    {
        if (cp > 0xFFFF) sb.Append(char.ConvertFromUtf32(cp)); else sb.Append((char)cp);
    }

    private static XdmValue StringToCodepoints(Context c, Expr[] a)
    {
        string s = Str(c, a, 0);
        c.Env.Spend(s.Length);
        var r = new SequenceBuilder();
        foreach (int cp in Codepoints(s)) r.Add(IntegerItem.Of(cp));
        return r.ToValue();
    }

    private static string CodepointsToString(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        var sb = new StringBuilder(v.Count);
        for (int i = 0, n = v.Count; i < n; i++)
        {
            BigInteger cp = ToInteger(Expr.Atomize(v[i]));
            if (!(cp == 9 || cp == 10 || cp == 13 || (cp >= 0x20 && cp <= 0xD7FF) || (cp >= 0xE000 && cp <= 0xFFFD) || (cp >= 0x10000 && cp <= 0x10FFFF)))
                throw new XPathException("FOCH0001", "The codepoint " + cp + " is not an XML character.");
            AppendCodepoint(sb, (int)cp);
        }
        return sb.ToString();
    }

    private static string NormalizeUnicode(Context c, Expr[] a)
    {
        string s = Str(c, a, 0);
        string form = a.Length > 1 ? Casting.Trim(RequiredStr(c, a, 1)).ToUpperInvariant() : "NFC";
        return form switch
        {
            "" => s,
            "NFC" => s.Normalize(NormalizationForm.FormC),
            "NFD" => s.Normalize(NormalizationForm.FormD),
            "NFKC" => s.Normalize(NormalizationForm.FormKC),
            "NFKD" => s.Normalize(NormalizationForm.FormKD),
            _ => throw new XPathException("FOCH0003", "Unknown normalization form " + form + "."),
        };
    }

    private static string Percent(string s, Func<char, bool> keep)
    {
        var sb = new StringBuilder(s.Length);
        foreach (byte b in Encoding.UTF8.GetBytes(s))
        {
            if (b < 0x80 && keep((char)b)) sb.Append((char)b);
            else sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    // ---- regular expressions ----

    /// <summary>Holds the compiled expression when pattern and flags are literals, which is nearly always so.</summary>
    private sealed class RegexUser
    {
        private readonly int _pattern, _flags;
        private GuardedRegex? _fixed;

        public RegexUser(Expr[] args, int pattern, int flags)
        {
            _pattern = pattern;
            _flags = flags;
            IsFixed = args.Length > pattern && args[pattern] is Literal { Value: StringItem } && (args.Length <= flags || args[flags] is Literal { Value: StringItem });
        }

        private bool IsFixed { get; }

        private GuardedRegex Get(Context c, Expr[] a)
        {
            if (_fixed is not null) return _fixed;
            GuardedRegex r = RegexTranslator.Get(RequiredStr(c, a, _pattern), a.Length > _flags ? RequiredStr(c, a, _flags) : "");
            if (IsFixed) _fixed = r;
            return r;
        }

        private static void RefuseEmptyMatch(Regex r)
        {
            if (r.IsMatch("")) throw new XPathException("FORX0003", "The regular expression matches the empty string.");
        }

        public bool Matches(Context c, Expr[] a)
        {
            string s = Str(c, a, 0);
            return Get(c, a).Run(r => r.IsMatch(s), c.Env);
        }

        public string Replace(Context c, Expr[] a)
        {
            string s = Str(c, a, 0);
            GuardedRegex regex = Get(c, a);
            string replacement = RequiredStr(c, a, 2);
            bool literal = a.Length > 3 && RequiredStr(c, a, 3).IndexOf('q') >= 0;
            return regex.Run(r =>
            {
                RefuseEmptyMatch(r);
                return RegexTranslator.Replace(r, s, replacement, literal);
            }, c.Env);
        }

        public XdmValue Tokenize(Context c, Expr[] a)
        {
            string s = Str(c, a, 0);
            if (s.Length == 0) return XdmValue.Empty;
            return Get(c, a).Run(r =>
            {
                RefuseEmptyMatch(r);
                var tokens = new SequenceBuilder();
                int from = 0;
                for (Match m = r.Match(s); m.Success; m = m.NextMatch())
                {
                    tokens.Add(new StringItem(s.Substring(from, m.Index - from)));
                    from = m.Index + m.Length;
                }
                tokens.Add(new StringItem(s.Substring(from)));
                return tokens.ToValue();
            }, c.Env);
        }
    }

    private static XdmValue TokenizeSpace(Context c, Expr[] a)
    {
        string s = Casting.NormalizeSpace(Str(c, a, 0));
        if (s.Length == 0) return XdmValue.Empty;
        var tokens = new SequenceBuilder();
        foreach (string part in s.Split(' ')) tokens.Add(new StringItem(part));
        return tokens.ToValue();
    }

    // ---- numbers and aggregates ----

    private static XdmValue Number(Context c, Expr[] a)
    {
        AtomicValue? v = a[0].EvalAtomic(c);
        if (v is null) return DoubleItem.NaN;
        return v is DoubleItem ? v : Casting.TryCast(v, AtomicType.Double, out _) ?? DoubleItem.NaN;
    }

    private static XdmValue Sum(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        if (v.Count != 0) return Total(c, v);
        if (a.Length == 1) return IntegerItem.Of(0);
        return a[1].EvalAtomic(c) ?? XdmValue.Empty;
    }

    private static bool IsNaN(AtomicValue v) => v is DoubleItem or FloatItem && double.IsNaN(((NumericItem)v).ToDouble());

    // Saxon stops at the first NaN in avg, max and min, so that text after it cannot cause an error; sum goes on.
    private static AtomicValue Total(Context c, XdmValue v, bool stopAtNaN = false)
    {
        int n = v.Count;
        c.Env.Spend(n);
        AtomicValue total = Summand(v[0]);
        for (int i = 1; i < n && !(stopAtNaN && IsNaN(total)); i++)
        {
            AtomicValue next = Summand(v[i]);
            if (total is NumericItem != next is NumericItem || total is DurationItem && total.Primitive != next.Primitive)
                throw new XPathException("FORG0006", "sum and avg need values of one kind.");
            total = Arithmetic.Compute(total, next, ArithmeticOp.Add, c.Env);
        }
        return total;
    }

    private static AtomicValue Summand(Item item)
    {
        AtomicValue a = Expr.Atomize(item);
        if (a.Primitive == Primitive.Untyped) return Casting.Cast(a, AtomicType.Double);
        if (a is NumericItem or DurationItem && a.Primitive != Primitive.Duration) return a;
        throw new XPathException("FORG0006", "sum and avg do not accept a value of type " + a.Type + ".");
    }

    private static XdmValue Average(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        return v.Count == 0 ? v : Arithmetic.Compute(Total(c, v, stopAtNaN: true), IntegerItem.Of(v.Count), ArithmeticOp.Divide, c.Env);
    }

    private static XdmValue Extreme(XdmValue v, Env env, int sign)
    {
        int n = v.Count;
        if (n == 0) return v;
        env.Spend(n);
        AtomicValue? best = null;
        bool anyDouble = false, anyFloat = false;
        for (int i = 0; i < n; i++)
        {
            AtomicValue a = Expr.Atomize(v[i]);
            if (a.Primitive == Primitive.Untyped) a = Casting.Cast(a, AtomicType.Double);
            else if (a.Primitive == Primitive.AnyUri) a = new StringItem(a.StringValue);
            anyDouble |= a is DoubleItem;
            anyFloat |= a is FloatItem;
            if (IsNaN(a) && best is null or NumericItem) return a;
            if (best is null)
            {
                if (a is QNameItem || a.Primitive == Primitive.Duration || a is DateTimeItem && a.Primitive >= Primitive.GYear) throw new XPathException("FORG0006", "max and min need ordered values.");
                best = a;
                continue;
            }
            if (!(best is NumericItem && a is NumericItem) && best.GetType() != a.GetType())
            {
                throw new XPathException("FORG0006", "max and min need values of one kind.");
            }
            if (Comparison.Value(a, best, sign > 0 ? CompareOp.Gt : CompareOp.Lt, env)) best = a;
        }
        if (best is NumericItem number)
        {
            if (anyDouble && number is not DoubleItem) return new DoubleItem(number.ToDouble());
            if (anyFloat && !anyDouble && number is not FloatItem) return new FloatItem((float)number.ToDouble());
        }
        return best!;
    }

    // ---- sequences ----

    private static XdmValue DistinctValues(Context c, Expr[] a)
    {
        Collation(c, a, 1);
        XdmValue v = Expr.Atomize(a[0].Eval(c));
        int n = v.Count;
        if (n < 2) return v;
        c.Env.Spend(n);
        var result = new SequenceBuilder();
        var strings = new HashSet<string>();
        var others = new List<AtomicValue>();
        for (int i = 0; i < n; i++)
        {
            var item = (AtomicValue)v[i];
            if (item is StringItem s)
            {
                if (strings.Add(s.Value)) result.Add(item);
                continue;
            }
            bool known = false;
            c.Env.Spend(others.Count);
            foreach (AtomicValue o in others)
                if (Comparison.SameValue(o, item, c.Env, nanEqual: true)) { known = true; break; }
            if (known) continue;
            others.Add(item);
            result.Add(item);
        }
        return result.ToValue();
    }

    private static XdmValue IndexOf(Context c, Expr[] a)
    {
        Collation(c, a, 2);
        XdmValue v = a[0].Eval(c);
        AtomicValue search = a[1].EvalAtomic(c) ?? throw new XPathException("XPTY0004", "index-of needs a value to look for.");
        var result = new SequenceBuilder();
        c.Env.Spend(v.Count);
        for (int i = 0, n = v.Count; i < n; i++)
            if (Comparison.SameValue(Expr.Atomize(v[i]), search, c.Env, nanEqual: false)) result.Add(IntegerItem.Of(i + 1));
        return result.ToValue();
    }

    private static XdmValue Reverse(Context c, XdmValue v)
    {
        int n = v.Count;
        if (n < 2) return v;
        c.Env.Spend(n);
        var items = new Item[n];
        for (int i = 0; i < n; i++) items[n - 1 - i] = v[i];
        return new ItemList(items, n);
    }

    private static XdmValue Slice(Context c, XdmValue v, int from, int to)
    {
        int n = v.Count;
        if (to > n) to = n;
        if (from <= 0 && to == n) return v;
        if (from < 0) from = 0;
        var r = new SequenceBuilder();
        if (to > from) c.Env.Spend(to - from);
        for (int i = from; i < to; i++) r.Add(v[i]);
        return r.ToValue();
    }

    private static XdmValue Subsequence(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        double start = RoundedDouble(a[1].EvalAtomic(c), out double exact);
        double end = a.Length > 2 ? start + RoundedDouble(a[2].EvalAtomic(c), out _) : double.PositiveInfinity;
        if (double.IsNaN(start) || double.IsNaN(end)) return XdmValue.Empty;
        int n = v.Count;
        int from = start <= 1 ? 0 : start > n ? n : (int)start - 1;
        int to = end > n ? n : end <= 1 ? 0 : (int)end - 1;
        return Slice(c, v, from, to);
    }

    private static XdmValue InsertBefore(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c), insert = a[2].Eval(c);
        BigInteger at = ToInteger(a[1].EvalAtomic(c) ?? throw new XPathException("XPTY0004", "insert-before needs a position."));
        int n = v.Count;
        int before = at < 1 ? 0 : at > n ? n : (int)at - 1;
        c.Env.Spend(n);
        var r = new SequenceBuilder();
        for (int i = 0; i < before; i++) r.Add(v[i]);
        r.AddRange(insert);
        for (int i = before; i < n; i++) r.Add(v[i]);
        return r.ToValue();
    }

    private static XdmValue Remove(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        BigInteger at = ToInteger(a[1].EvalAtomic(c) ?? throw new XPathException("XPTY0004", "remove needs a position."));
        if (at < 1 || at > v.Count) return v;
        c.Env.Spend(v.Count);
        var r = new SequenceBuilder();
        for (int i = 0, n = v.Count; i < n; i++)
            if (i + 1 != at) r.Add(v[i]);
        return r.ToValue();
    }

    private static bool DeepEqual(XdmValue a, XdmValue b, Env env)
    {
        int n = a.Count;
        if (n != b.Count) return false;
        env.Spend(n);
        for (int i = 0; i < n; i++)
        {
            Item x = a[i], y = b[i];
            if (x is XdmNode p && y is XdmNode q ? !DeepEqualNodes(p, q, env)
                : x is not AtomicValue v || y is not AtomicValue w || !Comparison.SameValue(v, w, env, nanEqual: true)) return false;
        }
        return true;
    }

    private static bool DeepEqualNodes(XdmNode a, XdmNode b, Env env)
    {
        env.Spend(1);
        if (a.Kind != b.Kind || !a.Name.Matches(b.Name)) return false;
        if (a.Kind is not (NodeKind.Element or NodeKind.Document)) return a.StringValue == b.StringValue;
        if (a.Attributes.Length != b.Attributes.Length) return false;
        foreach (XdmNode x in a.Attributes)
        {
            bool found = false;
            foreach (XdmNode y in b.Attributes)
                if (x.Name.Matches(y.Name)) { found = x.StringValue == y.StringValue; break; }
            if (!found) return false;
        }
        Env.EnsureStack();
        XdmNode? p = Significant(a.FirstChild), q = Significant(b.FirstChild);
        while (p is not null && q is not null)
        {
            if (!DeepEqualNodes(p, q, env)) return false;
            p = Significant(p.NextSibling);
            q = Significant(q.NextSibling);
        }
        return p is null && q is null;
    }

    private static XdmNode? Significant(XdmNode? n)
    {
        while (n is not null && n.Kind is NodeKind.Comment or NodeKind.ProcessingInstruction) n = n!.NextSibling;
        return n;
    }

    // ---- nodes ----

    private static bool Lang(Context c, Expr[] a)
    {
        string test = Str(c, a, 0);
        XdmValue v = a.Length > 1 ? a[1].Eval(c) : c.Item ?? throw ContextItemExpr.NoFocus();
        if (v is not XdmNode start) throw new XPathException("XPTY0004", "lang needs one node.");
        for (XdmNode? n = start; n is not null; n = n.Parent)
        {
            foreach (XdmNode at in n.Attributes)
            {
                if (at.Name.Local != "lang" || at.Name.Namespace != "http://www.w3.org/XML/1998/namespace") continue;
                string lang = at.StringValue;
                return lang.StartsWith(test, StringComparison.OrdinalIgnoreCase) && (lang.Length == test.Length || lang[test.Length] == '-');
            }
        }
        return false;
    }

    private static XdmValue Id(Context c, Expr[] a)
    {
        var wanted = new HashSet<string>();
        XdmValue v = a[0].Eval(c);
        for (int i = 0; i < v.Count; i++)
            foreach (string s in Casting.NormalizeSpace(ArgumentString(v[i])).Split(' ')) wanted.Add(s);
        XdmValue at = a.Length > 1 ? a[1].Eval(c) : c.Item ?? throw ContextItemExpr.NoFocus();
        if (at is not XdmNode node) throw new XPathException("XPTY0004", "id needs one node.");
        var r = new SequenceBuilder();
        // Without a DTD only xml:id makes an identifier.
        foreach (XdmNode e in node.Document.Elements)
            foreach (XdmNode x in e.Attributes)
                if (x.Name.Local == "id" && x.Name.Namespace == "http://www.w3.org/XML/1998/namespace" && wanted.Remove(Casting.NormalizeSpace(x.StringValue))) r.Add(e);
        return r.ToValue();
    }

    private static XdmValue Doc(Context c, Expr[] a)
    {
        XdmValue v = a[0].Eval(c);
        var r = new SequenceBuilder();
        for (int i = 0; i < v.Count; i++)
        {
            string uri = ArgumentString(v[i]);
            if (c.Env.LoadDocument is null) throw new XPathException("FODC0002", "The document " + Casting.Shorten(uri) + " is not available.");
            r.Add(c.Env.LoadDocument(uri).Root);
        }
        return r.ToDocumentOrder();
    }
}
