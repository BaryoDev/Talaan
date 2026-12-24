// Draws a plain one-page invoice, lets our library put the XML inside, and writes the PDF as
// { "pdf": "<base64>" }: the page's host refuses PDF files, and the page decodes it itself.
using System.Globalization;
using System.Text.Json;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

GlobalFontSettings.FontResolver = new OneFont();
var date = new DateTime(2026, 12, 17);
(string Name, decimal Quantity, decimal Price)[] items =
[
    ("Bicycle service, large", 1, 89.00m),
    ("Brake pads, pair", 2, 14.50m),
];
decimal net = items.Sum(i => i.Quantity * i.Price), vat = Math.Round(net * 0.19m, 2, MidpointRounding.AwayFromZero);

var invoice = InvoiceDescriptor.CreateInvoice("RH-5521", date, CurrencyCodes.EUR);
invoice.ActualDeliveryDate = date;
invoice.SetSeller("Radhaus Weber e.K.", "79098", "Freiburg", "Radweg 3", CountryCodes.DE);
invoice.AddSellerTaxRegistration("DE246813579", TaxRegistrationSchemeID.VA);
invoice.SetSellerContact("Lea Weber", "", "werkstatt@radhaus-weber.example", "+49 761 5550142");
invoice.SetSellerElectronicAddress("werkstatt@radhaus-weber.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
invoice.SetBuyer("Kurierdienst Flink GmbH", "79100", "Freiburg", "Marktgasse 12", CountryCodes.DE);
invoice.SetBuyerElectronicAddress("rechnung@flink.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
foreach (var item in items)
    invoice.AddTradeLineItem(item.Name, item.Price, QuantityCodes.H87, billedQuantity: item.Quantity,
        lineTotalAmount: item.Quantity * item.Price, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19);
invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
invoice.AddCreditorFinancialAccount("DE89370400440532013000", null);
invoice.AddTradePaymentTerms("Payable within 14 days", date.AddDays(14));
invoice.AddApplicableTradeTax(net, 19, vat, TaxTypes.VAT, TaxCategoryCodes.S);
invoice.SetTotals(net, taxBasisAmount: net, taxTotalAmount: vat, grandTotalAmount: net + vat, duePayableAmount: net + vat);

using var plain = new MemoryStream();
using (var document = new PdfDocument())
{
    using var page = XGraphics.FromPdfPage(document.AddPage());
    var text = new XFont("Any", 11);
    var y = 60.0;
    void Line(string left, string right = "")
    {
        page.DrawString(left, text, XBrushes.Black, 60, y);
        if (right.Length > 0) page.DrawString(right, text, XBrushes.Black, 440, y);
        y += 20;
    }
    string Euro(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " EUR";
    Line("Radhaus Weber e.K., Radweg 3, 79098 Freiburg");
    Line("To: Kurierdienst Flink GmbH, Marktgasse 12, 79100 Freiburg");
    Line("Invoice RH-5521, 17 December 2026");
    y += 20;
    foreach (var item in items) Line($"{item.Quantity} x {item.Name}", Euro(item.Quantity * item.Price));
    Line("Net", Euro(net)); Line("VAT 19%", Euro(vat)); Line("Total", Euro(net + vat));
    y += 20;
    Line("This is a made-up sample.");
    document.Save(plain, false);
}
plain.Position = 0;
using var result = new MemoryStream();
await InvoicePdfProcessor.SaveToPdfAsync(result, ZUGFeRDVersion.Version23, Profile.Basic, ZUGFeRDFormats.CII, plain, invoice);
File.WriteAllText(args[0], JsonSerializer.Serialize(new Dictionary<string, string> { ["pdf"] = Convert.ToBase64String(result.ToArray()) }));
// With a second argument: the same XML on its own, to look at or to make another sample from.
if (args.Length > 1) invoice.Save(args[1], ZUGFeRDVersion.Version23, Profile.Basic, ZUGFeRDFormats.CII);
Console.WriteLine($"PDF sample: {result.Length} bytes");

// The build machine's own sans-serif font.
internal sealed class OneFont : IFontResolver
{
    private static readonly string[] Places =
    [
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ];
    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) => new("one");
    public byte[] GetFont(string faceName) => File.ReadAllBytes(Places.First(File.Exists));
}
