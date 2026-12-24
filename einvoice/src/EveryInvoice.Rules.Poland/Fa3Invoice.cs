using System.Text;
using System.Xml;
using System.Xml.Linq;
using EveryInvoice.Validation.Pipeline;

namespace EveryInvoice.Ksef;

/// <summary>
/// A Polish FA(3) invoice. Properties have English names; the Polish element name is given in
/// each comment. The model covers what ordinary invoices use. Three rare parts are not covered:
/// attachments (Zalacznik), new means of transport and transport details.
/// <see cref="NotRead"/> lists every element that was left out.
/// </summary>
public sealed class Fa3Invoice
{
    /// <summary>When the file was made (DataWytworzeniaFa).</summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Name of the program that made the file (SystemInfo).</summary>
    public string? SystemInfo { get; set; }

    /// <summary>Podmiot1.</summary>
    public Fa3Party Seller { get; set; } = new();

    /// <summary>Podmiot2.</summary>
    public Fa3Party Buyer { get; set; } = new();

    /// <summary>The buyer is a sub-unit of a local authority (JST). Then name it in ThirdParties with role 8.</summary>
    public bool BuyerIsLocalAuthorityUnit { get; set; }

    /// <summary>The buyer is a member of a VAT group (GV). Then name it in ThirdParties with role 10.</summary>
    public bool BuyerIsVatGroupMember { get; set; }

    /// <summary>Podmiot3: recipient, factor, payer and so on.</summary>
    public List<Fa3ThirdParty> ThirdParties { get; } = new();

    /// <summary>PodmiotUpowazniony: bailiff, enforcement authority or tax representative.</summary>
    public Fa3AuthorisedParty? AuthorisedParty { get; set; }

    /// <summary>KodWaluty.</summary>
    public string Currency { get; set; } = "PLN";

    /// <summary>P_1.</summary>
    public DateTime? IssueDate { get; set; }

    /// <summary>P_1M.</summary>
    public string? IssuePlace { get; set; }

    /// <summary>P_2.</summary>
    public string? Number { get; set; }

    /// <summary>WZ: numbers of warehouse issue notes.</summary>
    public List<string> WarehouseDocuments { get; } = new();

    /// <summary>P_6: date of supply, when it is the same for all lines and differs from the issue date.</summary>
    public DateTime? SupplyDate { get; set; }

    /// <summary>P_6_Od. The period is an alternative to <see cref="SupplyDate"/>.</summary>
    public DateTime? PeriodStart { get; set; }

    /// <summary>P_6_Do.</summary>
    public DateTime? PeriodEnd { get; set; }

    /// <summary>The totals P_13_x and P_14_x, at most one per rate.</summary>
    public List<Fa3VatTotal> VatTotals { get; } = new();

    /// <summary>P_15: total amount due. Negative on a correction that lowers the amount.</summary>
    public decimal? Total { get; set; }

    /// <summary>KursWalutyZ.</summary>
    public decimal? AdvanceExchangeRate { get; set; }

    /// <summary>P_16: "metoda kasowa".</summary>
    public bool CashMethod { get; set; }

    /// <summary>P_17: "samofakturowanie".</summary>
    public bool SelfBilling { get; set; }

    /// <summary>P_18: "odwrotne obciążenie".</summary>
    public bool ReverseCharge { get; set; }

    /// <summary>P_18A: "mechanizm podzielonej płatności".</summary>
    public bool SplitPayment { get; set; }

    /// <summary>P_19 to P_19C. Null means that nothing on the invoice is exempt.</summary>
    public Fa3Exemption? Exemption { get; set; }

    /// <summary>P_23: simplified triangular transaction, second taxpayer.</summary>
    public bool SimplifiedTriangulation { get; set; }

    /// <summary>PMarzy.</summary>
    public Fa3Margin Margin { get; set; }

    /// <summary>RodzajFaktury.</summary>
    public Fa3Kind Kind { get; set; }

    /// <summary>What a correcting invoice corrects.</summary>
    public Fa3Correction? Correction { get; set; }

    /// <summary>ZaliczkaCzesciowa.</summary>
    public List<Fa3PartialAdvance> PartialAdvances { get; } = new();

    /// <summary>FP: invoice for a sale recorded on a cash register.</summary>
    public bool CashRegisterSale { get; set; }

    /// <summary>TP: seller and buyer are related.</summary>
    public bool RelatedParties { get; set; }

