using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using s2industries.ZUGFeRD;

[assembly: SupportedOSPlatform("browser")]

/// <summary>What the page can ask the library. Every answer is a JSON text.</summary>
public static partial class Bridge
{
    /// <summary>Checks one XML invoice against the rules of a country: "de" or "pl". The page says which day it is,
    /// so that both columns always use the rules of the same day.</summary>
    [JSExport]
    internal static string Check(byte[] xml, string country, string today) =>
        Answer(writer => Checker.Write(writer, xml, country, DateTime.ParseExact(today, "yyyy-MM-dd", CultureInfo.InvariantCulture)));

    /// <summary>Takes the invoice XML out of a PDF. Returns { "xml": "..." } or { "error": "..." }.</summary>
    [JSExport]
    internal static string Extract(byte[] pdf) => Answer(writer =>
    {
        var (xml, note) = Checker.Extract(pdf);
        if (xml is null) writer.WriteString("error", "This PDF has no invoice XML inside.");
        else writer.WriteBase64String("xml", xml);
        if (note is not null) writer.WriteString("note", note);
    });

    /// <summary>Builds an invoice from the small form, with the same code a ZUGFeRD-csharp user writes.</summary>
    [JSExport]
    internal static string Create(string formJson) => Answer(writer =>
    {
        using var form = JsonDocument.Parse(formJson);
        string Text(string name) => form.RootElement.GetProperty(name).GetString() ?? "";
        decimal Number(string name) => decimal.Parse(Text(name), NumberStyles.Number, CultureInfo.InvariantCulture);

        decimal quantity = Number("quantity"), price = Number("price"), rate = Number("rate");
        decimal net = Math.Round(quantity * price, 2, MidpointRounding.AwayFromZero);
        decimal vat = Math.Round(net * rate / 100, 2, MidpointRounding.AwayFromZero);
        var date = DateTime.ParseExact(Text("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var invoice = InvoiceDescriptor.CreateInvoice(Text("number"), date, CurrencyCodes.EUR);
        invoice.ReferenceOrderNo = Text("reference");
        invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        invoice.ActualDeliveryDate = date;
        invoice.SetSeller(Text("seller"), "24103", "Kiel", "Hafenzeile 7", CountryCodes.DE);
        invoice.SetSellerContact("Mira Sommer", "", "rechnung@nordufer.example", "+49 431 5550123");
        invoice.SetSellerElectronicAddress("rechnung@nordufer.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        invoice.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        invoice.SetBuyer(Text("buyer"), "24999", "Birkenau am See", "Rathausplatz 1", CountryCodes.DE);
        invoice.SetBuyerElectronicAddress("eingang@birkenau-am-see.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        invoice.AddTradeLineItem(Text("item"), price, QuantityCodes.H87, billedQuantity: quantity, lineTotalAmount: net,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: rate);
        invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        invoice.AddCreditorFinancialAccount("DE89370400440532013000", null);
        invoice.AddTradePaymentTerms("Payable within 30 days", date.AddDays(30));
        invoice.AddApplicableTradeTax(net, rate, vat, TaxTypes.VAT, TaxCategoryCodes.S);
        invoice.SetTotals(net, taxBasisAmount: net, taxTotalAmount: vat, grandTotalAmount: net + vat, duePayableAmount: net + vat);

        using var stream = new MemoryStream();
        invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung,
            Text("format") == "UBL" ? ZUGFeRDFormats.UBL : ZUGFeRDFormats.CII);
        writer.WriteString("xml", Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF'));
    });

    private static string Answer(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            try { write(writer); }
            catch (InvalidDataException error) { writer.WriteString("error", error.Message); }
            catch (Exception error) { writer.WriteString("error", $"{error.GetType().Name}: {error.Message}"); }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
