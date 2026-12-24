using System.Xml;
using Resibo.Validation.Pdf;

namespace Resibo.Validation;

/// <summary>
/// An XML invoice taken out of a PDF, as in ZUGFeRD and Factur-X files.
/// <para>
/// Which file is the invoice: if embedded files have a standard name (factur-x.xml,
/// zugferd-invoice.xml, xrechnung.xml, zugferd.xml), only they count, else all .xml files whose
/// root element is an invoice. If several are left and they are not identical, there is no way to
/// tell which one is meant, and that is an error. The loader of the package Resibo.Pdf uses the
/// same rule, so the invoice that was checked is the one that is read.
/// </para>
/// </summary>
public sealed class EmbeddedInvoice
{
    /// <summary>Largest XML that is taken out of a PDF unless the caller asks for more: 20 MB.</summary>
    public const int DefaultMaxXmlBytes = 20 * 1024 * 1024;

    private const int MaxInput = 500 * 1024 * 1024;
    private const int MaxFiles = 10_000;

    private static readonly string[] InvoiceNames = { "factur-x.xml", "zugferd-invoice.xml", "xrechnung.xml", "zugferd.xml" };

    // Orders and despatch advices. They are only used when there is no invoice.
    private static readonly string[] OrderNames = { "order-x.xml", "cida.xml" };

    private static readonly string[] InvoiceRoots = { "CrossIndustryInvoice", "CrossIndustryDocument", "Invoice", "CreditNote" };

    private EmbeddedInvoice(string name, byte[] xml) { FileName = name; Xml = xml; }

    /// <summary>Name of the embedded file, for example factur-x.xml.</summary>
    public string FileName { get; }

    /// <summary>The XML, byte for byte as it was embedded.</summary>
    public byte[] Xml { get; }

    /// <summary>True when the bytes start like a PDF.</summary>
    public static bool IsPdf(byte[] data)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        // Some programs put a few bytes in front of a PDF. XML may contain the same letters in a comment.
        var first = data.Length > 2 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
        while (first < data.Length && data[first] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') first++;
        if (first < data.Length && data[first] == '<') return false;
        for (var i = 0; i + 4 < data.Length && i < 1024; i++)
            if (data[i] == '%' && data[i + 1] == 'P' && data[i + 2] == 'D' && data[i + 3] == 'F' && data[i + 4] == '-') return true;
        return false;
    }

    /// <summary>Finds the invoice in a PDF.</summary>
    /// <param name="pdf">The PDF. It is read to its end and not closed.</param>
    /// <param name="maxXmlBytes">Largest XML to accept.</param>
    /// <exception cref="InvalidDataException">
    /// The PDF is damaged, needs a password, holds no invoice or several different ones, or a limit was reached.
    /// </exception>
    public static EmbeddedInvoice Extract(Stream pdf, int maxXmlBytes = DefaultMaxXmlBytes)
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
        return Extract(copy.ToArray(), maxXmlBytes);
    }

    /// <summary>Finds the invoice in a PDF.</summary>
    /// <param name="pdf">The bytes of the PDF.</param>
    /// <param name="maxXmlBytes">Largest XML to accept.</param>
    /// <exception cref="InvalidDataException">
    /// The PDF is damaged, needs a password, holds no invoice or several different ones, or a limit was reached.
    /// </exception>
    public static EmbeddedInvoice Extract(byte[] pdf, int maxXmlBytes = DefaultMaxXmlBytes)
    {
        if (pdf is null) throw new ArgumentNullException(nameof(pdf));
        if (maxXmlBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxXmlBytes));
        try
        {
            var files = new PdfFile(pdf, maxXmlBytes).EmbeddedFiles().Take(MaxFiles).ToList();
            var found = files.Where(f => InvoiceNames.Contains(BareName(f.Name), StringComparer.OrdinalIgnoreCase))
                .Select(f => new EmbeddedInvoice(f.Name, f.Content())).ToList();
            if (found.Count == 0)
                found = files.Where(f => BareName(f.Name).EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    .Select(f => new EmbeddedInvoice(f.Name, f.Content())).Where(f => IsInvoice(f.Xml)).ToList();
            if (found.Count == 0)
                found = files.Where(f => OrderNames.Contains(BareName(f.Name), StringComparer.OrdinalIgnoreCase))
                    .Take(1).Select(f => new EmbeddedInvoice(f.Name, f.Content())).ToList();

            if (found.Count == 0)
                throw new InvalidDataException(files.Count == 0
                    ? "The PDF has no embedded files, so it is not an e-invoice."
                    : "The PDF has embedded files, but none of them is an invoice in XML.");
            if (found.Any(f => !f.Xml.SequenceEqual(found[0].Xml)))
                throw new InvalidDataException($"The PDF holds more than one invoice: {string.Join(", ", found.Select(f => BareName(f.FileName)))}.");
            return found[0];
        }
        catch (PdfFormatException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }

    private static string BareName(string name) => name.Substring(name.LastIndexOfAny(new[] { '/', '\\' }) + 1);

    private static bool IsInvoice(byte[] xml)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml, false),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return reader.MoveToContent() == XmlNodeType.Element && InvoiceRoots.Contains(reader.LocalName);
        }
        catch (Exception e) when (e is XmlException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
