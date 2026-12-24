using System.Text;
using System.Text.Json;

namespace EveryInvoice.Differential;

/// <summary>Random XPath expressions over small documents, aware enough of types that most of them have a value.</summary>
internal sealed class ExpressionGenerator
{
    private readonly Random _r;
    private readonly List<string> _variables = new();
    private int _names;

    private ExpressionGenerator(Random r) => _r = r;

    public static void Run(string output, int count, int seed)
    {
        var random = new Random(seed);
        using var w = new StreamWriter(output);
        for (int i = 0; i < count; i += 20)
        {
            var g = new ExpressionGenerator(random);
            var line = new List<string> { g.Document() };
            for (int k = 0; k < 20; k++) line.Add(g.Any(1 + random.Next(4)));
            w.WriteLine(JsonSerializer.Serialize(line));
        }
    }

    private string Pick(params string[] s) => s[_r.Next(s.Length)];
    private bool Chance(int percent) => _r.Next(100) < percent;

    private static readonly string[] Texts =
    {
        "", "1", "2", "10", "1.5", "2.50", "-3", "0.005", "1.005", "2.675", "100.00", "1e3", "NaN", "abc", "b", "A", "a b", " x ", "true", "false", "2024-01-31", "2024-02-29",
        "12:30:00", "2024-01-31T10:00:00Z", "\u00DF", "\u00E9", "0", "007", "INF", "-0.5", "-0.00", "-0", "+0", "0E0", "-0e0", "12345678901234567890.123",
    };

    private string Document()
    {
        var sb = new StringBuilder("<r xmlns:p=\"urn:p\">");
        int n = 2 + _r.Next(6);
        for (int i = 0; i < n; i++) Element(sb, 0);
        return sb.Append("</r>").ToString();
    }

    private void Element(StringBuilder sb, int depth)
    {
        string name = Pick("a", "b", "c", "p:a", "p:d");
        sb.Append('<').Append(name);
        if (Chance(40)) sb.Append(" x=\"").Append(Pick(Texts)).Append('"');
        if (Chance(20)) sb.Append(" y=\"").Append(Pick(Texts)).Append('"');
        sb.Append('>');
        if (depth < 3 && Chance(45))
        {
            int n = 1 + _r.Next(3);
            for (int i = 0; i < n; i++)
            {
                if (Chance(15)) sb.Append("\n  ");
                if (Chance(8)) sb.Append("<!--n-->");
                if (Chance(5)) sb.Append("<?pi d?>");
                Element(sb, depth + 1);
            }
        }
        else
        {
            sb.Append(Pick(Texts));
        }
        sb.Append("</").Append(name).Append('>');
    }

    private string Any(int d) => _r.Next(8) switch
    {
        0 or 1 => Bool(d),
        2 or 3 => Number(d),
        4 => Str(d),
        5 => Nodes(d),
        6 => Sequence(d),
        _ => Date(d),
    };

    private string Integer() => Pick("0", "1", "2", "3", "7", "10", "-1", "100", "12345678901234567890");
    private string Decimal() => Pick("0.0", "0.5", "1.5", "2.5", "-2.5", "0.005", "1.005", "2.675", "0.1", "0.3", "100.10", "33.333", "-0.5", "1234567.891", "0.00000000001");
    private string Double() => Pick("0e0", "1e0", "2.5e0", "-2.5e0", "1e-7", "1e6", "123456.789e0", "0.1e0", "1.005e2", "1e300", "xs:double('NaN')", "xs:double('INF')", "-0e0", "4.35e0", "xs:float(1.1)");
    private string Text() => "'" + Pick(Texts) + "'";

    private string Number(int d)
    {
        if (d <= 0) return _r.Next(4) switch { 0 => Integer(), 1 => Decimal(), 2 => Double(), _ => Pick("count(//a)", "string-length(/r)", "number(//a[1])", "xs:decimal('100.005')") };
        string a = Number(d - 1);
        return _r.Next(17) switch
        {
            0 => $"({a} + {Number(d - 1)})",
            1 => $"({a} - {Number(d - 1)})",
            2 => $"({a} * {Number(d - 1)})",
            3 => $"({a} div {Number(d - 1)})",
            4 => $"({a} mod {Number(d - 1)})",
            5 => $"({a} idiv {Number(d - 1)})",
            6 => $"round({a})",
            7 => $"round({a}, {Pick("0", "1", "2", "-1")})",
            8 => $"round-half-to-even({a}, {Pick("0", "1", "2", "3", "-1")})",
            9 => $"{Pick("floor", "ceiling", "abs")}({a})",
            10 => $"{Pick("sum", "count", "max", "min", "avg")}({Sequence(d - 1)})",
            11 => $"xs:decimal({a})",
            12 => $"xs:integer({a})",
            13 => $"number({Str(d - 1)})",
            14 => $"-({a})",
            15 => $"{Pick("sum", "avg", "max", "min")}({Nodes(d - 1)}/xs:decimal(.))",
            _ => $"(if ({Bool(d - 1)}) then {a} else {Number(d - 1)})",
        };
    }