    /// <summary>DodatkowyOpis: anything that has no field of its own.</summary>
    public List<Fa3Description> Descriptions { get; } = new();

    /// <summary>FakturaZaliczkowa: advance invoices this final invoice settles.</summary>
    public List<Fa3InvoiceNumber> AdvanceInvoices { get; } = new();

    /// <summary>ZwrotAkcyzy.</summary>
    public bool ExciseRefund { get; set; }

    /// <summary>FaWiersz.</summary>
    public List<Fa3Line> Lines { get; } = new();

    /// <summary>Rozliczenie: additions to and deductions from <see cref="Total"/>.</summary>
    public Fa3Settlement? Settlement { get; set; }

    /// <summary>Platnosc.</summary>
    public Fa3Payment? Payment { get; set; }

    /// <summary>WarunkiTransakcji.</summary>
    public Fa3Terms? Terms { get; set; }

    /// <summary>Zamowienie: the order an advance invoice belongs to.</summary>
    public Fa3Order? Order { get; set; }

    /// <summary>StopkaFaktury: at most three texts of 3500 characters.</summary>
    public List<string> FooterTexts { get; } = new();

    /// <summary>Rejestry.</summary>
    public List<Fa3Register> Registers { get; } = new();

    /// <summary>
    /// Elements of the loaded file that this model does not cover, as paths. Saving the invoice
    /// again would lose them. Empty for an invoice made in code.
    /// </summary>
    public IReadOnlyList<string> NotRead { get; private set; } = Array.Empty<string>();

    /// <summary>Reads an FA(3) file. This does not check it; use PolishRules.Fa3 for that.</summary>
    /// <exception cref="FormatException">The file is not a readable FA(3) invoice.</exception>
    public static Fa3Invoice Load(Stream stream)
    {
        if (stream is null) throw new ArgumentNullException(nameof(stream));
        try
        {
            var document = InvoiceDocument.Read(stream);
            if (document.RootName != "Faktura" || document.RootNamespace != Fa3Xml.Namespace)
                throw new FormatException($"This is not an FA(3) invoice. Its root element is '{document.RootName}' in namespace '{document.RootNamespace}'.");
            using var reader = document.OpenReader();
            var node = new Fa3Reader(XDocument.Load(reader, LoadOptions.PreserveWhitespace).Root!);
            var invoice = new Fa3Invoice();
            Fa3Xml.Map(node, invoice);
            invoice.NotRead = node.Finish();
            return invoice;
        }
        catch (UnreadableDocumentException e)
        {
            throw new FormatException("The file is not a readable XML document. " + e.Message, e);
        }
    }

    /// <summary>
    /// Writes the invoice as KSeF wants it: UTF-8 without byte order mark. Missing data is not an
    /// error here; check the result with PolishRules.Fa3.
    /// </summary>
    public void Save(Stream stream)
    {
        if (stream is null) throw new ArgumentNullException(nameof(stream));
        var node = new Fa3Writer(new XElement(Fa3Xml.Ns + "Faktura"));
        Fa3Xml.Map(node, this);
        using var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true });
        new XDocument(node.Element).Save(writer);
    }
}

/// <summary>Podmiot1, Podmiot2 and the parties before a correction.</summary>
public class Fa3Party
{
    /// <summary>PrefiksPodatnika: PL, for the EU transactions where the law asks for it. Seller only.</summary>
    public string? VatPrefix { get; set; }

    /// <summary>NrEORI.</summary>
    public string? Eori { get; set; }

    /// <summary>NIP: ten digits.</summary>
    public string? Nip { get; set; }

    /// <summary>IDWew: NIP and a five digit unit number. Third parties only.</summary>
    public string? InternalId { get; set; }

    /// <summary>KodUE: country prefix of an EU VAT number, EL for Greece.</summary>
    public string? EuVatPrefix { get; set; }

    /// <summary>NrVatUE: EU VAT number without the prefix.</summary>
    public string? EuVatNumber { get; set; }

    /// <summary>KodKraju of <see cref="OtherId"/>.</summary>
    public string? OtherIdCountry { get; set; }

    /// <summary>NrID: any other tax number.</summary>
    public string? OtherId { get; set; }

    /// <summary>Nazwa.</summary>
    public string? Name { get; set; }

    /// <summary>Adres.</summary>
    public Fa3Address? Address { get; set; }

    /// <summary>AdresKoresp.</summary>
    public Fa3Address? PostalAddress { get; set; }

