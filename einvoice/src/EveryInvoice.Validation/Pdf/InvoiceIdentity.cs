using System.Globalization;
using System.Text;
using System.Xml;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Validation.Pdf;

/// <summary>
/// What tells whether two XML files are the same invoice in two formats: number, issue date, name of
/// the seller, currency and total with VAT. Some PDFs hold ZUGFeRD 1.0 beside ZUGFeRD 2, so that
/// older programs can read them too.
/// </summary>
internal sealed class InvoiceIdentity
{
    // Local names below the root. Only read after the root was recognised.
    private static readonly Dictionary<string, string[]> Paths = new(StringComparer.Ordinal)
    {
        ["CrossIndustryDocument"] = new[]
        {
            "HeaderExchangedDocument/ID",
            "HeaderExchangedDocument/IssueDateTime/DateTimeString",
            "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeAgreement/SellerTradeParty/Name",
            "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeSettlement/InvoiceCurrencyCode",
            "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeSettlement/SpecifiedTradeSettlementMonetarySummation/GrandTotalAmount",
        },
        ["CrossIndustryInvoice"] = new[]
        {
            "ExchangedDocument/ID",
            "ExchangedDocument/IssueDateTime/DateTimeString",
            "SupplyChainTradeTransaction/ApplicableHeaderTradeAgreement/SellerTradeParty/Name",
            "SupplyChainTradeTransaction/ApplicableHeaderTradeSettlement/InvoiceCurrencyCode",
            "SupplyChainTradeTransaction/ApplicableHeaderTradeSettlement/SpecifiedTradeSettlementHeaderMonetarySummation/GrandTotalAmount",
        },
        ["Invoice"] = Ubl,
        ["CreditNote"] = Ubl,
    };

    private static string[] Ubl => new[]
    {
        "ID",
        "IssueDate",
        "AccountingSupplierParty/Party/PartyLegalEntity/RegistrationName",
        "DocumentCurrencyCode",
        "LegalMonetaryTotal/TaxInclusiveAmount",
    };

    private InvoiceIdentity(string key, bool hasLines, string format, int age)
    {
        HasLines = hasLines;
        Key = key;
        Format = format;
        Age = age;
    }

    /// <summary>The five values. Equal for the same invoice in another format.</summary>
    public string Key { get; }

    /// <summary>False for the profiles MINIMUM and BASIC WL, which hold totals only.</summary>
    public bool HasLines { get; }

    /// <summary>Name of the format for people.</summary>
    public string Format { get; }

    /// <summary>1 for ZUGFeRD 1.0, 2 for ZUGFeRD 2.0, 3 for the formats in use today.</summary>
    public int Age { get; }

    /// <summary>Null if one of the five values is missing, there twice, or not in the expected form.</summary>
    public static InvoiceIdentity? Read(byte[] xml)
    {
        try
        {
            var document = InvoiceDocument.FromBytes(xml);
            if (!Paths.TryGetValue(document.RootName, out var paths)) return null;
            var values = ReadValues(document, paths, out var hasLines);
            if (values is null) return null;

            var date = values[1].Trim();
            if (!DateTime.TryParseExact(date, document.RootName.StartsWith("Cross", StringComparison.Ordinal) ? "yyyyMMdd" : "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return null;
            if (!decimal.TryParse(values[4].Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var total)) return null;
            var number = values[0].Trim();
            var seller = string.Join(" ", values[2].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var currency = values[3].Trim();
            if (number.Length == 0 || seller.Length == 0 || currency.Length == 0) return null;

            // G29 writes 10, 10.0 and 10.00 alike.
            var key = string.Join("\n", number, day.ToString("yyyyMMdd", CultureInfo.InvariantCulture), seller, currency, total.ToString("G29", CultureInfo.InvariantCulture));
            return document.RootName switch
            {
                "CrossIndustryDocument" => new InvoiceIdentity(key, hasLines, "ZUGFeRD 1.0", 1),
                "CrossIndustryInvoice" when document.ProfileId?.Contains(":2p0:") == true => new InvoiceIdentity(key, hasLines, "ZUGFeRD 2.0", 2),
                "CrossIndustryInvoice" => new InvoiceIdentity(key, hasLines, "CII", 3),
                _ => new InvoiceIdentity(key, hasLines, "UBL", 3),
            };
        }
        catch (UnreadableDocumentException)
        {
            return null;
        }
    }

    private static string[]? ReadValues(InvoiceDocument document, string[] paths, out bool hasLines)
    {
        hasLines = false;
        var values = new StringBuilder?[paths.Length];
        var path = new List<string>();
        var current = -1;
        using var reader = document.OpenReader();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    if (reader.Depth == 0) break;
                    path.RemoveRange(reader.Depth - 1, path.Count - (reader.Depth - 1));
                    path.Add(reader.LocalName);
                    if (current >= 0) return null; // A value with elements inside.
                    hasLines |= path.Count == 1 ? path[0] is "InvoiceLine" or "CreditNoteLine"
                        : path.Count == 2 && path[1] == "IncludedSupplyChainTradeLineItem";
                    var at = path.Count > 6 ? -1 : Array.IndexOf(paths, string.Join("/", path));
                    if (at < 0) break;
                    if (values[at] is not null) return null;
                    if (reader.LocalName == "DateTimeString" && reader.GetAttribute("format")?.Trim() != "102") return null;
                    values[at] = new StringBuilder();
                    if (!reader.IsEmptyElement) current = at;
                    break;
                case XmlNodeType.EndElement:
                    current = -1;
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace:
                    if (current >= 0) values[current]!.Append(reader.Value);
                    break;
            }
        }
        return values.Any(v => v is null) ? null : values.Select(v => v!.ToString()).ToArray();
    }
}