    private string Str(int d)
    {
        if (d <= 0) return Chance(30) ? Pick("string(/r/a[1])", "string((//@x)[1])", "name(/r/*[1])", "local-name(/r/*[2])") : Text();
        string a = Str(d - 1);
        return _r.Next(18) switch
        {
            0 => $"concat({a}, {Any(d - 1)})",
            1 => $"substring({a}, {Number(d - 1)})",
            2 => $"substring({a}, {Number(d - 1)}, {Number(d - 1)})",
            3 => $"normalize-space({a})",
            4 => $"upper-case({a})",
            5 => $"lower-case({a})",
            6 => $"translate({a}, 'ab1.', 'xy')",
            7 => $"substring-before({a}, {Str(d - 1)})",
            8 => $"substring-after({a}, {Str(d - 1)})",
            9 => $"string-join({Nodes(d - 1)}/string(), ',')",
            10 => $"string({Number(d - 1)})",
            11 => $"replace({a}, '{Regex()}', '{Pick("", "x", "$0$0", "[$1]", "\\$")}')",
            12 => $"xs:string({Any(d - 1)})",
            13 => $"string-join(for $c in string-to-codepoints({a}) return string($c), ' ')",
            14 => $"codepoints-to-string(reverse(string-to-codepoints({a})))",
            15 => $"string-join(tokenize({a}, '{Regex()}'), '|')",
            16 => $"string({Date(d - 1)})",
            _ => a,
        };
    }

    private string Regex() => Pick("a", "[0-9]+", "\\d", "\\s+", "^.", ".$", "(a|b)", "\\.", "[^a-z]", "\\w", "\\W", "\\i\\c*", "[a-z-[b]]", "\\p{Lu}", "\\P{L}", "a?b", ".{2}", "(.)(.)", "x*", "[\\s\\d]", "$", "\\S", "^\\s*$");

    private string Name() => Pick("a", "b", "c", "p:a", "p:d", "*", "p:*", "*:a", "node()", "text()", "comment()", "element()", "element(a)");

    private string Step(int d)
    {
        string axis = Chance(65) ? "" : Pick("child::", "descendant::", "self::", "descendant-or-self::", "parent::", "ancestor::", "ancestor-or-self::", "following-sibling::", "preceding-sibling::", "following::", "preceding::");
        string s = Chance(12) ? Pick("@x", "@*", "..", ".") : axis + Name();
        if (d > 0 && Chance(35)) s += "[" + Predicate(d - 1) + "]";
        if (d > 0 && Chance(8)) s += "[" + Predicate(d - 1) + "]";
        return s;
    }

    private string Predicate(int d) => _r.Next(9) switch
    {
        0 => Pick("1", "2", "last()", "position() = 1", "position() > 1", "last() - 1", "position() mod 2 = 0"),
        1 => Pick("@x", "*", "not(*)", "text()", "../a", "@x = @y", ". = ../a", "string-length() > 1", "normalize-space()"),
        2 => $". = {Text()}",
        3 => $"@x = {Text()}",
        4 => $"@x > {Integer()}",
        5 => Number(d),
        6 => Nodes(d),
        7 => $". = ({Text()}, {Text()})",
        _ => Bool(d),
    };

    private string Nodes(int d)
    {
        if (d <= 0) return Pick("//a", "/r/*", "//@x", "//p:a", "/r/a", "//b", "//text()", "/r", "//*");
        switch (_r.Next(9))
        {
            case 0: return $"({Nodes(d - 1)} | {Nodes(d - 1)})";
            case 1: return $"({Nodes(d - 1)} intersect {Nodes(d - 1)})";
            case 2: return $"({Nodes(d - 1)} except {Nodes(d - 1)})";
            case 3: return $"({Nodes(d - 1)})[{Predicate(d - 1)}]";
            case 4: return $"{Nodes(d - 1)}/{Step(d - 1)}";
            case 5: return $"{Nodes(d - 1)}//{Step(d - 1)}";
            default:
            {
                string s = Pick("/r", "//a", "", "//*");
                int n = 1 + _r.Next(3);
                for (int i = 0; i < n; i++) s += (i > 0 && Chance(20) ? "//" : "/") + Step(d - 1);
                return s;
            }
        }
    }

    // One "for" or quantified variable around a body that may use it.
    private string Bind(int d, string format, Func<string, string> body)
    {
        string input = Sequence(d - 1), v = "$v" + ++_names;
        _variables.Add(v);
        string b = body(v);
        _variables.Remove(v);
        return string.Format(format, v, input, b);
    }