    /// <summary>DaneKontaktowe, at most three.</summary>
    public List<Fa3Contact> Contacts { get; } = new();

    /// <summary>StatusInfoPodatnika, 1 to 4. Seller only.</summary>
    public int? Status { get; set; }

    /// <summary>NrKlienta. Not for the seller.</summary>
    public string? CustomerNumber { get; set; }

    /// <summary>IDNabywcy: links the party to its old data on a correction.</summary>
    public string? BuyerKey { get; set; }
}

/// <summary>Podmiot3.</summary>
public sealed class Fa3ThirdParty : Fa3Party
{
    /// <summary>Rola: 1 factor, 2 recipient, 3 original entity, 4 additional buyer, 5 issuer, 6 payer, 7 to 11 see the schema.</summary>
    public int? Role { get; set; }

    /// <summary>OpisRoli: the role in words when no number fits.</summary>
    public string? OtherRole { get; set; }

    /// <summary>Udzial: share of an additional buyer in percent.</summary>
    public decimal? Share { get; set; }
}

/// <summary>PodmiotUpowazniony.</summary>
public sealed class Fa3AuthorisedParty : Fa3Party
{
    /// <summary>RolaPU: 1 enforcement authority, 2 bailiff, 3 tax representative.</summary>
    public int? Role { get; set; }
}

/// <summary>TAdres. FA(3) has two free lines instead of street and city.</summary>
public sealed class Fa3Address
{
    /// <summary>KodKraju.</summary>
    public string? Country { get; set; }

    /// <summary>AdresL1.</summary>
    public string? Line1 { get; set; }

    /// <summary>AdresL2.</summary>
    public string? Line2 { get; set; }

    /// <summary>GLN.</summary>
    public string? Gln { get; set; }
}

/// <summary>DaneKontaktowe.</summary>
public sealed class Fa3Contact
{
    /// <summary>Email.</summary>
    public string? Email { get; set; }

    /// <summary>Telefon, at most 16 characters.</summary>
    public string? Phone { get; set; }
}

/// <summary>The groups in which FA(3) adds up net amounts and tax.</summary>
public enum Fa3VatGroup
{
    /// <summary>P_13_1: 23% or 22%.</summary>
    Standard,
    /// <summary>P_13_2: 8% or 7%.</summary>
    Reduced,
    /// <summary>P_13_3: 5%.</summary>
    SuperReduced,
    /// <summary>P_13_4: flat rate for taxis, 4% or 3%.</summary>
    TaxiFlatRate,
    /// <summary>P_13_5: foreign VAT under the EU one stop shop.</summary>
    OneStopShop,
    /// <summary>P_13_6_1: 0% within Poland.</summary>
    ZeroDomestic,
    /// <summary>P_13_6_2: 0% for supplies to other EU countries (WDT).</summary>
    ZeroIntraCommunity,
    /// <summary>P_13_6_3: 0% for exports.</summary>
    ZeroExport,
    /// <summary>P_13_7: exempt.</summary>
    Exempt,
    /// <summary>P_13_8: supplies outside Poland, except the next group.</summary>
    OutsidePoland,
    /// <summary>P_13_9: services under article 100(1)(4), taxed by the buyer in another EU country.</summary>
    EuServices,
    /// <summary>P_13_10: domestic reverse charge.</summary>
    ReverseCharge,
    /// <summary>P_13_11: margin schemes.</summary>
    Margin,
}

/// <summary>One pair of P_13_x and P_14_x.</summary>
public sealed class Fa3VatTotal
{
    /// <summary>Which pair.</summary>
    public Fa3VatGroup Group { get; set; }

    /// <summary>P_13_x.</summary>
    public decimal? Net { get; set; }

    /// <summary>P_14_x. Only the groups Standard to OneStopShop have a tax field.</summary>
    public decimal? Tax { get; set; }

    /// <summary>P_14_xW: the tax in PLN when the invoice is in another currency. Not for OneStopShop.</summary>
    public decimal? TaxInPln { get; set; }
}

/// <summary>Legal basis of an exemption: exactly one of the three.</summary>
public sealed class Fa3Exemption
{
    /// <summary>P_19A: provision of the Polish VAT act.</summary>
    public string? PolishLaw { get; set; }

    /// <summary>P_19B: provision of directive 2006/112/EC.</summary>
    public string? EuDirective { get; set; }

