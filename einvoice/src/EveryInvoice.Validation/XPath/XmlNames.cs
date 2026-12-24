using System.Xml;

namespace EveryInvoice.Validation.XPath;

/// <summary>XML name rules, on UTF-16 text.</summary>
internal static class XmlNames
{
    public static bool IsNameStart(char c) => c != ':' && (XmlConvert.IsStartNCNameChar(c) || char.IsHighSurrogate(c));
    public static bool IsNameChar(char c) => c != ':' && (XmlConvert.IsNCNameChar(c) || char.IsSurrogate(c));

    public static bool IsNCName(string s)
    {
        if (s.Length == 0 || !IsNameStart(s[0])) return false;
        for (int i = 1; i < s.Length; i++)
            if (!IsNameChar(s[i])) return false;
        return true;
    }

    public static bool IsName(string s)
    {
        if (s.Length == 0 || !(s[0] == ':' || IsNameStart(s[0]))) return false;
        return IsNmToken(s);
    }

    public static bool IsNmToken(string s)
    {
        if (s.Length == 0) return false;
        foreach (char c in s)
            if (c != ':' && !IsNameChar(c)) return false;
        return true;
    }
}
