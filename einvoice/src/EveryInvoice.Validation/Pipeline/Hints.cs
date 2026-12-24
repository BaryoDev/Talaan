namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Our own short explanations for the most common rules, in English and German. They say what to
/// change and never replace the official text, which is always reported next to them.
/// </summary>
internal static class Hints
{
    public sealed class Hint
    {
        public Hint(string english, string german) { English = english; German = german; }
        public string English { get; }
        public string German { get; }
    }

    public static Hint? For(string ruleId) =>
        Fixed.TryGetValue(ruleId, out var hint) ? hint : ForVatCategory(ruleId);

    private static readonly Dictionary<string, Hint> Fixed = new(StringComparer.Ordinal)
    {
        ["BR-DE-1"] = new("Add payment instructions (BG-16): how the buyer should pay, for example a bank transfer with IBAN.",
            "Zahlungsangaben (BG-16) ergänzen: wie der Käufer zahlen soll, zum Beispiel Überweisung mit IBAN."),
        ["BR-DE-2"] = new("Add a contact for the seller: name, phone and e-mail.",
            "Ansprechpartner des Verkäufers ergänzen: Name, Telefon und E-Mail."),
        ["BR-DE-3"] = new("Add the city to the seller's address.", "Ort in der Anschrift des Verkäufers ergänzen."),
        ["BR-DE-4"] = new("Add the post code to the seller's address.", "Postleitzahl in der Anschrift des Verkäufers ergänzen."),
        ["BR-DE-5"] = new("Add the name of the seller's contact person or department.", "Namen des Ansprechpartners oder der Abteilung beim Verkäufer ergänzen."),
        ["BR-DE-6"] = new("Add the phone number of the seller's contact.", "Telefonnummer des Ansprechpartners beim Verkäufer ergänzen."),
        ["BR-DE-7"] = new("Add the e-mail address of the seller's contact.", "E-Mail-Adresse des Ansprechpartners beim Verkäufer ergänzen."),
        ["BR-DE-8"] = new("Add the city to the buyer's address.", "Ort in der Anschrift des Käufers ergänzen."),
        ["BR-DE-9"] = new("Add the post code to the buyer's address.", "Postleitzahl in der Anschrift des Käufers ergänzen."),
        ["BR-DE-10"] = new("The delivery address needs a city. Add it, or leave out the whole delivery address.",
            "Die Lieferanschrift braucht einen Ort. Ergänzen oder die Lieferanschrift ganz weglassen."),
        ["BR-DE-11"] = new("The delivery address needs a post code. Add it, or leave out the whole delivery address.",
            "Die Lieferanschrift braucht eine Postleitzahl. Ergänzen oder die Lieferanschrift ganz weglassen."),
        ["BR-DE-14"] = new("Every VAT breakdown needs a rate. Use 0 for categories without VAT.",
            "Jede Steueraufschlüsselung braucht einen Steuersatz. Bei Kategorien ohne Umsatzsteuer 0 angeben."),
        ["BR-DE-15"] = new("Add the buyer reference (BT-10). Public buyers in Germany give you a Leitweg-ID for this; for other buyers any reference they named will do.",
            "Käuferreferenz (BT-10) ergänzen. Öffentliche Auftraggeber geben dafür eine Leitweg-ID vor, sonst genügt eine vom Käufer genannte Referenz."),
        ["BR-DE-16"] = new("Add the seller's VAT id or tax number.", "USt-IdNr. oder Steuernummer des Verkäufers ergänzen."),
        ["BR-DE-17"] = new("Use one of the invoice types the rule lists, for example 380 for a normal invoice or 381 for a credit note.",
            "Eine der in der Regel genannten Rechnungsarten verwenden, zum Beispiel 380 für eine normale Rechnung oder 381 für eine Gutschrift."),
        ["BR-DE-18"] = new("The cash discount text (Skonto) must follow a fixed pattern and end with a line break, for example #SKONTO#TAGE=14#PROZENT=2.00#",
            "Die Skontoangabe muss einem festen Muster folgen und mit einem Zeilenumbruch enden, zum Beispiel #SKONTO#TAGE=14#PROZENT=2.00#"),
        ["BR-DE-19"] = new("The account number for the SEPA transfer is not a valid IBAN. Check it for typing errors.",
            "Die Kontonummer für die SEPA-Überweisung ist keine gültige IBAN. Bitte auf Tippfehler prüfen."),
        ["BR-DE-20"] = new("The account to be debited is not a valid IBAN. Check it for typing errors.",
            "Das zu belastende Konto ist keine gültige IBAN. Bitte auf Tippfehler prüfen."),
        ["BR-DE-21"] = new("The document does not declare the current XRechnung profile (BT-24).",
            "Das Dokument nennt nicht die aktuelle XRechnung-Kennung (BT-24)."),
        ["BR-DE-22"] = new("Two attachments have the same file name. Give each its own name.",
            "Zwei Anlagen haben denselben Dateinamen. Jede Anlage braucht einen eigenen Namen."),
        ["BR-DE-23-a"] = new("The payment type is a bank transfer, so the bank account of the payee is needed.",
            "Zahlungsart ist Überweisung, daher wird die Bankverbindung des Empfängers benötigt."),
        ["BR-DE-23-b"] = new("The payment type is a bank transfer, so remove the card and direct debit details.",
            "Zahlungsart ist Überweisung, daher Angaben zu Karte und Lastschrift entfernen."),
        ["BR-DE-24-a"] = new("The payment type is a card payment, so the card details are needed.",
            "Zahlungsart ist Kartenzahlung, daher werden die Kartenangaben benötigt."),
        ["BR-DE-24-b"] = new("The payment type is a card payment, so remove the transfer and direct debit details.",
            "Zahlungsart ist Kartenzahlung, daher Angaben zu Überweisung und Lastschrift entfernen."),
        ["BR-DE-25-a"] = new("The payment type is a direct debit, so the mandate details are needed.",
            "Zahlungsart ist Lastschrift, daher werden die Angaben zum Mandat benötigt."),
        ["BR-DE-25-b"] = new("The payment type is a direct debit, so remove the transfer and card details.",
            "Zahlungsart ist Lastschrift, daher Angaben zu Überweisung und Karte entfernen."),
        ["BR-DE-26"] = new("A corrected invoice (type 384) should name the invoice it corrects.",
            "Eine korrigierte Rechnung (Art 384) sollte die ursprüngliche Rechnung nennen."),
        ["BR-DE-27"] = new("The seller's phone number should contain at least three digits.",
            "Die Telefonnummer des Verkäufers sollte mindestens drei Ziffern enthalten."),
        ["BR-DE-28"] = new("The seller's e-mail address does not look like an e-mail address.",
            "Die E-Mail-Adresse des Verkäufers sieht nicht wie eine E-Mail-Adresse aus."),
        ["BR-DE-30"] = new("A direct debit needs the creditor identifier (Gläubiger-ID).",
            "Für eine Lastschrift wird die Gläubiger-Identifikationsnummer benötigt."),
        ["BR-DE-31"] = new("A direct debit needs the IBAN of the account to be debited.",
            "Für eine Lastschrift wird die IBAN des zu belastenden Kontos benötigt."),
        ["BR-DE-TMP-32"] = new("Give the date of delivery or service, or an invoicing period.",
            "Liefer- oder Leistungsdatum oder einen Abrechnungszeitraum angeben."),

        ["BR-CO-03"] = new("Give either the tax point date or its code, not both.",
            "Entweder das Steuerdatum oder den Code dafür angeben, nicht beides."),
        ["BR-CO-04"] = new("Every invoice line needs a VAT category, for example S for the standard rate.",
            "Jede Rechnungsposition braucht eine Umsatzsteuerkategorie, zum Beispiel S für den normalen Steuersatz."),
        ["BR-CO-05"] = new("The reason code and the reason text of the allowance must mean the same.",
            "Code und Text für den Grund des Nachlasses müssen dasselbe bedeuten."),
        ["BR-CO-06"] = new("The reason code and the reason text of the charge must mean the same.",
            "Code und Text für den Grund des Zuschlags müssen dasselbe bedeuten."),
        ["BR-CO-07"] = new("The reason code and the reason text of the line allowance must mean the same.",
            "Code und Text für den Grund des Positionsnachlasses müssen dasselbe bedeuten."),
        ["BR-CO-08"] = new("The reason code and the reason text of the line charge must mean the same.",
            "Code und Text für den Grund des Positionszuschlags müssen dasselbe bedeuten."),
        ["BR-CO-09"] = new("A VAT id must start with a country code, for example DE123456789.",
            "Eine USt-IdNr. muss mit einem Länderkürzel beginnen, zum Beispiel DE123456789."),
        ["BR-CO-10"] = new("The sum of the line amounts (BT-106) does not match the lines. Add up the net amounts of all lines.",
            "Die Summe der Positionen (BT-106) passt nicht zu den Positionen. Nettobeträge aller Positionen addieren."),
        ["BR-CO-11"] = new("The total of allowances (BT-107) does not match the allowances in the document.",
            "Die Summe der Nachlässe (BT-107) passt nicht zu den einzelnen Nachlässen."),
        ["BR-CO-12"] = new("The total of charges (BT-108) does not match the charges in the document.",
            "Die Summe der Zuschläge (BT-108) passt nicht zu den einzelnen Zuschlägen."),
        ["BR-CO-13"] = new("The total without VAT (BT-109) must be: sum of lines, minus allowances, plus charges.",
            "Der Gesamtbetrag ohne Umsatzsteuer (BT-109) muss sein: Summe der Positionen minus Nachlässe plus Zuschläge."),
        ["BR-CO-14"] = new("The total VAT (BT-110) must be the sum of the VAT amounts per category.",
            "Die gesamte Umsatzsteuer (BT-110) muss die Summe der Steuerbeträge je Kategorie sein."),
        ["BR-CO-15"] = new("The total with VAT (BT-112) must be: total without VAT plus total VAT.",
            "Der Gesamtbetrag mit Umsatzsteuer (BT-112) muss sein: Betrag ohne Umsatzsteuer plus Umsatzsteuer."),
        ["BR-CO-16"] = new("The amount due (BT-115) must be: total with VAT, minus the amount already paid, plus rounding.",
            "Der fällige Betrag (BT-115) muss sein: Gesamtbetrag mit Umsatzsteuer minus bereits gezahlter Betrag plus Rundung."),
        ["BR-CO-17"] = new("The VAT amount of a category must be its taxable amount times the rate, rounded to two decimals.",
            "Der Steuerbetrag einer Kategorie muss Bemessungsgrundlage mal Steuersatz sein, auf zwei Stellen gerundet."),
        ["BR-CO-18"] = new("Add a VAT breakdown: taxable amount and VAT for each category and rate.",
            "Steueraufschlüsselung ergänzen: Bemessungsgrundlage und Steuer je Kategorie und Steuersatz."),
        ["BR-CO-19"] = new("The invoicing period needs a start date, an end date, or both.",
            "Der Abrechnungszeitraum braucht ein Anfangsdatum, ein Enddatum oder beides."),
        ["BR-CO-20"] = new("The period of an invoice line needs a start date, an end date, or both.",
            "Der Zeitraum einer Rechnungsposition braucht ein Anfangsdatum, ein Enddatum oder beides."),
        ["BR-CO-21"] = new("Say why the allowance is given, as text or as a code.", "Grund für den Nachlass als Text oder Code angeben."),
        ["BR-CO-22"] = new("Say why the charge is added, as text or as a code.", "Grund für den Zuschlag als Text oder Code angeben."),
        ["BR-CO-23"] = new("Say why the line allowance is given, as text or as a code.", "Grund für den Positionsnachlass als Text oder Code angeben."),
        ["BR-CO-24"] = new("Say why the line charge is added, as text or as a code.", "Grund für den Positionszuschlag als Text oder Code angeben."),
        ["BR-CO-25"] = new("An amount is due, so give a due date or payment terms.",
            "Es ist ein Betrag fällig, daher Fälligkeitsdatum oder Zahlungsbedingungen angeben."),
        ["BR-CO-26"] = new("The seller needs at least one identifier: seller id, register number or VAT id.",
            "Der Verkäufer braucht mindestens eine Kennung: Verkäufer-ID, Registernummer oder USt-IdNr."),
        ["BR-IC-11"] = new("An intra-community supply needs a delivery date or an invoicing period.",
            "Eine innergemeinschaftliche Lieferung braucht ein Lieferdatum oder einen Abrechnungszeitraum."),
        ["BR-IC-12"] = new("An intra-community supply needs the country the goods go to.",
            "Eine innergemeinschaftliche Lieferung braucht das Bestimmungsland."),
        ["BR-O-11"] = new("An invoice that is not subject to VAT must have only one VAT breakdown.",
            "Eine nicht steuerbare Rechnung darf nur eine Steueraufschlüsselung enthalten."),
        ["BR-O-12"] = new("The invoice is not subject to VAT, so every line must use category O.",
            "Die Rechnung ist nicht steuerbar, daher muss jede Position die Kategorie O haben."),
        ["BR-O-13"] = new("The invoice is not subject to VAT, so every allowance must use category O.",
            "Die Rechnung ist nicht steuerbar, daher muss jeder Nachlass die Kategorie O haben."),
        ["BR-O-14"] = new("The invoice is not subject to VAT, so every charge must use category O.",
            "Die Rechnung ist nicht steuerbar, daher muss jeder Zuschlag die Kategorie O haben."),
    };

