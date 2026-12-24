namespace EveryInvoice.Validation.Pipeline;

/// <summary>Names for profile ids, so a message can say what a document claims to be.</summary>
internal static class KnownProfiles
{
    public static string? NameOf(string id) => id switch
    {
        "urn:factur-x.eu:1p0:minimum" => "Factur-X / ZUGFeRD MINIMUM",
        "urn:factur-x.eu:1p0:basicwl" => "Factur-X / ZUGFeRD BASIC WL",
        "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic" => "Factur-X / ZUGFeRD BASIC",
        "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended" => "Factur-X / ZUGFeRD EXTENDED",
        "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0" => "Peppol BIS Billing 3",
        _ when id.StartsWith("urn:cen.eu:en16931:2017#compliant#urn:xoev-de:kosit:standard:xrechnung_", StringComparison.Ordinal)
            => "an XRechnung version before 3.0",
        _ when id.StartsWith("urn:ferd:", StringComparison.Ordinal) || id.StartsWith("urn:zugferd.de:", StringComparison.Ordinal)
            => "an old ZUGFeRD version",
        _ => null,
    };
}
