using System.Text;

namespace EveryInvoice.Validation.XPath;

internal enum TokenKind : byte { End, Name, Symbol, String, Integer, Decimal, Double, Variable }

internal struct Token
{
    public TokenKind Kind;
    /// <summary>Symbol text, local name, literal text; "*" as local name for prefix:*.</summary>
    public string Text;
    /// <summary>For names: prefix, "*" for *:name, null without prefix.</summary>
    public string? Prefix;
    /// <summary>For Q{uri}name.</summary>
    public string? Uri;
    public int Position;
}

/// <summary>Splits an expression into tokens. Whether a name is an operator is left to the parser.</summary>
internal sealed class Lexer
{
    private readonly string _s;
    private int _i;

    public Lexer(string text) => _s = text;

    public string Source => _s;

    private XPathException Error(string why) => new("XPST0003", why + " at position " + (_i + 1) + " of: " + Casting.Shorten(Casting.NormalizeSpace(_s)));

    private char At(int offset) => _i + offset < _s.Length ? _s[_i + offset] : '\0';

    public List<Token> ReadAll()
    {
        var tokens = new List<Token>();
        while (true)
        {
            Token t = Next();
            tokens.Add(t);
            if (t.Kind == TokenKind.End) return tokens;
        }
    }

    private void SkipSpace()
    {
        while (_i < _s.Length)
        {
            if (Casting.IsXmlSpace(_s[_i])) { _i++; continue; }
            if (_s[_i] != '(' || At(1) != ':') return;
            int depth = 0;
            do
            {
                if (_i + 1 >= _s.Length) throw Error("Unclosed comment");
                if (_s[_i] == '(' && _s[_i + 1] == ':') { depth++; _i += 2; }
                else if (_s[_i] == ':' && _s[_i + 1] == ')') { depth--; _i += 2; }
                else _i++;
            }
            while (depth > 0);
        }
    }

    private Token Symbol(string text)
    {
        var t = new Token { Kind = TokenKind.Symbol, Text = text, Position = _i };
        _i += text.Length;
        return t;
    }

    private Token Next()
    {
        SkipSpace();
        if (_i >= _s.Length) return new Token { Kind = TokenKind.End, Text = "", Position = _i };
        char c = _s[_i], n = At(1);
        switch (c)
        {
            case '"':
            case '\'':
                return StringLiteral(c);
            case '$':
            {
                int start = _i++;
                SkipSpace();
                Token t = NameToken();
                if (t.Prefix == "*" || t.Text == "*") throw Error("Bad variable name");
                t.Kind = TokenKind.Variable;
                t.Position = start;
                return t;
            }
            case '/': return Symbol(n == '/' ? "//" : "/");
            case '<': return Symbol(n == '=' ? "<=" : n == '<' ? "<<" : "<");
            case '>': return Symbol(n == '=' ? ">=" : n == '>' ? ">>" : ">");
            case '=': return Symbol(n == '>' ? "=>" : "=");
            case '|': return Symbol(n == '|' ? "||" : "|");
            case '!': return Symbol(n == '=' ? "!=" : "!");
            case ':':
                if (n == ':') return Symbol("::");
                if (n == '=') return Symbol(":=");
                throw Error("Unexpected :");
            case '*':
                if (n == ':' && XmlNames.IsNameStart(At(2)))
                {
                    int start = _i;
                    _i += 2;
                    return new Token { Kind = TokenKind.Name, Prefix = "*", Text = NCName(), Position = start };
                }
                return Symbol("*");
            case '.':
                if (NumberFormat.IsDigit(n)) return Number();
                return Symbol(n == '.' ? ".." : ".");
            case '(' or ')' or '[' or ']' or ',' or '+' or '-' or '@' or '?' or '{' or '}' or '#':
                return Symbol(c.ToString());
        }
        if (NumberFormat.IsDigit(c)) return Number();
        if (c == 'Q' && n == '{')
        {
            int start = _i;
            int close = _s.IndexOf('}', _i);
            if (close < 0) throw Error("Unclosed Q{");
            string uri = Casting.NormalizeSpace(_s.Substring(_i + 2, close - _i - 2));
            _i = close + 1;
            string local = At(0) == '*' ? "*" : NCName();
            if (local == "*") _i++;
            return new Token { Kind = TokenKind.Name, Uri = uri, Text = local, Position = start };
        }
        if (XmlNames.IsNameStart(c)) return NameToken();
        throw Error("Unexpected character " + c);
    }

    private string NCName()
    {
        int start = _i;
        if (_i >= _s.Length || !XmlNames.IsNameStart(_s[_i])) throw Error("A name is missing");
        do _i++; while (_i < _s.Length && XmlNames.IsNameChar(_s[_i]));
        return _s.Substring(start, _i - start);
    }

    private Token NameToken()
    {
        int start = _i;
        if (At(0) == 'Q' && At(1) == '{') return Next();
        string first = NCName();
        if (At(0) == ':' && At(1) == '*')
        {
            _i += 2;
            return new Token { Kind = TokenKind.Name, Prefix = first, Text = "*", Position = start };
        }
        if (At(0) == ':' && XmlNames.IsNameStart(At(1)))
        {
            _i++;
            return new Token { Kind = TokenKind.Name, Prefix = first, Text = NCName(), Position = start };
        }
        return new Token { Kind = TokenKind.Name, Text = first, Position = start };
    }

    private Token StringLiteral(char quote)
    {
        int start = _i++;
        var sb = new StringBuilder();
        while (true)
        {
            int end = _s.IndexOf(quote, _i);
            if (end < 0) throw Error("Unclosed string");
            sb.Append(_s, _i, end - _i);
            _i = end + 1;
            if (At(0) != quote) break;
            sb.Append(quote);
            _i++;
        }
        return new Token { Kind = TokenKind.String, Text = sb.ToString(), Position = start };
    }

    private Token Number()
    {
        int start = _i;
        var kind = TokenKind.Integer;
        while (NumberFormat.IsDigit(At(0))) _i++;
        if (At(0) == '.' && At(1) != '.')
        {
            kind = TokenKind.Decimal;
            _i++;
            while (NumberFormat.IsDigit(At(0))) _i++;
        }
        if (At(0) is 'e' or 'E')
        {
            int sign = At(1) is '+' or '-' ? 1 : 0;
            if (NumberFormat.IsDigit(At(1 + sign)))
            {
                kind = TokenKind.Double;
                _i += 1 + sign;
                while (NumberFormat.IsDigit(At(0))) _i++;
            }
        }
        if (XmlNames.IsNameStart(At(0))) throw Error("A number is followed directly by a name");
        return new Token { Kind = kind, Text = _s.Substring(start, _i - start), Position = start };
    }
}
