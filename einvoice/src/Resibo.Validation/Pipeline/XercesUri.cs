using System.Text;

namespace Resibo.Validation.Pipeline;

/// <summary>
/// Decides whether a text is an xs:anyURI the way Xerces does: escape the characters a URI may
/// not contain, then check the result as an RFC 2396 URI reference against a base URI.
/// </summary>
internal static class XercesUri
{
    private const string Mark = "-_.!~*'()";
    private const string Reserved = ";/?:@&=+$,[]";

    public static bool IsValid(string value) => value.Length == 0 || CheckReference(Escape(value));

    private static string Escape(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        foreach (var b in Encoding.UTF8.GetBytes(s))
        {
            var c = (char)b;
            if (b >= 128 || b <= 0x20 || c is '<' or '>' or '"' or '{' or '}' or '|' or '\\' or '^' or '`' or (char)127)
                sb.Append('%').Append(b.ToString("X2"));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool Alpha(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
    private static bool Digit(char c) => c is >= '0' and <= '9';
    private static bool Hex(char c) => Digit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';
    private static bool Unreserved(char c) => Alpha(c) || Digit(c) || Mark.IndexOf(c) >= 0;
    private static bool PathChar(char c) => Unreserved(c) || ";/:@&=+$,".IndexOf(c) >= 0;
    private static bool UriChar(char c) => Unreserved(c) || Reserved.IndexOf(c) >= 0;

    private static bool CheckReference(string s)
    {
        var index = 0;
        var colon = s.IndexOf(':');
        if (colon == 0) return false;
        if (colon > 0 && s.IndexOfAny(new[] { '/', '?', '#' }, 0, colon) < 0)
        {
            // What stands before the colon must be a scheme, and something must follow it.
            if (!Alpha(s[0])) return false;
            for (var i = 1; i < colon; i++)
                if (!Alpha(s[i]) && !Digit(s[i]) && s[i] is not ('+' or '-' or '.')) return false;
            if (colon == s.Length - 1 || s[colon + 1] == '#') return false;
            index = colon + 1;
        }
        else if (colon > 0) index = 0;

        if (index + 1 < s.Length && s[index] == '/' && s[index + 1] == '/')
        {
            var start = index + 2;
            var end = s.IndexOfAny(new[] { '/', '?', '#' }, start);
            if (end < 0) end = s.Length;
            // An authority that cannot be read is treated as part of the path instead.
            if (end == start || CheckAuthority(s.Substring(start, end - start))) index = end;
        }
        return CheckPath(s, index);
    }

    private static bool CheckAuthority(string s)
    {
        var at = s.IndexOf('@');
        if (at >= 0)
        {
            if (!All(s.Substring(0, at), c => Unreserved(c) || ";:&=+$,".IndexOf(c) >= 0)) return Registry(s);
            var rest = s.Substring(at + 1);
            return HostPort(rest) || Registry(s);
        }
        return HostPort(s) || Registry(s);
    }

    private static bool Registry(string s) =>
        All(s, c => Unreserved(c) || "$,;:@&=+".IndexOf(c) >= 0);

    private static bool HostPort(string s)
    {
        string host;
        var port = "";
        if (s.StartsWith("[", StringComparison.Ordinal))
        {
            var close = s.IndexOf(']');
            if (close < 0) return false;
            host = s.Substring(0, close + 1);
            if (close + 1 < s.Length)
            {
                if (s[close + 1] != ':') return false;
                port = s.Substring(close + 2);
            }
            if (!System.Net.IPAddress.TryParse(host.Trim('[', ']'), out _)) return false;
        }
        else
        {
            var colon = s.LastIndexOf(':');
            host = colon < 0 ? s : s.Substring(0, colon);
            if (colon >= 0) port = s.Substring(colon + 1);
            if (!Host(host)) return false;
        }
        return port.All(Digit) && (port.Length == 0 || (int.TryParse(port, out var p) && p <= 65535));
    }

    private static bool Host(string host)
    {
        if (host.Length is 0 or > 255) return false;
        if (host.EndsWith(".", StringComparison.Ordinal)) host = host.Substring(0, host.Length - 1);
        var labels = host.Split('.');
        // Dotted digits must be an IPv4 address.
        if (labels[labels.Length - 1] is { Length: > 0 } last && Digit(last[0]))
            return labels.Length == 4 && labels.All(l => l.Length is > 0 and <= 3 && l.All(Digit) && int.Parse(l) <= 255);
        return labels.All(l => l.Length is > 0 and <= 63 && (Alpha(l[0]) || Digit(l[0]))
            && (Alpha(l[l.Length - 1]) || Digit(l[l.Length - 1])) && l.All(c => Alpha(c) || Digit(c) || c == '-'));
    }

    private static bool All(string s, Func<char, bool> allowed)
    {
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '%')
            {
                if (!Escaped(s, i)) return false;
                i += 2;
            }
            else if (!allowed(s[i])) return false;
        }
        return true;
    }

    private static bool Escaped(string s, int i) => i + 2 < s.Length && Hex(s[i + 1]) && Hex(s[i + 2]);

    private static bool CheckPath(string s, int index)
    {
        // Path up to ? or #, then a query up to #, then a fragment.
        var part = 0;
        for (var i = index; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '%')
            {
                if (!Escaped(s, i)) return false;
                i += 2;
            }
            else if (part == 0 && c == '?') part = 1;
            else if (part < 2 && c == '#') part = 2;
            else if (part == 0 ? !PathChar(c) : !UriChar(c)) return false;
        }
        return true;
    }
}