    private string Sequence(int d)
    {
        if (_variables.Count != 0 && Chance(15)) return _variables[_r.Next(_variables.Count)];
        if (d <= 0) return Pick("()", "(1, 2, 3)", "(1, 2.5, 3e0)", "(0e0, -0e0, 0)", "('a', 'b', 'a')", "//a", "//@x", "(1 to 4)", "(//a, //b)", "data(//b)");
        return _r.Next(10) switch
        {
            0 => $"({Number(d - 1)}, {Number(d - 1)})",
            1 => $"({Str(d - 1)}, {Str(d - 1)}, {Str(d - 1)})",
            2 => $"distinct-values({Sequence(d - 1)})",
            3 => $"{Pick("reverse", "data", "unordered")}({Sequence(d - 1)})",
            4 => $"subsequence({Sequence(d - 1)}, {Number(d - 1)}, {Number(d - 1)})",
            5 => $"index-of({Sequence(d - 1)}, {Any(d - 1)})",
            6 => Bind(d, "(for {0} in {1} return {2})", v => Chance(50) ? $"({v}, {Any(d - 1)})" : Any(d - 1)),
            7 => $"({Pick("0", "1", "2", "count(//b)")} to {Pick("3", "5", "0")})",
            8 => $"tokenize({Str(d - 1)}, '{Regex()}')",
            _ => Nodes(d - 1),
        };
    }

    private string Date(int d)
    {
        string date = Pick("xs:date('2024-01-31')", "xs:date('2024-02-29Z')", "xs:date('2023-12-31+02:00')", "xs:date('2000-02-28')", "xs:date(//a[1])");
        string dateTime = Pick("xs:dateTime('2024-01-31T10:00:00')", "xs:dateTime('2024-02-29T23:59:59.5Z')", "xs:dateTime('2023-12-31T24:00:00-05:00')");
        string duration = Pick("xs:dayTimeDuration('P1DT2H')", "xs:dayTimeDuration('-PT36H1.5S')", "xs:yearMonthDuration('P1Y1M')", "xs:yearMonthDuration('-P13M')", "xs:dayTimeDuration('PT0S')");
        return _r.Next(10) switch
        {
            0 => date,
            1 => dateTime,
            2 => $"({date} + {duration})",
            3 => $"({dateTime} - {duration})",
            4 => $"({date} - {date})",
            5 => $"({duration} * {Number(0)})",
            6 => $"({duration} div {Pick("2", "0.5", "3")})",
            7 => $"{Pick("year-from-date", "month-from-date", "day-from-date", "timezone-from-date")}({date})",
            8 => $"adjust-date-to-timezone({date}, {Pick("xs:dayTimeDuration('PT5H')", "()")})",
            _ => duration,
        };
    }

    private string Bool(int d)
    {
        if (d <= 0) return Pick("true()", "false()", "//a = '1'", "/r/a", "exists(//b)", "empty(//@y)", "//a = //b", "//@x > 1");
        string op = Pick("=", "!=", "<", "<=", ">", ">="), value = Pick("eq", "ne", "lt", "le", "gt", "ge");
        return _r.Next(18) switch
        {
            0 => $"({Number(d - 1)} {op} {Number(d - 1)})",
            1 => $"({Str(d - 1)} {op} {Str(d - 1)})",
            2 => Chance(50) ? $"({Nodes(d - 1)} {op} {Number(d - 1)})" : $"(//@x[. castable as xs:double] {op} {Number(d - 1)})",
            3 => $"({Nodes(d - 1)} {op} {Str(d - 1)})",
            4 => $"({Sequence(d - 1)} {op} {Sequence(d - 1)})",
            5 => $"({Number(d - 1)} {value} {Number(d - 1)})",
            6 => $"({Date(d - 1)} {op} {Date(d - 1)})",
            7 => $"({Bool(d - 1)} and {Bool(d - 1)})",
            8 => $"({Bool(d - 1)} or {Bool(d - 1)})",
            9 => $"not({Bool(d - 1)})",
            10 => $"{Pick("contains", "starts-with", "ends-with")}({Str(d - 1)}, {Str(d - 1)})",
            11 => $"matches({Str(d - 1)}, '{Regex()}')",
            12 => Bind(d, "(" + Pick("some", "every") + " {0} in {1} satisfies {2})", v => Chance(50) ? $"{v} {op} {Any(0)}" : Bool(d - 1)),
            13 => $"({Any(d - 1)} castable as xs:{Pick("integer", "decimal", "date", "double", "boolean", "string", "dateTime", "NCName", "int")})",
            14 => $"({Any(d - 1)} instance of {Pick("xs:integer", "xs:decimal", "xs:string", "node()", "element()", "xs:double+", "item()*", "empty-sequence()", "xs:untypedAtomic")})",
            15 => $"deep-equal({Sequence(d - 1)}, {Sequence(d - 1)})",
            16 => $"boolean({Any(d - 1)})",
            _ => $"exists({Nodes(d - 1)})",
        };
    }
}