    /// <summary>P_19C: another legal basis.</summary>
    public string? OtherBasis { get; set; }
}

/// <summary>PMarzy.</summary>
public enum Fa3Margin
{
    /// <summary>P_PMarzyN.</summary>
    None,
    /// <summary>P_PMarzy_2: travel agents.</summary>
    Travel,
    /// <summary>P_PMarzy_3_1: second-hand goods.</summary>
    SecondHand,
    /// <summary>P_PMarzy_3_2: works of art.</summary>
    Art,
    /// <summary>P_PMarzy_3_3: collectors' items and antiques.</summary>
    Antiques,
}

/// <summary>RodzajFaktury. The names are the codes in the file.</summary>
public enum Fa3Kind
{
    /// <summary>Ordinary invoice.</summary>
    VAT,
    /// <summary>Correcting invoice. Amounts are differences.</summary>
    KOR,
    /// <summary>Advance invoice.</summary>
    ZAL,
    /// <summary>Final invoice after advance invoices.</summary>
    ROZ,
    /// <summary>Simplified invoice.</summary>
    UPR,
    /// <summary>Correction of an advance invoice.</summary>
    KOR_ZAL,
    /// <summary>Correction of a final invoice.</summary>
    KOR_ROZ,
}

/// <summary>What a correcting invoice corrects.</summary>
public sealed class Fa3Correction
{
    /// <summary>PrzyczynaKorekty.</summary>
    public string? Reason { get; set; }

    /// <summary>TypKorekty: 1 effect on the original date, 2 on the correction date, 3 on another date.</summary>
    public int? Effect { get; set; }

    /// <summary>DaneFaKorygowanej. At least one.</summary>
    public List<Fa3CorrectedInvoice> Invoices { get; } = new();

    /// <summary>OkresFaKorygowanej: the period a collective discount is for.</summary>
    public string? Period { get; set; }

    /// <summary>NrFaKorygowany: the right number, when the correction is about a wrong number.</summary>
    public string? RightNumber { get; set; }

    /// <summary>Podmiot1K: seller data before the correction.</summary>
    public Fa3Party? SellerBefore { get; set; }

    /// <summary>Podmiot2K: buyer data before the correction.</summary>
    public List<Fa3Party> BuyersBefore { get; } = new();

    /// <summary>P_15ZK: amount paid or due before the correction.</summary>
    public decimal? TotalBefore { get; set; }

    /// <summary>KursWalutyZK.</summary>
    public decimal? ExchangeRateBefore { get; set; }
}

/// <summary>DaneFaKorygowanej.</summary>
public sealed class Fa3CorrectedInvoice
{
    /// <summary>DataWystFaKorygowanej.</summary>
    public DateTime? IssueDate { get; set; }

    /// <summary>NrFaKorygowanej.</summary>
    public string? Number { get; set; }

    /// <summary>NrKSeFFaKorygowanej. Null means the invoice was issued outside KSeF.</summary>
    public string? KsefNumber { get; set; }
}

/// <summary>ZaliczkaCzesciowa.</summary>
public sealed class Fa3PartialAdvance
{
    /// <summary>P_6Z.</summary>
    public DateTime? Date { get; set; }

    /// <summary>P_15Z.</summary>
    public decimal? Amount { get; set; }

    /// <summary>KursWalutyZW.</summary>
    public decimal? ExchangeRate { get; set; }
}

/// <summary>DodatkowyOpis.</summary>
public sealed class Fa3Description
{
    /// <summary>NrWiersza: the line this belongs to, or null for the whole invoice.</summary>
    public int? Line { get; set; }

    /// <summary>Klucz, at most 256 characters.</summary>
    public string? Key { get; set; }

    /// <summary>Wartosc, at most 256 characters.</summary>
    public string? Value { get; set; }
}

/// <summary>FakturaZaliczkowa: exactly one of the two numbers.</summary>
public sealed class Fa3InvoiceNumber
{
    /// <summary>NrKSeFFaZaliczkowej.</summary>
    public string? KsefNumber { get; set; }

    /// <summary>NrFaZaliczkowej: number of an advance invoice issued outside KSeF.</summary>
    public string? Number { get; set; }
}

/// <summary>One line: FaWiersz, or ZamowienieWiersz inside an order.</summary>
public sealed class Fa3Line
{
    /// <summary>NrWierszaFa.</summary>
    public int Number { get; set; }

