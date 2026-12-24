using System.Xml;
using Resibo.Validation.Pdf;

namespace Resibo.Validation;

/// <summary>An XML invoice taken out of a PDF, as in ZUGFeRD, Factur-X and Order-X files.</summary>
public sealed class EmbeddedInvoice
{
    private const int MaxInput = 500 * 1024 * 1024;
    private const long MaxOutput = 512L * 1024 * 1024;

    private static readonly string[] KnownNames =
    {
        "factur-x.xml", "xrechnung.xml", "zugferd-invoice.xml", "order-x.xml", "cida.xml",
    };

    private static readonly HashSet<string> KnownRoots = new(StringComparer.Ordinal)
    {
        "CrossIndustryInvoice", "CrossIndustryDocument", "Invoice", "CreditNote", "SCRDMCCBDACIOMessageStructure", "CrossIndustryDespatchAdvice",
    };

    private EmbeddedInvoice(string name, byte[] xml) { FileName = name; Xml = xml; }

    /// <summary>Name of the embedded file, for example factur-x.xml.</summary>
    public string FileName { get; }

    /// <summary>The XML, byte for byte as it was embedded.</summary>
    public byte[] Xml { get; }

    /// <summary>True when the bytes start like a PDF.</summary>
    public static bool IsPdf(byte[] data)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        for (var i = 0; i + 4 < data.Length && i < 1024; i++)
            if (data[i] == '%' && data[i + 1] == 'P' && data[i + 2] == 'D' && data[i + 3] == 'F' && data[i + 4] == '-') return true;
        return false;
    }

    /// <summary>
    /// Finds the invoice in a PDF. Files with a standard name come first; otherwise the first
    /// embedded XML file whose root element is an invoice.
    /// </summary>
    /// <exception cref="InvalidDataException">The PDF is damaged, needs a password, or holds no invoice XML.</exception>
    public static EmbeddedInvoice Extract(Stream pdf)
    {
        if (pdf is null) throw new ArgumentNullException(nameof(pdf));
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = pdf.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (copy.Length + read > MaxInput) throw new InvalidDataException("The PDF is larger than the limit of 500 MB.");
            copy.Write(buffer, 0, read);
        }
        return Extract(copy.ToArray());
    }

    /// <summary>Finds the invoice in a PDF, see <see cref="Extract(Stream)"/>.</summary>
    /// <exception cref="InvalidDataException">The PDF is damaged, needs a password, or holds no invoice XML.</exception>
    public static EmbeddedInvoice Extract(byte[] pdf)
    {
        if (pdf is null) throw new ArgumentNullException(nameof(pdf));
        try
        {
            var files = new PdfFile(pdf, MaxOutput).EmbeddedFiles().Take(10_000)
                .Select((f, i) => (f.Name, f.Content, Rank: Rank(f.Name), Order: i)).OrderBy(f => f.Rank).ThenBy(f => f.Order).ToList();
            foreach (var (name, content, rank, _) in files)
            {
                if (rank > KnownNames.Length + 1) break;
                var xml = content();
                if (rank < KnownNames.Length || LooksLikeInvoice(xml)) return new EmbeddedInvoice(name, xml);
            }
            throw new InvalidDataException(files.Count == 0
                ? "The PDF has no embedded files, so it is not an e-invoice."
                : "The PDF has embedded files, but none of them is an invoice in XML.");
        }
        catch (PdfFormatException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }

    private static int Rank(string name)
    {
        var file = name.Substring(name.LastIndexOfAny(new[] { '/', '\\' }) + 1);
        var known = Array.FindIndex(KnownNames, k => k.Equals(file, StringComparison.OrdinalIgnoreCase));
        if (known >= 0) return known;
        return file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? KnownNames.Length : KnownNames.Length + 1;
    }

    private static bool LooksLikeInvoice(byte[] xml)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml, false),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return reader.MoveToContent() == XmlNodeType.Element && KnownRoots.Contains(reader.LocalName);
        }
        catch (Exception e) when (e is XmlException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
