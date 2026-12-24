using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EveryInvoice.Validation.XPath;

/// <summary>Translates XPath regular expressions (XML Schema syntax plus anchors, reluctant quantifiers and back
/// references) into .NET ones, and refuses what the XPath syntax does not allow.</summary>
internal sealed class RegexTranslator
{
    private const int MaxCached = 500;
    private static readonly ConcurrentDictionary<string, GuardedRegex> s_cache = new();

    public static GuardedRegex Get(string pattern, string flags)
    {
        string key = flags + "/" + pattern;
        if (s_cache.TryGetValue(key, out GuardedRegex? known)) return known;
        GuardedRegex regex = Create(pattern, flags);
        // Patterns can be built from document text, so the cache must not grow without end.
        if (s_cache.Count >= MaxCached) s_cache.Clear();
        s_cache[key] = regex;
        return regex;
    }

    private static GuardedRegex Create(string pattern, string flags)
    {
        bool dotAll = false, multiline = false, ignoreCase = false, extended = false, literal = false;
        foreach (char f in flags)
        {
            switch (f)
            {
                case 's': dotAll = true; break;
                case 'm': multiline = true; break;
                case 'i': ignoreCase = true; break;
                case 'x': extended = true; break;
                case 'q': literal = true; break;
                default: throw new XPathException("FORX0001", "Invalid regular expression flag: " + f);
            }
        }
        string translated = literal
            ? Regex.Escape(pattern)
            : new RegexTranslator(extended ? RemoveWhitespace(pattern) : pattern, dotAll, multiline).Translate();
        RegexOptions options = RegexOptions.CultureInvariant;
        if (ignoreCase) options |= RegexOptions.IgnoreCase;
        try
        {
            return new GuardedRegex(translated, options);
        }
        catch (ArgumentException e)
        {
            throw new XPathException("FORX0002", "Invalid regular expression \"" + pattern + "\": " + e.Message);
        }
    }