    /// <summary>UU_ID.</summary>
    public string? UniqueId { get; set; }

    /// <summary>P_6A: date of supply of this line. Not in order lines.</summary>
    public DateTime? SupplyDate { get; set; }

    /// <summary>P_7.</summary>
    public string? Name { get; set; }

    /// <summary>Indeks: the seller's own code.</summary>
    public string? SellerCode { get; set; }

    /// <summary>GTIN.</summary>
    public string? Gtin { get; set; }

    /// <summary>PKWiU.</summary>
    public string? Pkwiu { get; set; }

    /// <summary>CN: combined nomenclature.</summary>
    public string? Cn { get; set; }

    /// <summary>PKOB.</summary>
    public string? Pkob { get; set; }

    /// <summary>P_8A: unit of measure as free text.</summary>
    public string? Unit { get; set; }

    /// <summary>P_8B.</summary>
    public decimal? Quantity { get; set; }

    /// <summary>P_9A.</summary>
    public decimal? NetPrice { get; set; }

    /// <summary>P_9B. Not in order lines.</summary>
    public decimal? GrossPrice { get; set; }

    /// <summary>P_10: discount that is not in the unit price. Not in order lines.</summary>
    public decimal? Discount { get; set; }

    /// <summary>P_11, in an order P_11NettoZ.</summary>
    public decimal? NetAmount { get; set; }

    /// <summary>P_11A. Not in order lines.</summary>
    public decimal? GrossAmount { get; set; }

    /// <summary>P_11Vat.</summary>
    public decimal? TaxAmount { get; set; }

    /// <summary>P_12: 23, 22, 8, 7, 5, 4, 3, "0 KR", "0 WDT", "0 EX", zw, oo, "np I" or "np II".</summary>
    public string? VatRate { get; set; }

    /// <summary>P_12_XII: foreign VAT rate under the one stop shop.</summary>
    public decimal? OneStopShopRate { get; set; }

    /// <summary>P_12_Zal_15: goods or services of annex 15.</summary>
    public bool IsAnnex15 { get; set; }

    /// <summary>KwotaAkcyzy.</summary>
    public decimal? ExciseAmount { get; set; }

    /// <summary>GTU: GTU_01 to GTU_13.</summary>
    public string? Gtu { get; set; }

    /// <summary>Procedura.</summary>
    public string? Procedure { get; set; }

    /// <summary>KursWaluty. Not in order lines.</summary>
    public decimal? ExchangeRate { get; set; }

    /// <summary>StanPrzed: the line shows the state before the correction.</summary>
    public bool IsBeforeCorrection { get; set; }
}

/// <summary>Rozliczenie.</summary>
public sealed class Fa3Settlement
{
    /// <summary>Obciazenia.</summary>
    public List<Fa3SettlementItem> Charges { get; } = new();

    /// <summary>SumaObciazen.</summary>
    public decimal? ChargeTotal { get; set; }

    /// <summary>Odliczenia.</summary>
    public List<Fa3SettlementItem> Deductions { get; } = new();

    /// <summary>SumaOdliczen.</summary>
    public decimal? DeductionTotal { get; set; }

    /// <summary>DoZaplaty.</summary>
    public decimal? AmountDue { get; set; }

    /// <summary>DoRozliczenia: alternative to <see cref="AmountDue"/>.</summary>
    public decimal? Overpaid { get; set; }
}

/// <summary>Obciazenia or Odliczenia.</summary>
public sealed class Fa3SettlementItem
{
    /// <summary>Kwota.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Powod.</summary>
    public string? Reason { get; set; }
}

/// <summary>Platnosc.</summary>
public sealed class Fa3Payment
{
    /// <summary>DataZaplaty: the invoice is paid, on this day.</summary>
    public DateTime? PaidOn { get; set; }

    /// <summary>ZaplataCzesciowa.</summary>
    public List<Fa3PartialPayment> PartialPayments { get; } = new();

    /// <summary>ZnacznikZaplatyCzesciowej: the partial payments together pay the whole invoice.</summary>
    public bool PartialPaymentsCoverAll { get; set; }

    /// <summary>TerminPlatnosci.</summary>
    public List<Fa3DueDate> DueDates { get; } = new();

    /// <summary>FormaPlatnosci: 1 cash, 2 card, 3 voucher, 4 cheque, 5 credit, 6 transfer, 7 mobile.</summary>
    public int? Method { get; set; }

