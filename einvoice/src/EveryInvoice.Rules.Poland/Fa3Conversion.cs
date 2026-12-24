using s2industries.ZUGFeRD;

namespace EveryInvoice.Ksef;

/// <summary>What happened to a piece of data during a conversion.</summary>
public enum Fa3NoteKind
{
    /// <summary>The target format has no place for it. It is not in the result.</summary>
    NotMapped,

    /// <summary>It is in the result, but in another form or place.</summary>
    Changed,

    /// <summary>The target format asks for something the source does not say. A usual value was taken: check it.</summary>
    Assumed,

    /// <summary>The target format needs it and the source does not have it. The result is not complete.</summary>
    Missing,
}

/// <summary>One remark about a conversion.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Field">The property in the source, or the element in the target.</param>
/// <param name="Message">The same in words.</param>
public sealed record Fa3Note(Fa3NoteKind Kind, string Field, string Message)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Kind}: {Field}: {Message}";
}

/// <summary>Facts for an FA(3) file that an EN 16931 invoice does not hold.</summary>
public sealed class Fa3Options
{
    /// <summary>Name of the program that makes the file.</summary>
    public string? SystemInfo { get; set; }

    /// <summary>Time to write into the file. Now when null.</summary>
    public DateTimeOffset? CreatedAt { get; set; }

    /// <summary>Place of issue.</summary>
    public string? IssuePlace { get; set; }

    /// <summary>The seller uses the cash method. Null: no, with a note.</summary>
    public bool? CashMethod { get; set; }

    /// <summary>Split payment is mandatory for this invoice. Null: no, with a note.</summary>
    public bool? SplitPayment { get; set; }

    /// <summary>The buyer is a sub-unit of a local authority. Null: no, with a note.</summary>
    public bool? BuyerIsLocalAuthorityUnit { get; set; }

    /// <summary>The buyer is a member of a VAT group. Null: no, with a note.</summary>
    public bool? BuyerIsVatGroupMember { get; set; }

    /// <summary>
    /// KSeF numbers of the invoices this one refers to, by invoice number. An invoice that is not
    /// in here is written as issued outside KSeF, with a note.
    /// </summary>
    public IDictionary<string, string> KsefNumbers { get; } = new Dictionary<string, string>();
}

/// <summary>An FA(3) invoice and everything that did not go over one to one.</summary>
public sealed class ToFa3Result
{
    internal ToFa3Result(Fa3Invoice invoice, IReadOnlyList<Fa3Note> notes) => (Invoice, Notes) = (invoice, notes);

    /// <summary>The result. Check it with PolishRules.Fa3 before you send it.</summary>
    public Fa3Invoice Invoice { get; }

    /// <summary>Everything that was left out, changed, assumed or is missing.</summary>
    public IReadOnlyList<Fa3Note> Notes { get; }

    /// <summary>True when nothing was left out and nothing required is missing.</summary>
    public bool IsComplete => !Notes.Any(n => n.Kind is Fa3NoteKind.NotMapped or Fa3NoteKind.Missing);
}

/// <summary>An invoice made from FA(3) and everything that did not go over one to one.</summary>
public sealed class FromFa3Result
{
    internal FromFa3Result(InvoiceDescriptor invoice, IReadOnlyList<Fa3Note> notes) => (Invoice, Notes) = (invoice, notes);

    /// <summary>The result, ready to be saved as Factur-X, ZUGFeRD or UBL.</summary>
    public InvoiceDescriptor Invoice { get; }

    /// <summary>Everything that was left out, changed, assumed or is missing.</summary>
    public IReadOnlyList<Fa3Note> Notes { get; }

    /// <summary>True when nothing was left out and nothing required is missing.</summary>
    public bool IsComplete => !Notes.Any(n => n.Kind is Fa3NoteKind.NotMapped or Fa3NoteKind.Missing);
}

/// <summary>
/// Converts between the invoice model of this library (EN 16931) and the Polish FA(3). The two do
/// not cover the same things. Nothing is dropped in silence: read the notes.
/// </summary>
public static class Fa3Converter
{
    private const string TooLarge = "The amounts of this invoice are too large to calculate with. FA(3) allows 18 digits.";

    /// <summary>Makes an FA(3) invoice.</summary>
    /// <exception cref="ArgumentException">The amounts are too large to be added up. FA(3) could not hold them.</exception>
    public static ToFa3Result ToFa3(InvoiceDescriptor invoice, Fa3Options? options = null)
    {
        if (invoice is null) throw new ArgumentNullException(nameof(invoice));
        try
        {
            return new ToFa3Conversion(invoice, options ?? new Fa3Options()).Run();
        }
        catch (OverflowException e)
        {
            throw new ArgumentException(TooLarge, nameof(invoice), e);
        }
    }

    /// <summary>Makes an EN 16931 invoice.</summary>
    /// <exception cref="ArgumentException">
    /// The amounts are too large to be added up. A file that passes PolishRules.Fa3 never has such amounts.
    /// </exception>
    public static FromFa3Result FromFa3(Fa3Invoice invoice)
    {
        if (invoice is null) throw new ArgumentNullException(nameof(invoice));
        try
        {
            return new FromFa3Conversion(invoice).Run();
        }
        catch (OverflowException e)
        {
            throw new ArgumentException(TooLarge, nameof(invoice), e);
        }
    }
}

/// <summary>Code tables both directions need.</summary>
internal static class Fa3Codes
{
    /// <summary>EU countries as VAT number prefixes, with Northern Ireland.</summary>
    public static readonly HashSet<string> EuPrefixes = new(("AT BE BG CY CZ DK EE FI FR DE EL HR HU IE IT LV LT LU MT NL PL PT RO SK SI ES SE XI").Split(' '));

    public static readonly (QuantityCodes Code, string Text)[] Units =
    {
        (QuantityCodes.H87, "szt."), (QuantityCodes.C62, "szt."), (QuantityCodes.KGM, "kg"), (QuantityCodes.GRM, "g"),
        (QuantityCodes.TNE, "t"), (QuantityCodes.LTR, "l"), (QuantityCodes.MLT, "ml"), (QuantityCodes.MTR, "m"),
        (QuantityCodes.MTK, "m2"), (QuantityCodes.MTQ, "m3"), (QuantityCodes.KMT, "km"), (QuantityCodes.HUR, "godz."),
        (QuantityCodes.MIN, "min"), (QuantityCodes.DAY, "dzień"), (QuantityCodes.MON, "miesiąc"), (QuantityCodes.ANN, "rok"),
        (QuantityCodes.KWH, "kWh"), (QuantityCodes.MWH, "MWh"), (QuantityCodes.SET, "kpl."), (QuantityCodes.PR, "para"),
        (QuantityCodes.XPK, "opak."),
    };
}
