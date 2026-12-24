using System.Text;
using System.Text.RegularExpressions;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Reads what System.Xml reads differently from the XML parser of the official checkers: older
/// single-byte encodings, ASCII with other bytes in it, UTF-32, and documents that say they are
/// XML 1.1.
/// </summary>
internal static class LegacyEncodings
{
    private static readonly HashSet<string> AsciiNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "US-ASCII", "ASCII", "ANSI_X3.4-1968", "ANSI_X3.4-1986", "cp367", "csASCII", "IBM367", "iso-ir-6", "ISO646-US", "us",
    };

    // Only ever sees 200 characters, so it needs no time limit.
    private static readonly Regex Declaration = new(
        @"^<\?xml\s+version\s*=\s*[""'](?<v>1\.[0-9])[""'](\s+encoding\s*=\s*([""'](?<e>[A-Za-z0-9._\-]+)[""']|(?<bad>)))?",
        RegexOptions.CultureInvariant);

    /// <summary>The decoded text, or null when System.Xml can read the bytes by itself.</summary>
    /// <exception cref="UnreadableDocumentException">The official checkers do not read such a file.</exception>
    /// <exception cref="DecoderFallbackException">A byte does not fit the encoding.</exception>
    public static string? DecodeIfNeeded(byte[] bytes)
    {
        if (bytes.Length < 6) return null;
        // The official parser knows UTF-32 only without a byte order mark, and takes the name
        // UTF-32 for the big-endian form.
        var big32 = StartsWith(bytes, 0, 0, 0, (byte)'<');
        if (big32 || StartsWith(bytes, (byte)'<', 0, 0, 0))
        {
            var text = new UTF32Encoding(big32, false, true).GetString(bytes);
            var start = Declaration.Match(text.Substring(0, Math.Min(text.Length, 200)));
            RefuseBadName(start);
            var declared = start.Groups["e"].Value.ToUpperInvariant();
            if (declared is "" or "ISO-10646-UCS-4") return text;
            if (start.Groups["v"].Value != "1.1" && (declared == (big32 ? "UTF-32BE" : "UTF-32LE") || (big32 && declared == "UTF-32"))) return text;
            throw Utf32Refused();
        }
        if (StartsWith(bytes, 0, 0, 0xFE, 0xFF) || StartsWith(bytes, 0xFF, 0xFE, 0, 0)) throw Utf32Refused();

        if (Utf16(bytes) is { } wide)
        {
            var start = Declaration.Match(wide.GetString(bytes, 0, Math.Min(bytes.Length & ~1, 400)).TrimStart('\uFEFF'));
            if (start.Groups["v"].Value != "1.1") return null;
            RefuseBadName(start);
            var declared = start.Groups["e"].Value.ToUpperInvariant();
            if (declared is not ("" or "UTF-16" or "ISO-10646-UCS-2") && declared != (wide.CodePage == 1200 ? "UTF-16LE" : "UTF-16BE"))
                throw new UnreadableDocumentException($"The file is in UTF-16, but says it is in {declared}.", 1);
            return wide.GetString(bytes).TrimStart('\uFEFF');
        }
        if (StartsWith(bytes, (byte)'<', 0) || StartsWith(bytes, 0, (byte)'<'))
            throw new UnreadableDocumentException("The file is in UTF-16, but has neither a byte order mark nor an XML declaration.", 1);

        var mark = StartsWith(bytes, 0xEF, 0xBB, 0xBF) ? 3 : 0;
        // Not as ASCII: in XML 1.1 the declaration may have U+0085 or U+2028 as space, written in UTF-8.
        var match = Declaration.Match(new UTF8Encoding(false, false).GetString(bytes, mark, Math.Min(bytes.Length - mark, 200)));
        if (!match.Success) return null;
        var name = match.Groups["e"].Value;
        var is11 = match.Groups["v"].Value == "1.1";
        if (is11)
        {
            RefuseBadName(match);
            if (name.Length > 0 && !name.Equals("UTF-8", StringComparison.OrdinalIgnoreCase) && !EncodingTables.IsKnownInXml11(name))
                throw new UnreadableDocumentException($"The encoding '{name}' is not known in XML 1.1. Use UTF-8.", 1);
        }
        if (name.Equals("UCS-4", StringComparison.OrdinalIgnoreCase))
            throw new UnreadableDocumentException("The official checkers do not know the encoding UCS-4. Use UTF-8.", 1);
        if (AsciiNames.Contains(name))
        {
            var at = Array.FindIndex(bytes, mark, b => b > 127);
            if (at >= 0) throw new UnreadableDocumentException(
                $"The file says it is in {name}, but byte {at + 1} is not an ASCII character. The declared encoding is probably wrong.",
                bytes.Take(at).Count(b => b == '\n') + 1);
            return Encoding.ASCII.GetString(bytes, mark, bytes.Length - mark);
        }
        if (EncodingTables.Find(name) is { } table)
        {
            // The declaration itself is read as UTF-8, the named encoding starts after it.
            var end = mark;
            while (end + 1 < bytes.Length && (bytes[end] != '?' || bytes[end + 1] != '>')) end++;
            var chars = new char[bytes.Length - end];
            for (var i = 0; i < chars.Length; i++)
            {
                var b = bytes[i + end];
                chars[i] = b < 128 ? (char)b : table[b - 128];
            }
            return new UTF8Encoding(false, false).GetString(bytes, mark, end - mark) + new string(chars);
        }
        // Under this name the official parser does not mind damaged characters.
        if (name.Equals("UTF8", StringComparison.OrdinalIgnoreCase))
            return new UTF8Encoding(false, false).GetString(bytes, mark, bytes.Length - mark);
        return is11 ? new UTF8Encoding(false, true).GetString(bytes, mark, bytes.Length - mark) : null;
    }

    private static void RefuseBadName(Match declaration)
    {
        if (declaration.Groups["bad"].Success)
            throw new UnreadableDocumentException("The name of the encoding in the XML declaration is not valid.", 1);
    }

    private static UnreadableDocumentException Utf32Refused() =>
        new("The official checkers do not read this form of UTF-32. Use UTF-8.", 1);

    private static bool StartsWith(byte[] bytes, params byte[] start)
    {
        for (var i = 0; i < start.Length; i++)
            if (bytes[i] != start[i]) return false;
        return true;
    }

    /// <summary>UTF-16 if the bytes look like it, otherwise UTF-8.</summary>
    public static Encoding UnicodeOf(byte[] bytes) => Utf16(bytes) ?? new UTF8Encoding(false, true);

    private static Encoding? Utf16(byte[] bytes) =>
        StartsWith(bytes, 0xFF, 0xFE) || StartsWith(bytes, (byte)'<', 0, (byte)'?', 0) ? new UnicodeEncoding(false, false, true)
        : StartsWith(bytes, 0xFE, 0xFF) || StartsWith(bytes, 0, (byte)'<', 0, (byte)'?') ? new UnicodeEncoding(true, false, true)
        : null;

    /// <summary>
    /// System.Xml refuses XML 1.1. The text of such a document is changed here so that it can be
    /// read as XML 1.0 with the same content. <paramref name="is11"/> tells the caller to allow
    /// references to control characters, which only XML 1.1 has.
    /// </summary>
    public static string WithoutVersion11(string text, out bool is11)
    {
        var match = Declaration.Match(text.Length > 200 ? text.Substring(0, 200) : text);
        is11 = match.Success && match.Groups["v"].Value == "1.1";
        if (!is11) return text;

        foreach (var c in text)
            if (c is >= '\u007F' and <= '\u009F' and not '\u0085')
                throw new UnreadableDocumentException($"The character U+{(int)c:X4} must be written as a reference in XML 1.1.");
        CheckReferences(text);
        text = WithoutRemovedPrefixes(text);

        var at = match.Groups["v"].Index;
        text = text.Substring(0, at) + "1.0" + text.Substring(at + 3);
        // These end a line in XML 1.1.
        return text.IndexOf('\u0085') < 0 && text.IndexOf('\u2028') < 0 ? text
            : text.Replace("\r\u0085", "\n").Replace('\u0085', '\n').Replace('\u2028', '\n');
    }

    // System.Xml is told to let every reference through, so those to impossible characters are
    // found here. Anything else that is wrong is left to System.Xml.
    private static void CheckReferences(string text)
    {
        var at = 0;
        while ((at = text.IndexOfAny(new[] { '&', '<' }, at)) >= 0)
        {
            var end = Skip(text, at, "<!--", "-->") ?? Skip(text, at, "<![CDATA[", "]]>") ?? Skip(text, at, "<?", "?>");
            if (end is null && Is(text, at, "&#"))
            {
                end = text.IndexOf(';', at, Math.Min(text.Length - at, 40)) is var e and >= 0 ? e : at + 2;
                if (!IsCharacter(text.Substring(at + 2, Math.Max(0, end.Value - at - 2))))
                    throw new UnreadableDocumentException($"{text.Substring(at, Math.Min(end.Value - at + 1, text.Length - at))} is not a character that XML 1.1 allows.");
            }
            if (end < 0) return;
            at = (end ?? at) + 1;
        }
    }

    private static bool Is(string text, int at, string what) => string.CompareOrdinal(text, at, what, 0, what.Length) == 0;

    // Null when there is something else at this place, -1 when the end is missing.
    private static int? Skip(string text, int at, string from, string to) =>
        Is(text, at, from) ? text.IndexOf(to, at + from.Length, StringComparison.Ordinal) : null;

    /// <summary>Stands for "no namespace" where an XML 1.1 document takes a prefix back.</summary>
    public const string RemovedPrefix = "urn:everyinvoice:removed-prefix";

    // XML 1.1 can take a prefix back with xmlns:p="", XML 1.0 cannot. InvoiceDocument reports the
    // error if the prefix is used all the same.
    private static string WithoutRemovedPrefixes(string text) =>
        Regex.IsMatch(text, @"xmlns:[^\s=<>""']+\s*=\s*(""""|'')")
            ? ChangeAttributes(text, (name, value) => value.Length == 0 && name.StartsWith("xmlns:", StringComparison.Ordinal) ? RemovedPrefix : null)
            : text;

    /// <summary>
    /// System.Xml does not read a document with another value of xml:space than the two that
    /// exist. The official checkers do, and only the schema decides whether the attribute is allowed.
    /// </summary>
    public static string WithKnownSpaceValues(string text) =>
        ChangeAttributes(text, (name, value) => name == "xml:space" && value is not ("default" or "preserve") ? "default" : null);

    // Goes through the start tags and puts in the values that the function returns.
    private static string ChangeAttributes(string text, Func<string, string, string?> change)
    {
        var result = new StringBuilder(text.Length + 100);
        var copied = 0;
        var at = 0;
        while ((at = text.IndexOf('<', at)) >= 0)
        {
            var end = Skip(text, at, "<!--", "-->") ?? Skip(text, at, "<![CDATA[", "]]>") ?? Skip(text, at, "<?", "?>");
            if (end is { } e)
            {
                if (e < 0) break;
                at = e + 1;
                continue;
            }
            for (at++; at < text.Length && text[at] != '>'; at++)
            {
                if (text[at] is not ('"' or '\'')) continue;
                var close = text.IndexOf(text[at], at + 1);
                if (close < 0) return text;
                if (change(AttributeBefore(text, at), text.Substring(at + 1, close - at - 1)) is { } value)
                {
                    result.Append(text, copied, at + 1 - copied).Append(value);
                    copied = close;
                }
                at = close;
            }
        }
        return result.Append(text, copied, text.Length - copied).ToString();
    }

    // The name in front of a value that starts at the given quote.
    private static string AttributeBefore(string text, int quote)
    {
        var end = quote;
        while (end > 0 && (IsSpace(text[end - 1]) || text[end - 1] == '=')) end--;
        var start = end;
        while (start > 0 && !IsSpace(text[start - 1]) && text[start - 1] is not ('<' or '"' or '\'')) start--;
        return text.Substring(start, end - start);
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\r' or '\n' or '\u0085' or '\u2028';

    private static bool IsCharacter(string reference)
    {
        var hex = reference.StartsWith("x", StringComparison.Ordinal);
        var digits = reference.Substring(hex ? 1 : 0).TrimStart('0');
        if (!digits.All(c => c is >= '0' and <= '9' || (hex && c is (>= 'a' and <= 'f') or (>= 'A' and <= 'F')))) return false;
        if (digits.Length is 0 or > 7) return false;
        var code = Convert.ToInt32(digits, hex ? 16 : 10);
        return code is < 0xD800 or (>= 0xE000 and <= 0xFFFD) or (>= 0x10000 and <= 0x10FFFF);
    }
}