    // Flag x: white space outside character classes does not count.
    private static string RemoveWhitespace(string p)
    {
        var sb = new StringBuilder(p.Length);
        int depth = 0;
        for (int i = 0; i < p.Length; i++)
        {
            char c = p[i];
            if (c == '\\' && i + 1 < p.Length) { sb.Append(c).Append(p[++i]); continue; }
            if (c == '[') depth++;
            else if (c == ']' && depth > 0) depth--;
            else if (depth == 0 && Casting.IsXmlSpace(c)) continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    private const int MaxNesting = 200;

    private readonly string _p;
    private readonly bool _dotAll, _multiline;
    private readonly StringBuilder _out = new();
    private readonly List<int> _openGroups = new();
    private int _i;
    private int _groups;

    private RegexTranslator(string pattern, bool dotAll, bool multiline)
    {
        _p = pattern;
        _dotAll = dotAll;
        _multiline = multiline;
    }

    private XPathException Error(string why) => new("FORX0002", "Invalid regular expression \"" + _p + "\": " + why);

    private const string AnySurrogatePair = "[\\uD800-\\uDBFF][\\uDC00-\\uDFFF]";

    private string Translate()
    {
        bool canRepeat = false;
        while (_i < _p.Length)
        {
            char c = _p[_i];
            switch (c)
            {
                case '|':
                    _out.Append('|');
                    _i++;
                    canRepeat = false;
                    continue;
                case '(':
                    if (_openGroups.Count >= MaxNesting) throw Error("too many nested groups");
                    _i++;
                    if (_i + 1 < _p.Length && _p[_i] == '?' && _p[_i + 1] == ':')
                    {
                        _out.Append("(?:");
                        _openGroups.Add(0);
                        _i += 2;
                    }
                    else
                    {
                        _out.Append('(');
                        _openGroups.Add(++_groups);
                    }
                    canRepeat = false;
                    continue;
                case ')':
                    if (_openGroups.Count == 0) throw Error("unmatched )");
                    _openGroups.RemoveAt(_openGroups.Count - 1);
                    _out.Append(')');
                    _i++;
                    canRepeat = true;
                    continue;
                case '*':
                case '+':
                case '?':
                    if (!canRepeat) throw Error("nothing to repeat before " + c);
                    _out.Append(c);
                    _i++;
                    Reluctant();
                    canRepeat = false;
                    continue;
                case '{':
                    if (!canRepeat) throw Error("nothing to repeat before {");
                    Quantity();
                    Reluctant();
                    canRepeat = false;
                    continue;
                case '^':
                    _out.Append(_multiline ? "(?:(?<![\\s\\S])|(?<=\\n)(?=[\\s\\S]))" : "\\A");
                    _i++;
                    canRepeat = true;
                    continue;
                case '$':
                    _out.Append(_multiline ? "(?=\\n|\\z)" : "\\z");
                    _i++;
                    canRepeat = true;
                    continue;
                case '.':
                    _out.Append("(?:").Append(AnySurrogatePair).Append(_dotAll ? "|[\\s\\S])" : "|[^\\n\\r])");
                    _i++;
                    canRepeat = true;
                    continue;
                case '[':
                    _i++;
                    AppendClass(ParseClass(0));
                    canRepeat = true;
                    continue;
                case ']':
                case '}':
                    throw Error("unescaped " + c);
                case '\\':
                    if (_i + 1 >= _p.Length) throw Error("a backslash at the end");
                    if (_p[_i + 1] is >= '1' and <= '9')
                    {
                        BackReference();
                    }
                    else
                    {
                        int single = Escape(out CharClass? set);
                        if (set is null) AppendLiteral(single); else AppendClass(set);
                    }
                    canRepeat = true;
                    continue;
                default:
                    AppendLiteral(NextCodepoint());
                    canRepeat = true;
                    continue;
            }
        }
        if (_openGroups.Count != 0) throw Error("missing )");
        return _out.ToString();
    }

    private void Reluctant()
    {
        if (_i < _p.Length && _p[_i] == '?') { _out.Append('?'); _i++; }
    }

    private void Quantity()
    {
        int end = _p.IndexOf('}', _i);
        if (end < 0) throw Error("missing }");
        string body = _p.Substring(_i + 1, end - _i - 1);
        int comma = body.IndexOf(',');
        string min = comma < 0 ? body : body.Substring(0, comma);
        string max = comma < 0 ? "" : body.Substring(comma + 1);
        if (!Digits(min) || (max.Length != 0 && !Digits(max))) throw Error("bad quantity {" + body + "}");
        if (min.Length > 9 || max.Length > 9) throw Error("the quantity {" + body + "} is too large");
        if (max.Length != 0 && int.Parse(max, CultureInfo.InvariantCulture) < int.Parse(min, CultureInfo.InvariantCulture))
            throw Error("bad quantity {" + body + "}");
        _out.Append('{').Append(body).Append('}');
        _i = end + 1;
    }

    private static bool Digits(string s)
    {
        foreach (char c in s)
            if (!NumberFormat.IsDigit(c)) return false;
        return s.Length != 0;
    }

    private void BackReference()
    {
        _i++;
        int n = _p[_i++] - '0';
        // A further digit belongs to the reference only when that many groups exist.
        while (_i < _p.Length && NumberFormat.IsDigit(_p[_i]) && n * 10 + (_p[_i] - '0') <= _groups) n = n * 10 + (_p[_i++] - '0');
        if (n > _groups || _openGroups.Contains(n)) throw Error("back reference to a group that is not complete");
        _out.Append("(?:\\").Append(n.ToString(CultureInfo.InvariantCulture)).Append(')');
    }

    private int NextCodepoint()
    {
        char c = _p[_i++];
        if (char.IsHighSurrogate(c) && _i < _p.Length && char.IsLowSurrogate(_p[_i])) return char.ConvertToUtf32(c, _p[_i++]);
        return c;
    }

    private void AppendLiteral(int cp)
    {
        if (cp > 0xFFFF)
        {
            string s = char.ConvertFromUtf32(cp);
            _out.Append("(?:");
            AppendUnit(_out, s[0]);
            AppendUnit(_out, s[1]);
            _out.Append(')');
        }
        else
        {
            AppendUnit(_out, (char)cp);
        }
    }

    private static void AppendUnit(StringBuilder sb, char c)
    {
        if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or ' ') sb.Append(c);
        else sb.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
    }

    // Reads \x and returns the character it stands for, or a set for the multi-character escapes.
    private int Escape(out CharClass? set)
    {
        set = null;
        _i++;
        if (_i >= _p.Length) throw Error("a backslash at the end");
        char c = _p[_i++];
        switch (c)
        {
            case 'n': return '\n';
            case 'r': return '\r';
            case 't': return '\t';
            case '\\': case '|': case '.': case '?': case '*': case '+': case '(': case ')':
            case '{': case '}': case '-': case '[': case ']': case '^': case '$':
                return c;
            case 's': set = new CharClass("\\x09\\x0A\\x0D ", false); return 0;
            case 'S': set = new CharClass("\\x09\\x0A\\x0D ", true); return 0;
            case 'd': set = new CharClass("\\p{Nd}", false); return 0;
            case 'D': set = new CharClass("\\p{Nd}", true); return 0;
            // XML Schema: everything except punctuation, separators and "other".
            case 'w': set = new CharClass("\\p{P}\\p{Z}\\p{C}", true); return 0;
            case 'W': set = new CharClass("\\p{P}\\p{Z}\\p{C}", false); return 0;
            case 'i': set = new CharClass(NameStart, false); return 0;
            case 'I': set = new CharClass(NameStart, true); return 0;
            case 'c': set = new CharClass(NameChar, false); return 0;
            case 'C': set = new CharClass(NameChar, true); return 0;
            case 'p':
            case 'P':
            {
                int end = _p.IndexOf('}', _i);
                if (_i >= _p.Length || _p[_i] != '{' || end < 0) throw Error("bad \\" + c);
                string name = _p.Substring(_i + 1, end - _i - 1);
                _i = end + 1;
                set = new CharClass(Property(name), c == 'P');
                return 0;
            }
            default:
                throw Error("unknown escape \\" + c);
        }
    }

    private const string NameStart =
        ":A-Z_a-z\\u00C0-\\u00D6\\u00D8-\\u00F6\\u00F8-\\u02FF\\u0370-\\u037D\\u037F-\\u1FFF\\u200C-\\u200D\\u2070-\\u218F\\u2C00-\\u2FEF\\u3001-\\uD7FF\\uF900-\\uFDCF\\uFDF0-\\uFFFD";

    private const string NameChar = NameStart + "\\-.0-9\\u00B7\\u0300-\\u036F\\u203F-\\u2040";

    private static readonly HashSet<string> s_categories = new()
    {
        "L", "Lu", "Ll", "Lt", "Lm", "Lo", "M", "Mn", "Mc", "Me", "N", "Nd", "Nl", "No",
        "P", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po", "Z", "Zs", "Zl", "Zp",
        "S", "Sm", "Sc", "Sk", "So", "C", "Cc", "Cf", "Co", "Cn",
    };

    private string Property(string name)
    {
        if (s_categories.Contains(name))
        {
            // XML Schema leaves Cs out of C; surrogate halves are not characters.
            return name == "C" ? "\\p{Cc}\\p{Cf}\\p{Co}\\p{Cn}" : "\\p{" + name + "}";
        }
        if (name.StartsWith("Is", StringComparison.Ordinal))
        {
            string block = name switch
            {
                "IsGreek" => "IsGreekandCoptic",
                "IsCombiningMarksforSymbols" => "IsCombiningDiacriticalMarksforSymbols",
                "IsPrivateUse" => "IsPrivateUseArea",
                _ => name,
            };
            try
            {
                _ = new Regex("\\p{" + block + "}");
                return "\\p{" + block + "}";
            }
            catch (ArgumentException)
            {
                throw Error("unknown block " + name);
            }
        }
        throw Error("unknown category " + name);
    }

    /// <summary>A set of characters: the inside of a .NET class for the basic plane, and ranges above it.</summary>
    private sealed class CharClass
    {
        public string Body;
        public bool Negated;
        /// <summary>Whether characters above U+FFFF outside <see cref="High"/> belong to the body before negation.</summary>
        public readonly List<KeyValuePair<int, int>> High = new();
        public CharClass? Subtracted;

        public CharClass(string body, bool negated)
        {
            Body = body;
            Negated = negated;
        }
    }

    // After "[". Reads to the matching "]".
    private CharClass ParseClass(int depth)
    {
        if (depth > MaxNesting) throw Error("too many nested classes");
        bool negated = _i < _p.Length && _p[_i] == '^';
        if (negated) _i++;
        var result = new CharClass("", negated);
        var body = new StringBuilder();
        bool first = true;
        while (true)
        {
            if (_i >= _p.Length) throw Error("missing ]");
            char c = _p[_i];
            if (c == ']')
            {
                if (first) throw Error("empty character class");
                _i++;
                break;
            }
            if (c == '-' && _i + 1 < _p.Length && _p[_i + 1] == '[')
            {
                if (first) throw Error("a subtraction needs something to subtract from");
                _i += 2;
                result.Subtracted = ParseClass(depth + 1);
                if (_i >= _p.Length || _p[_i] != ']') throw Error("a subtraction must come last in its class");
                _i++;
                break;
            }
            if (c == '[') throw Error("unescaped [ in a character class");
            int from;
            CharClass? set = null;
            if (c == '\\')
            {
                from = Escape(out set);
            }
            else
            {
                if (c == '-' && !first && !(_i + 1 < _p.Length && _p[_i + 1] == ']')) throw Error("unescaped - in a character class");
                from = NextCodepoint();
            }
            first = false;
            if (set is not null)
            {
                AppendSet(body, set);
                continue;
            }
            int to = from;
            if (_i + 1 < _p.Length && _p[_i] == '-' && _p[_i + 1] != ']' && _p[_i + 1] != '[')
            {
                _i++;
                if (_p[_i] == '\\')
                {
                    to = Escape(out CharClass? bad);
                    if (bad is not null) throw Error("a set cannot end a range");
                }
                else
                {
                    to = NextCodepoint();
                }
                if (to < from) throw Error("a range runs backwards");
            }
            AddRange(result, body, from, to);
        }
        result.Body = body.ToString();
        return result;
    }

    private static void AddRange(CharClass result, StringBuilder body, int from, int to)
    {
        if (from <= 0xFFFF)
        {
            AppendUnit(body, (char)from);
            int end = Math.Min(to, 0xFFFF);
            if (end > from)
            {
                body.Append('-');
                AppendUnit(body, (char)end);
            }
            from = 0x10000;
        }
        if (to > 0xFFFF) result.High.Add(new(from, to));
    }

    // Puts a predefined set inside a class body; a negated one becomes its complement.
    private void AppendSet(StringBuilder body, CharClass set)
    {
        if (!set.Negated) { body.Append(set.Body); return; }
        switch (set.Body)
        {
            case "\\x09\\x0A\\x0D ": body.Append("\\x00-\\x08\\x0B\\x0C\\x0E-\\x1F!-\\uFFFF"); break;
            case "\\p{Nd}": body.Append("\\P{Nd}"); break;
            case "\\p{P}\\p{Z}\\p{C}": body.Append("\\p{L}\\p{M}\\p{N}\\p{S}"); break;
            case NameStart: body.Append(Complement(NameStart)); break;
            case NameChar: body.Append(Complement(NameChar)); break;
            case "\\p{Cc}\\p{Cf}\\p{Co}\\p{Cn}": body.Append("\\p{L}\\p{M}\\p{N}\\p{P}\\p{Z}\\p{S}"); break;
            default: body.Append(set.Body.Replace("\\p{", "\\P{")); break;
        }
    }

    // Complement of a class body as explicit ranges, by asking the runtime about every character once.
    private static string Complement(string body)
    {
        return s_complements.GetOrAdd(body, static b =>
        {
            var regex = new Regex("[" + b + "]", RegexOptions.CultureInvariant);
            var all = new char[0x10000];
            for (int i = 0; i < all.Length; i++) all[i] = (char)i;
            var member = new bool[0x10000];
            foreach (Match m in regex.Matches(new string(all))) member[m.Index] = true;
            var sb = new StringBuilder();
            for (int i = 0; i < member.Length; i++)
            {
                if (member[i]) continue;
                int start = i;
                while (i + 1 < member.Length && !member[i + 1]) i++;
                AppendUnit(sb, (char)start);
                if (i > start) { sb.Append('-'); AppendUnit(sb, (char)i); }
            }
            return sb.ToString();
        });
    }

    private static readonly ConcurrentDictionary<string, string> s_complements = new();

    private void AppendClass(CharClass set)
    {
        string basic = Basic(set);
        string? high = High(set);
        if (high is null) _out.Append(basic);
        else _out.Append("(?:").Append(high).Append('|').Append(basic).Append(')');
    }

    private static string Basic(CharClass set)
    {
        string body = set.Body;
        if (body.Length == 0) return set.Negated ? "[\\s\\S]" : "(?!)";
        // Written as a lookahead so that a negated or astral operand needs no special case.
        string own = (set.Negated ? "[^" : "[") + body + "]";
        return set.Subtracted is null ? own : "(?!" + Basic(set.Subtracted) + ")" + own;
    }

    // What the set matches above U+FFFF, as a pattern for surrogate pairs; null for nothing.
    private static string? High(CharClass set)
    {
        string? pairs = null;
        foreach (KeyValuePair<int, int> r in set.High) pairs = (pairs is null ? "" : pairs + "|") + PairRange(r.Key, r.Value);
        if (set.Negated) pairs = pairs is null ? AnySurrogatePair : "(?!" + pairs + ")" + AnySurrogatePair;
        else if (pairs is null) return null;
        string? minus = set.Subtracted is null ? null : High(set.Subtracted);
        return minus is null ? "(?:" + pairs + ")" : "(?!" + minus + ")(?:" + pairs + ")";
    }

    private static string PairRange(int from, int to)
    {
        from -= 0x10000;
        to -= 0x10000;
        int h1 = from >> 10, l1 = from & 0x3FF, h2 = to >> 10, l2 = to & 0x3FF;
        if (h1 == h2) return Unit(0xD800 + h1) + Range(0xDC00 + l1, 0xDC00 + l2);
        string s = Unit(0xD800 + h1) + Range(0xDC00 + l1, 0xDFFF) + "|" + Unit(0xD800 + h2) + Range(0xDC00, 0xDC00 + l2);
        return h2 - h1 > 1 ? s + "|" + Range(0xD800 + h1 + 1, 0xD800 + h2 - 1) + "[\\uDC00-\\uDFFF]" : s;
    }

    private static string Unit(int c) => "\\u" + c.ToString("X4", CultureInfo.InvariantCulture);
    private static string Range(int a, int b) => "[" + Unit(a) + "-" + Unit(b) + "]";

    /// <summary>Translates an XPath replacement string ($1, \$, \\) and applies it.</summary>
    public static string Replace(Regex regex, string input, string replacement, bool literal)
    {
        var parts = new List<object>();
        var text = new StringBuilder();
        int groups = regex.GetGroupNumbers().Length - 1;
        for (int i = 0; i < replacement.Length; i++)
        {
            char c = replacement[i];
            if (literal || c != '\\' && c != '$') { text.Append(c); continue; }
            char next = i + 1 < replacement.Length ? replacement[i + 1] : '\0';
            if (c == '\\')
            {
                if (next != '\\' && next != '$') throw new XPathException("FORX0004", "Invalid replacement string: \\ must be followed by \\ or $.");
                text.Append(next);
                i++;
                continue;
            }
            if (!NumberFormat.IsDigit(next)) throw new XPathException("FORX0004", "Invalid replacement string: $ must be followed by a digit.");
            int n = next - '0';
            i++;
            while (i + 1 < replacement.Length && NumberFormat.IsDigit(replacement[i + 1]) && n * 10 + replacement[i + 1] - '0' <= groups)
                n = n * 10 + replacement[++i] - '0';
            if (text.Length != 0) { parts.Add(text.ToString()); text.Clear(); }
            parts.Add(n);
        }
        if (text.Length != 0) parts.Add(text.ToString());
        return regex.Replace(input, m =>
        {
            var sb = new StringBuilder();
            foreach (object p in parts)
            {
                if (p is int n) sb.Append(n <= groups ? m.Groups[n].Value : "");
                else sb.Append((string)p);
            }
            return sb.ToString();
        });
    }
}

/// <summary>A regular expression that hostile text cannot keep busy. A backtracking engine can need exponential time,
/// but a time limit runs by the clock: on a busy machine an honest document can hit it. So a match that takes too long
/// is done again in a way that does not depend on luck: in linear time where .NET can, otherwise with much more time.</summary>
internal sealed class GuardedRegex
{
    private static readonly TimeSpan FirstLimit = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SecondLimit = TimeSpan.FromSeconds(30);

