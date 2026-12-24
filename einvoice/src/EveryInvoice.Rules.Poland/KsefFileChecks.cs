using System.Globalization;
using System.Text;
using System.Xml;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Ksef;

/// <summary>
/// The checks KSeF makes on a file besides the schema, as far as they can be made offline. Each
/// one implements a sentence of the ministry's page "Weryfikacja faktury", version 9 April 2026
/// (github.com/CIRFMF/ksef-docs, faktury/weryfikacja-faktury.md). That page names no check of the
/// amounts, so there is none here. The ids starting with KSEF are ours; the page has no ids.
/// </summary>
internal static class KsefFileChecks
{
    public const string Source = "ksef-docs weryfikacja-faktury.md";
    private const int SizeLimit = 1_000_000;
    private const int SizeLimitWithAttachment = 3_000_000;

    private static readonly string[] CheckedParties = { "Podmiot1", "Podmiot2", "Podmiot3", "PodmiotUpowazniony" };

    public static IEnumerable<Finding> Run(InvoiceDocument document, KsefEnvironment environment, DateTime utcNow)
    {
        var findings = new List<Finding>();
        if (document.Bytes is { } bytes) CheckEncoding(bytes, findings);

        var path = new LocationPath();
        var names = new List<string>();
        var hasAttachment = false;
        using var reader = document.OpenReader();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.ProcessingInstruction:
                    Add("KSEF-PI", $"The file must not contain processing instructions, but it has <?{reader.Name}?>.");
                    break;
                case XmlNodeType.Element:
                    path.Push(reader.LocalName, reader.NamespaceURI);
                    names.Add(reader.LocalName);
                    if (names.Count == 2 && reader.LocalName == "Zalacznik") hasAttachment = true;
                    CheckCharacters(reader.Name);
                    var empty = reader.IsEmptyElement;
                    while (reader.MoveToNextAttribute())
                    {
                        CheckCharacters(reader.Name);
                        CheckCharacters(reader.Value);
                    }
                    if (empty) Close();
                    break;
                case XmlNodeType.EndElement:
                    Close();
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Comment:
                    CheckCharacters(reader.Value);
                    if (reader.NodeType != XmlNodeType.Comment) CheckValue(reader.Value);
                    break;
            }
        }

        var limit = hasAttachment ? SizeLimitWithAttachment : SizeLimit;
        if (document.Bytes is { LongLength: var size } && size > limit)
            Add("KSEF-SIZE", $"The file has {size} bytes. KSeF takes at most {limit} bytes for an invoice "
                + (hasAttachment ? "with" : "without") + " an attachment section, unless the ministry agreed to another limit.");
        return findings;

        void Close()
        {
            names.RemoveAt(names.Count - 1);
            path.Pop();
        }

        void Add(string id, string message, Severity severity = Severity.Error) =>
            findings.Add(new Finding(id, severity, message, names.Count == 0 ? null : path.ToString(), Source,
                (reader as IXmlLineInfo)?.LineNumber));

        void CheckCharacters(string text)
        {
            if (findings.Any(f => f.RuleId == "KSEF-CHAR")) return; // One example is enough.
            for (var i = 0; i < text.Length; i++)
            {
                var c = char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? char.ConvertToUtf32(text[i], text[++i]) : text[i];
                if (IsDiscouraged(c))
                {
                    Add("KSEF-CHAR", $"The file must not contain the character U+{c:X4}.");
                    return;
                }
            }
        }

        void CheckValue(string value)
        {
            if (names.Count == 3 && names[1] == "Fa" && names[2] == "P_1")
            {
                // The end of the day in Poland is at most two hours before the end of the day in
                // UTC. Allowing both means the finding never comes too early.
                if (DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var issued)
                    && issued > utcNow.AddHours(2).Date)
                    Add("KSEF-DATE", $"The issue date {value.Trim()} is in the future. KSeF rejects the invoice if it arrives before that day.", Severity.Warning);
            }
            if (environment != KsefEnvironment.Production || names.Count != 4 || names[2] != "DaneIdentyfikacyjne"
                || !CheckedParties.Contains(names[1])) return;
            if (names[3] == "NIP" && value.Length == 10 && !Nip.IsValid(value))
                Add("KSEF-NIP", $"The NIP {value} has a wrong check digit. The production environment of KSeF rejects it.");
            if (names[3] == "IDWew" && names[1] == "Podmiot3" && value.Trim() is { Length: > 10 } id && !Nip.IsValid(id.Substring(0, 10)))
                Add("KSEF-NIP", $"The NIP inside the internal id {id} has a wrong check digit. The production environment of KSeF rejects it.");
        }
    }

    private static void CheckEncoding(byte[] bytes, List<Finding> findings)
    {
        void Add(string id, string message) => findings.Add(new Finding(id, Severity.Error, message, null, Source, 1));

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            Add("KSEF-BOM", "The file must be UTF-8 without a byte order mark, but it starts with the bytes EF BB BF.");
        try
        {
            new UTF8Encoding(false, true).GetCharCount(bytes);
        }
        catch (DecoderFallbackException)
        {
            Add("KSEF-ENCODING", "The file must be encoded in UTF-8, but it holds bytes that are not UTF-8.");
            return;
        }
        // The declaration, if there is one, is plain ASCII at the start of the file.
        var start = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 300));
        if (start.IndexOf('\0') >= 0)
        {
            Add("KSEF-ENCODING", "The file must be encoded in UTF-8, but it looks like UTF-16 or UTF-32.");
            return;
        }
        var open = start.IndexOf("<?xml", StringComparison.Ordinal);
        if (open is < 0 or > 3) return;
        var declaration = start.Substring(open, Math.Max(0, start.IndexOf("?>", StringComparison.Ordinal) - open));
        // The document reader treats XML 1.1 as 1.0, so only the bytes show the version.
        if (Stated("version") is { } version && version != "1.0")
            Add("KSEF-XML-VERSION", $"The file must be XML 1.0, but it says version {version}.");
        if (Stated("encoding") is { } encoding && !encoding.Equals("UTF-8", StringComparison.OrdinalIgnoreCase))
            Add("KSEF-ENCODING", $"The XML declaration must not name another encoding than UTF-8, but it says {encoding}.");

        string? Stated(string name)
        {
            var at = declaration.IndexOf(name, StringComparison.Ordinal);
            var parts = at < 0 ? Array.Empty<string>() : declaration.Substring(at).Split('"', '\'');
            return parts.Length > 1 ? parts[1] : null;
        }
    }

    // The ranges the page copies from the note in section 2.2 of the XML 1.0 standard.
    private static bool IsDiscouraged(int c) =>
        c is >= 0x7F and <= 0x84 or >= 0x86 and <= 0x9F or >= 0xFDD0 and <= 0xFDEF
        || (c >= 0x1FFFE && (c & 0xFFFE) == 0xFFFE);
}