    /// <summary>OpisPlatnosci: another method, in words.</summary>
    public string? OtherMethod { get; set; }

    /// <summary>RachunekBankowy.</summary>
    public List<Fa3BankAccount> Accounts { get; } = new();

    /// <summary>RachunekBankowyFaktora.</summary>
    public List<Fa3BankAccount> FactorAccounts { get; } = new();

    /// <summary>WarunkiSkonta: conditions of a cash discount.</summary>
    public string? CashDiscountTerms { get; set; }

    /// <summary>WysokoscSkonta.</summary>
    public string? CashDiscount { get; set; }

    /// <summary>LinkDoPlatnosci.</summary>
    public string? PaymentLink { get; set; }

    /// <summary>IPKSeF.</summary>
    public string? KsefPaymentId { get; set; }
}

/// <summary>ZaplataCzesciowa.</summary>
public sealed class Fa3PartialPayment
{
    /// <summary>KwotaZaplatyCzesciowej.</summary>
    public decimal? Amount { get; set; }

    /// <summary>DataZaplatyCzesciowej.</summary>
    public DateTime? Date { get; set; }

    /// <summary>FormaPlatnosci, see <see cref="Fa3Payment.Method"/>.</summary>
    public int? Method { get; set; }

    /// <summary>OpisPlatnosci.</summary>
    public string? OtherMethod { get; set; }
}

/// <summary>TerminPlatnosci: a date, a description such as "14 days from delivery", or both.</summary>
public sealed class Fa3DueDate
{
    /// <summary>Termin.</summary>
    public DateTime? Date { get; set; }

    /// <summary>TerminOpis/Ilosc.</summary>
    public int? Count { get; set; }

    /// <summary>TerminOpis/Jednostka.</summary>
    public string? Unit { get; set; }

    /// <summary>TerminOpis/ZdarzeniePoczatkowe.</summary>
    public string? StartingEvent { get; set; }
}

/// <summary>TRachunekBankowy.</summary>
public sealed class Fa3BankAccount
{
    /// <summary>NrRB: full number, 10 to 34 characters.</summary>
    public string? Number { get; set; }

    /// <summary>SWIFT.</summary>
    public string? Swift { get; set; }

    /// <summary>RachunekWlasnyBanku, 1 to 3.</summary>
    public int? BankOwnAccount { get; set; }

    /// <summary>NazwaBanku.</summary>
    public string? BankName { get; set; }

    /// <summary>OpisRachunku.</summary>
    public string? Description { get; set; }
}

/// <summary>WarunkiTransakcji.</summary>
public sealed class Fa3Terms
{
    /// <summary>Umowy.</summary>
    public List<Fa3Reference> Contracts { get; } = new();

    /// <summary>Zamowienia.</summary>
    public List<Fa3Reference> Orders { get; } = new();

    /// <summary>NrPartiiTowaru.</summary>
    public List<string> BatchNumbers { get; } = new();

    /// <summary>WarunkiDostawy, for example an Incoterm.</summary>
    public string? DeliveryTerms { get; set; }

    /// <summary>KursUmowny.</summary>
    public decimal? AgreedRate { get; set; }

    /// <summary>WalutaUmowna.</summary>
    public string? AgreedCurrency { get; set; }

    /// <summary>PodmiotPosredniczacy: supply by an intermediary in a chain transaction.</summary>
    public bool ChainIntermediary { get; set; }
}

/// <summary>Number and date of a contract or an order.</summary>
public sealed class Fa3Reference
{
    /// <summary>DataUmowy or DataZamowienia.</summary>
    public DateTime? Date { get; set; }

    /// <summary>NrUmowy or NrZamowienia.</summary>
    public string? Number { get; set; }
}

/// <summary>Zamowienie.</summary>
public sealed class Fa3Order
{
    /// <summary>WartoscZamowienia: value of the order with tax.</summary>
    public decimal? Value { get; set; }

    /// <summary>ZamowienieWiersz.</summary>
    public List<Fa3Line> Lines { get; } = new();
}

/// <summary>Rejestry.</summary>
public sealed class Fa3Register
{
    /// <summary>PelnaNazwa.</summary>
    public string? FullName { get; set; }

    /// <summary>KRS, ten digits.</summary>
    public string? Krs { get; set; }

    /// <summary>REGON, nine or fourteen digits.</summary>
    public string? Regon { get; set; }

    /// <summary>BDO.</summary>
    public string? Bdo { get; set; }
}