    private readonly string _pattern;
    private readonly RegexOptions _options;
    private readonly Regex _first;
    /// <summary>Set after the first timeout and used from then on, so that the first limit is waited for only once.</summary>
    private Regex? _second;

    public GuardedRegex(string pattern, RegexOptions options)
    {
        _pattern = pattern;
        _options = options;
        _first = new Regex(pattern, options, FirstLimit);
    }

    public T Run<T>(Func<Regex, T> use, Env env)
    {
        Regex? second = _second;
        if (second is null)
        {
            try { return use(_first); }
            catch (RegexMatchTimeoutException) { _second = second = CreateSecond(); }
        }
        var watch = Stopwatch.StartNew();
        try
        {
            T result = use(second);
            env.SpendOnRegex(watch.Elapsed);
            return result;
        }
        catch (RegexMatchTimeoutException)
        {
            throw TooSlow();
        }
    }

    public static XPathException TooSlow() =>
        new("EVERYINVOICE0004", "A regular expression took too long on the text of this document.");

    private Regex CreateSecond()
    {
#if NET8_0_OR_GREATER
        try { return new Regex(_pattern, _options | RegexOptions.NonBacktracking, SecondLimit); }
        catch (NotSupportedException) { } // back references, or too large
#endif
        return new Regex(_pattern, _options, SecondLimit);
    }
}