    private sealed class Category
    {
        public Category(string code, string english, string german) { Code = code; English = english; German = german; }
        public string Code { get; }
        public string English { get; }
        public string German { get; }
    }

    private static readonly Dictionary<string, Category> Categories = new(StringComparer.Ordinal)
    {
        ["S"] = new("S", "standard rate", "normaler Steuersatz"),
        ["Z"] = new("Z", "zero rate", "Nullsatz"),
        ["E"] = new("E", "exempt from VAT", "steuerbefreit"),
        ["AE"] = new("AE", "reverse charge", "Umkehrung der Steuerschuldnerschaft"),
        ["IC"] = new("K", "intra-community supply", "innergemeinschaftliche Lieferung"),
        ["G"] = new("G", "export outside the EU", "Ausfuhr aus der EU"),
        ["O"] = new("O", "not subject to VAT", "nicht steuerbar"),
        ["IG"] = new("L", "Canary Islands tax (IGIC)", "Steuer der Kanarischen Inseln (IGIC)"),
        ["IP"] = new("M", "Ceuta and Melilla tax (IPSI)", "Steuer in Ceuta und Melilla (IPSI)"),
    };

    // The rules BR-S-01 to BR-S-10 and their siblings follow one numbering for all categories.
    private static Hint? ForVatCategory(string ruleId)
    {
        var parts = ruleId.Split('-');
        if (parts.Length != 3 || parts[0] != "BR" || !Categories.TryGetValue(parts[1], out var c)) return null;
        var en = $"VAT category {c.Code} ({c.English})";
        var de = $"Steuerkategorie {c.Code} ({c.German})";
        var taxed = c.Code is "S" or "L" or "M";
        switch (parts[2])
        {
            case "01":
                return new(c.Code is "S" or "L" or "M"
                        ? $"{en} is used, so the VAT breakdown needs an entry for it."
                        : $"{en} is used, so the VAT breakdown needs exactly one entry for it.",
                    c.Code is "S" or "L" or "M"
                        ? $"{de} wird verwendet, daher braucht die Steueraufschlüsselung einen Eintrag dafür."
                        : $"{de} wird verwendet, daher braucht die Steueraufschlüsselung genau einen Eintrag dafür.");
            case "02" or "03" or "04" when c.Code == "O":
                return new($"{en}: leave out the VAT ids of seller, tax representative and buyer.",
                    $"{de}: USt-IdNr. von Verkäufer, Steuervertreter und Käufer weglassen.");
            case "02" or "03" or "04" when c.Code is "AE" or "K":
                return new($"{en} needs the tax id of the seller (or of its tax representative) and the VAT id of the buyer.",
                    $"{de} braucht die Steuerkennung des Verkäufers (oder seines Steuervertreters) und die USt-IdNr. des Käufers.");
            case "02" or "03" or "04":
                return new($"{en} needs the VAT id of the seller or of its tax representative.",
                    $"{de} braucht die USt-IdNr. des Verkäufers oder seines Steuervertreters.");
            case "05" or "06" or "07":
                return c.Code switch
                {
                    "S" => new($"{en} needs a rate above 0.", $"{de} braucht einen Steuersatz über 0."),
                    "O" => new($"{en}: do not give a rate.", $"{de}: keinen Steuersatz angeben."),
                    "L" or "M" => new($"{en} needs a rate of 0 or more.", $"{de} braucht einen Steuersatz von 0 oder mehr."),
                    _ => new($"{en} needs the rate 0.", $"{de} braucht den Steuersatz 0."),
                };
            case "08":
                return new($"{en}: the taxable amount must be the net lines, minus allowances, plus charges of this category" + (taxed ? " and rate." : "."),
                    $"{de}: Die Bemessungsgrundlage muss aus Positionen minus Nachlässen plus Zuschlägen dieser Kategorie" + (taxed ? " und dieses Satzes" : "") + " bestehen.");
            case "09":
                return taxed
                    ? new($"{en}: the VAT amount must be the taxable amount times the rate.", $"{de}: Der Steuerbetrag muss Bemessungsgrundlage mal Steuersatz sein.")
                    : new($"{en}: the VAT amount must be 0.", $"{de}: Der Steuerbetrag muss 0 sein.");
            case "10":
                return taxed || c.Code == "Z"
                    ? new($"{en}: remove the exemption reason.", $"{de}: Befreiungsgrund entfernen.")
                    : new($"{en}: say why no VAT is charged, as text or as a code.", $"{de}: Grund für die fehlende Umsatzsteuer als Text oder Code angeben.");
            default:
                return null;
        }
    }
}
