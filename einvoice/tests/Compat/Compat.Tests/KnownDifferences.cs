using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Compat.Tests;

/// <summary>
/// The intended differences to the released package, as rules that turn a released document into ours.
/// The numbers are those of docs/differences-from-zugferd-csharp.md. Whatever is left after the rules is a mistake.
/// </summary>
internal static partial class KnownDifferences
{
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Ram1 = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

    /// <summary>Rules that changed something, to notice entries that no longer apply.</summary>
    public static readonly SortedDictionary<string, int> Used = new SortedDictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Rules that the last call of Apply() needed.</summary>
    [ThreadStatic]
    private static SortedSet<string> LastRules;

    [ThreadStatic]
    private static XElement OurRoot;

    public static string RulesOfLastDocument => LastRules == null ? "" : string.Join(",", LastRules);

    /// <summary>Applies all rules to both documents.</summary>
    public static (string Before, string After) Apply(string key, string before, string after)
    {
        LastRules = new SortedSet<string>(StringComparer.Ordinal);
        string[] parts = key.Split('|');
        int start = Array.FindIndex(parts, p => p.StartsWith("Version", StringComparison.Ordinal));
        string version = parts[start], profile = parts[start + 1], format = parts[start + 2];

        XDocument left = Parse(before), right = Parse(after);
        OurRoot = right.Root;
        if (key.Contains(".xml|", StringComparison.Ordinal))
        {
            if (Source != null)
            {
                UblSource(left.Root, right.Root);
                DocumentsOfSource(left.Root, right.Root);
            }
            LoadedFile(left.Root, right.Root);
            Codes(left.Root, right.Root);
            PaymentTexts("R9 payment terms of XRechnung", left.Root, right.Root);
        }
        if (format == "CII" && profile != "XRechnung")
        {
            PaymentTexts("C18 cash discount as text", left.Root, right.Root);
        }
        Reader(left.Root, right.Root);
        if (format == "UBL")
        {
            Ubl(left.Root, right.Root);
        }
        else if (version == "Version1")
        {
            Cii1(left.Root);
            // xml comments keep their parent, also if nothing else is left in it
            RemoveIfEmpty(left.Descendants(Ram1 + "ApplicableSupplyChainTradeAgreement").FirstOrDefault());
            RemoveIfEmpty(right.Descendants(Ram1 + "ApplicableSupplyChainTradeAgreement").FirstOrDefault());
        }
        else if (version == "Version20")
        {
            Cii20(left.Root, right.Root, profile);
        }
        else if (version == "Version23")
        {
            Cii23(left.Root, right.Root, profile);
        }
        return (left.ToString(), right.ToString());
    }

    // What the readers return for the same file: property, released value, our value.
    private static readonly (string Rule, Regex Property, Regex Before, Regex After)[] ReaderRules =
    {
        ("R1 missing reason codes", Pattern(@"\.ReasonCode"), Pattern("BonusForWorksAheadOfSchedule|Advertising"), Pattern("null")),
        ("R2 missing base amounts", Pattern(@"\.BasisAmount"), Pattern("0"), Pattern("null")),
        ("R2 missing base amounts", Pattern(@"\.Currency"), Pattern("AED"), Pattern(".*")),
        ("R4 type of supporting documents", Pattern(@"\.AdditionalReferencedDocuments\[\d+\]\.TypeCode"), Pattern("0"), Pattern("ReferenceDocument")),
        ("R5 name and tax id of the seller tax representative", Pattern(@"^\.SellerTaxRepresentative(\.Name|TaxRegistration.*)"), Pattern(".*"), Pattern(".*")),
        ("R8 documents of a line only from the line", Pattern(@"^\.TradeLineItems\[\d+\]\.AdditionalReferencedDocuments.*"), Pattern(".*"), Pattern(".*")),
        ("R6 accounting cost of a line", Pattern(@"^\._?ReceivableSpecifiedTradeAccountingAccounts.*"), Pattern(".*"), Pattern(@"0|\(missing\)")),
        ("R6 accounting cost of a line", Pattern(@"^\.TradeLineItems\[\d+\]\._?ReceivableSpecifiedTradeAccountingAccounts.*"), Pattern(@"0|\(missing\)"), Pattern(".*")),
        ("R7 header values only from the header", Pattern(@"^\.(InvoiceDate|InvoiceNo|BusinessProcess)"), Pattern(".*"), Pattern("null|\"\"")),
        ("R8 a line does not repeat what its sub-lines contain", Pattern(@"^\.TradeLineItems\[\d+\]\..+"), Pattern(".*"), Pattern(@"null|\(missing\)")),
        ("R8 a line does not repeat what its sub-lines contain", Pattern(@"^\.TradeLineItems\[\d+\]\..+\.Count"), Pattern(".*"), Pattern(@"\d+")),
        ("R9 payment terms of XRechnung", Pattern(@"^\.PaymentTerms.*"), Pattern(".*"), Pattern(".*")),
        ("R10 text of notes with #", Pattern(@"^\.Notes\[\d+\]\..*"), Pattern(".*"), Pattern(".*")),
        ("R11 more of UBL", Pattern(@"^\.(Payee\.Name|InvoiceReferencedDocuments.*|_InvoiceReferencedDocuments.*|AdditionalReferencedDocuments.*|(Applicable)?Taxes\[\d+\]\.(TaxPointDate|DueDateTypeCode)|TradeLineItems\[\d+\]\.OriginTradeCountry|(Buyer|Payee)\.(Global)?ID\..*)"), Pattern(@".*"), Pattern(".*")),
        ("R12 no invented codes", Pattern(@"\.(ContentCode|SubjectCode|TradeAccountTypeCode|ReferenceTypeCode|TypeCode|CategoryCode|TaxCategoryCode)"), Pattern(".+"), Pattern("null")),
        ("R13 more codes are known", Pattern(@"\.(ContentCode|SubjectCode|ReferenceTypeCode|UnitCode|SchemeID|ListID)"), Pattern("null|Unknown"), Pattern(".+")),
        ("R8 a line does not repeat what its sub-lines contain", Pattern(@"^\.TradeLineItems\[\d+\]\.(BilledQuantity|NetUnitPrice|LineTotalAmount)"), Pattern(".*"), Pattern("0")),
        ("R12 no invented codes", Pattern(@"^\.(Seller|Buyer)ElectronicAddress(\..*)?"), Pattern(".*"), Pattern(@"null|\(missing\)")),
        ("R13 more codes are known", Pattern(@"^\.(Seller|Buyer)ElectronicAddress(\..*)?"), Pattern(@"null|\(missing\)"), Pattern(".*")),
        ("R12 no invented codes", Pattern(@"\.(SchemeID|TaxType|TaxCategoryCode|ReasonCode|UnitCode)"), Pattern(".+"), Pattern("null")),
        ("R16 XRechnung extension and CVD", Pattern(@"^\.Profile"), Pattern("Unknown"), Pattern("XRechnung")),
        ("R17 creditor identifier of the payee", Pattern(@"^\.PaymentMeans\.SEPACreditorIdentifier"), Pattern("\"\""), Pattern(".+")),
        ("R12 no invented codes", Pattern(@"^\.Type"), Pattern("RequestForPayment"), Pattern("Unknown")),
        ("R12 no invented codes", Pattern(@"\.Currency"), Pattern("AED"), Pattern("Unknown")),
        ("R12 no invented codes", Pattern(@"^\.(Seller|Buyer)TaxRegistration\[\d+\]\.SchemeID"), Pattern("FC"), Pattern("Unknown")),
        ("R2 currency of the amount", Pattern(@"^\.TradeLineItems\[\d+\]\.SpecifiedTradeAllowanceCharges\[\d+\]\.Currency"), Pattern("[A-Z]{3}"), Pattern("Unknown|\\d+")),
        ("R12 no invented codes", Pattern(@"\._?ReceivableSpecifiedTradeAccountingAccounts\[\d+\]\.TradeAccountTypeCode"), Pattern("0"), Pattern("\\d+")),
        ("R15 AED as tax currency", Pattern(@"^\.(TaxCurrency|TaxTotalAmountInAccountingCurrency)"), Pattern("null"), Pattern(".+")),
        ("R14 VAT is VA", Pattern(@"\.SchemeID"), Pattern("FC"), Pattern("VA")),
        ("R3 creditor identifier is no seller id", Pattern(@"^\.Seller\.(Global)?ID\.(ID|SchemeID)"), Pattern(".*"), Pattern(".*")),
    };

    private static Regex Pattern(string pattern)
    {
        return new Regex("(?:" + pattern + ")$", RegexOptions.CultureInvariant);
    }

    /// <summary>Differences that are not between two documents: exceptions and what the readers return.</summary>
    /// <returns>null if all differences are documented, otherwise the first one that is not</returns>
    public static string FirstUnknown(string before, string after)
    {
        return Unknown(before, after).FirstOrDefault();
    }

    /// <summary>All differences that are not documented.</summary>
    public static IEnumerable<string> Unknown(string before, string after)
    {
        if (before.StartsWith("EXCEPTION System.NullReferenceException", StringComparison.Ordinal) && after.TrimStart('\uFEFF').StartsWith("<", StringComparison.Ordinal))
        {
            Use("U15 no exception for accounts without payment means and charges without tax");
            yield break;
        }
        if (Regex.IsMatch(before, "^EXCEPTION System.NotImplementedException: Invoice type \\w+ not implemented in UBL writer") && after.TrimStart('\uFEFF').StartsWith("<", StringComparison.Ordinal))
        {
            Use("U30 credit notes stay credit notes, all types can be saved");
            yield break;
        }
        if (before.StartsWith("EXCEPTION System.InvalidOperationException: Nullable object must have a value", StringComparison.Ordinal) && Regex.IsMatch(after[..Math.Min(4000, after.Length)], "urn:(zugferd.de:2p0|factur-x.eu:1p0):(minimum|basicwl)"))
        {
            Use("Z1 elements unknown to Minimum and BasicWL");
            yield break;
        }
        if (after.StartsWith("EXCEPTION s2industries.ZUGFeRD.UnsupportedException: The InvoiceType of the invoice is not known", StringComparison.Ordinal))
        {
            Use("R12 no invented codes");
            yield break;
        }
        if (after.StartsWith("EXCEPTION s2industries.ZUGFeRD.MissingDataException: Advance payment tax amount, type and category are required", StringComparison.Ordinal)
            && Regex.IsMatch(before, @"\.AdvancePayments\[\d+\]\.IncludedTradeTaxes\[\d+\]\.(TypeCode|CategoryCode) = (\d+|AAA|A)\n") && Named(Source, "IncludedTradeTax").Elements().Any(e => e.Name.LocalName is "TypeCode" or "CategoryCode" && int.TryParse(e.Value, out _)))
        {
            Use("R12 no invented codes");
            yield break;
        }
        if (after.StartsWith("EXCEPTION s2industries.ZUGFeRD.UnsupportedException: The invoice has a tax number whose TaxRegistrationSchemeID is not known", StringComparison.Ordinal)
            && Regex.IsMatch(before, "schemeID=\"Unknown\"|<cbc:ID>(Unknown|ID)</cbc:ID>"))
        {
            Use("R12 no invented codes");
            yield break;
        }
        if (!before.StartsWith(" : InvoiceDescriptor", StringComparison.Ordinal) || !after.StartsWith(" : InvoiceDescriptor", StringComparison.Ordinal))
        {
            yield return "  released: " + before[..Math.Min(300, before.Length)] + "\n  ours:     " + after[..Math.Min(300, after.Length)] + "\n";
            yield break;
        }
        Dictionary<string, string> left = Properties(before), right = Properties(after);
        AlignLines(left, right);
        bool terms = SamePaymentTerms(right);
        foreach (string property in left.Keys.Union(right.Keys))
        {
            string l = left.TryGetValue(property, out string value) ? value : "(missing)", r = right.TryGetValue(property, out value) ? value : "(missing)";
            if (l == r)
            {
                continue;
            }
            string rule = RuleOfProperty(property, l, r) ?? ReaderRules.FirstOrDefault(x => x.Property.IsMatch(property) && x.Before.IsMatch(l) && x.After.IsMatch(r)).Rule;
            if (rule != null && Source != null && r is not ("null" or "(missing)" or "0" or "Unknown") && !property.EndsWith(".Count", StringComparison.Ordinal) && !(terms && property.StartsWith(".PaymentTerms", StringComparison.Ordinal)) && !InSource(property, r))
            {
                rule = null; // the rule fits, but the value is not from the file
            }
            if (rule != null && Source != null && rule.StartsWith("R12", StringComparison.Ordinal) && r is "null" or "(missing)" or "Unknown" && l != "0" && InSource(l) && !IsMisreadNumber(l) && !AcceptedLoss(property, l))
            {
                rule = null; // the file has this code
            }
            if (rule == null)
            {
                yield return "  " + property + "\n  released: " + l + "\n  ours:     " + r + "\n";
                continue;
            }
            Use(rule);
        }
    }

    private static Dictionary<string, string> Properties(string dump)
    {
        Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
        string last = null;
        foreach (string line in dump.Split('\n'))
        {
            int separator = line.StartsWith('.') ? line.IndexOf(" = ", StringComparison.Ordinal) : -1;
            if (separator > 0)
            {
                last = line[..separator];
                result[last] = line[(separator + 3)..];
            }
            else if (last != null && !line.StartsWith('.'))
            {
                result[last] += "\n" + line; // text with line breaks
            }
        }
        return result;
    }

    private static XDocument Parse(string text)
    {
        XDocument document = XDocument.Parse(text.TrimStart('\uFEFF'));
        // Xml comments follow the elements they describe.
        document.DescendantNodes().OfType<XComment>().Remove();
        return document;
    }

    /// <summary>What only our reader finds in UBL files, after saving in another format.</summary>
    private static void LoadedFile(XElement old, XElement ours)
    {
        const string rule = "R11 more of UBL";
        foreach (string name in new[] { "AdditionalReferencedDocument", "InvoiceReferencedDocument", "TaxPointDate", "DueDateTypeCode", "OriginTradeCountry" })
        {
            XElement[] found = Named(ours, name).Where(e => name != "AdditionalReferencedDocument" || e.Elements().Any(c => c.Name.LocalName == "TypeCode" && c.Value == "50")).ToArray();
            int known = Named(old, name).Count(e => name != "AdditionalReferencedDocument" || e.Elements().Any(c => c.Name.LocalName == "TypeCode" && c.Value == "50"));
            Remove(rule, found.Skip(known));
        }
        foreach (XElement payee in Named(ours, "PayeeTradeParty").Where(p => !Named(old, "PayeeTradeParty").Elements().Any(e => e.Name.LocalName == "Name")))
        {
            Remove(rule, payee.Elements().Where(e => e.Name.LocalName == "Name"));
            RemoveIfEmpty(payee);
        }
        if (!Named(old, "AdditionalReferencedDocument").Elements().Any(e => e.Name.LocalName == "URIID"))
        {
            Remove(rule, Named(ours, "AdditionalReferencedDocument").Elements().Where(e => e.Name.LocalName == "URIID"));
        }
        Remove(rule, ours.Elements(Cac + "OriginatorDocumentReference").Skip(old.Elements(Cac + "AdditionalDocumentReference").Count(d => (string)d.Element(Cbc + "DocumentTypeCode") == "50")));
    }

    /// <summary>Payment terms as lines of text; days and percentage in elements count as the text they come from.</summary>
    private static string[] PaymentLines(XElement root)
    {
        List<string> lines = new List<string>();
        foreach (XElement terms in Named(root, "SpecifiedTradePaymentTerms").Concat(root.Elements(Cac + "PaymentTerms")))
        {
            foreach (XElement e in terms.Elements())
            {
                if (e.Name.LocalName is "Description" or "Note")
                {
                    lines.AddRange(e.Value.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
                }
                else if (e.Name.LocalName is "ApplicableTradePaymentDiscountTerms" or "ApplicableTradePaymentPenaltyTerms")
                {
                    string Get(string name) => e.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value;
                    if (Get("BasisPeriodMeasure") != null)
                    {
                        lines.Add((e.Name.LocalName.Contains("Discount") ? "#SKONTO#TAGE=" : "#VERZUG#TAGE=") + Get("BasisPeriodMeasure") + "#PROZENT=" + Get("CalculationPercent")
                            + (Get("BasisAmount") == null ? "" : "#BASISBETRAG=" + Get("BasisAmount")) + "#");
                    }
                }
            }
        }
        return lines.Select(l => Regex.Replace(Regex.Replace(l, @"Verzugszinsen nach (-?\d+) Tagen: (-?[0-9.]+) %(?: auf (-?[0-9.]+))?",
                m => "#VERZUG#TAGE=" + m.Groups[1].Value + "#PROZENT=" + m.Groups[2].Value + (m.Groups[3].Success ? "#BASISBETRAG=" + m.Groups[3].Value : "") + "#"), @"=(-?\d+)(\.\d+)?(?=#)",
                m => "=" + decimal.Parse(m.Groups[1].Value + m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))
            .Distinct().OrderBy(l => l, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Other places and order for the same payment terms.</summary>
    private static void PaymentTexts(string rule, XElement old, XElement ours)
    {
        string[] left = PaymentLines(old), right = PaymentLines(ours);
        bool IsStructured(string line) => Regex.IsMatch(line, "#(SKONTO|VERZUG)#", RegexOptions.IgnoreCase);
        // Ours has all lines. The released package lost those that it had read as days and percentage, or changed them.
        if (!right.Any(IsStructured) || right.Length < left.Length || !left.Where(l => !IsStructured(l)).All(right.Contains))
        {
            return;
        }
        if (rule.StartsWith("C18", StringComparison.Ordinal) && left.SequenceEqual(right) && old.ToString() == ours.ToString())
        {
            return;
        }
        Use(rule);
        string[] dates = new[] { old, ours }.Select(r => Named(r, "SpecifiedTradePaymentTerms").Elements().FirstOrDefault(e => e.Name.LocalName == "DueDateDateTime")?.Value).ToArray();
        if (dates[0] == dates[1] && Named(old, "SpecifiedTradePaymentTerms").Length > 1 && Named(ours, "SpecifiedTradePaymentTerms").Length == 1)
        {
            // one group instead of several, with the first due date
            Named(old, "SpecifiedTradePaymentTerms").Concat(Named(ours, "SpecifiedTradePaymentTerms")).Remove();
        }
        foreach (XElement root in new[] { old, ours })
        {
            XElement[] groups = Named(root, "SpecifiedTradePaymentTerms").Concat(root.Elements(Cac + "PaymentTerms")).ToArray();
            groups.Elements().Where(e => e.Name.LocalName is "Description" or "Note" or "ApplicableTradePaymentDiscountTerms" or "ApplicableTradePaymentPenaltyTerms").Remove();
            foreach (XElement group in groups)
            {
                RemoveIfEmpty(group);
            }
        }
    }

    /// <summary>Codes that the released package invented or did not know, after saving the file again.</summary>
    private static void Codes(XElement old, XElement ours)
    {
        foreach ((string group, string[] codes) in new[] { ("IncludedNote", new[] { "ContentCode", "SubjectCode" }), ("AdditionalReferencedDocument", new[] { "ReferenceTypeCode" }) })
        {
            foreach ((XElement element, XElement ourElement) in Named(old, group).Zip(Named(ours, group)).Where(p => DocumentId(p.First)?.Value == DocumentId(p.Second)?.Value).ToArray())
            {
                foreach (string code in codes)
                {
                    XElement[] left = element.Elements().Where(e => e.Name.LocalName == code).ToArray(), right = ourElement.Elements().Where(e => e.Name.LocalName == code).ToArray();
                    if (left.Length != right.Length)
                    {
                        Remove("R12 no invented codes", left);
                        Remove("R13 more codes are known", right);
                    }
                }
            }
        }
        foreach (XElement id in Named(old, "SpecifiedTaxRegistration").Elements().Where(i => (string)i.Attribute("schemeID") == "Unknown").ToArray())
        {
            Use("R13 more codes are known");
            id.SetAttributeValue("schemeID", "FC");
        }
        foreach ((XElement tax, XElement ourTax) in TaxesOfLines(old).Zip(TaxesOfLines(ours)).Where(p => p.First != null).ToArray())
        {
            string category = (string)(tax.Element(Cbc + "ID") ?? tax.Elements().FirstOrDefault(e => e.Name.LocalName == "CategoryCode"));
            if (category == "A" && (ourTax == null || !ourTax.Elements().Any(e => e.Name.LocalName is "ID" or "CategoryCode")))
            {
                // the rate stays, if we write one
                XElement parent = tax.Parent;
                string[] kept = ourTax?.Elements().Select(e => e.Name.LocalName).ToArray() ?? Array.Empty<string>();
                Remove("R12 no invented codes", tax.Elements().Where(e => !kept.Contains(e.Name.LocalName)));
                RemoveIfEmpty(tax);
                RemoveIfEmpty(parent);
            }
        }
        foreach ((string name, string code) in new[] { ("SpecifiedTradeAllowanceCharge", "ReasonCode"), ("AllowanceCharge", "AllowanceChargeReasonCode") })
        {
            foreach ((XElement charge, XElement ourCharge) in Named(old, name).Zip(Named(ours, name)).ToArray())
            {
                if (!ourCharge.Elements().Any(e => e.Name.LocalName == code))
                {
                    Remove("R12 no invented codes", charge.Elements().Where(e => e.Name.LocalName == code));
                }
            }
        }
        foreach (XElement id in ours.Descendants().Where(e => (string)e.Attribute("schemeID") is "XR01" or "XR02" or "XR03").ToArray())
        {
            Use("R13 more codes are known");
            if (id.Name.LocalName is "GlobalID" or "URIID" or "EndpointID" || id.Parent.Name == Cac + "StandardItemIdentification")
            {
                XElement parent = id.Parent;
                id.Remove();
                RemoveIfEmpty(parent);
            }
            else
            {
                id.Attribute("schemeID").Remove();
            }
        }
        // 0321 is no scheme, 321 neither
        foreach (XElement id in old.Descendants().Where(e => (string)e.Attribute("schemeID") == "321").ToArray())
        {
            Use("R12 no invented codes");
            if (id.Name.LocalName is "GlobalID" or "URIID" or "EndpointID" || id.Parent.Name == Cac + "StandardItemIdentification")
            {
                XElement parent = id.Parent;
                id.Remove();
                RemoveIfEmpty(parent);
            }
            else
            {
                id.Attribute("schemeID").Remove();
            }
        }
        foreach (XElement unit in old.Descendants().Where(e => (string)e.Attribute("unitCode") == "").ToArray())
        {
            int position = Array.IndexOf(old.Descendants(unit.Name).ToArray(), unit);
            XElement same = ours.Descendants(unit.Name).ElementAtOrDefault(position);
            string unitCode = same?.Value == unit.Value ? (string)same.Attribute("unitCode") : null;
            if (!string.IsNullOrEmpty(unitCode))
            {
                Use("R13 more codes are known");
                unit.SetAttributeValue("unitCode", unitCode);
            }
        }
        // documents of the first line in all lines
        foreach ((XElement line, XElement ourLine) in DocumentsOfLines(old).Zip(DocumentsOfLines(ours)).ToArray())
        {
            string[] own = ourLine.Elements().Where(IsLineDocument).Select(d => d.Value).ToArray();
            Remove("R8 a line does not repeat what its sub-lines contain", line.Elements().Where(d => IsLineDocument(d) && !own.Contains(d.Value)
                && DocumentsOfLines(old).Where(l => l != line).Elements().Any(o => o.Name == d.Name && o.Value == d.Value)));
        }
        if (Named(old, "ReceivableSpecifiedTradeAccountingAccount").Count(InHeader) > Named(ours, "ReceivableSpecifiedTradeAccountingAccount").Count(InHeader))
        {
            string[] own = Named(ours, "ReceivableSpecifiedTradeAccountingAccount").Where(InHeader).Select(a => a.Value).ToArray();
            Remove("R6 accounting cost of a line", Named(old, "ReceivableSpecifiedTradeAccountingAccount").Where(a => InHeader(a) && !own.Contains(a.Value)));
        }
        XElement urn = ours.Descendants().FirstOrDefault(e => e.Value.StartsWith("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0#", StringComparison.Ordinal) && !e.HasElements);
        if (urn != null && old.Descendants(urn.Name).FirstOrDefault(e => e.Value == ProfileUrn) is XElement oldUrn)
        {
            Use("R16 XRechnung extension and CVD");
            oldUrn.Value = urn.Value;
        }
        Remove("R13 more codes are known", ours.Descendants().Where(e => (string)e.Attribute("listID") == "CVD").Select(e => e.Parent));
        Remove("R12 no invented codes", old.Descendants(Ram + "ReceivableSpecifiedTradeAccountingAccount").Elements(Ram + "TypeCode").Where(c => c.Value == "0"));
        foreach (XElement id in Named(old, "SellerTradeParty").Elements().Where(e => e.Name.LocalName == "ID" && !e.HasAttributes).ToArray())
        {
            // the creditor identifier, which now is in its own element only
            if (IsCreditorId(id.Value) && !Named(ours, "SellerTradeParty").Elements().Any(e => e.Name.LocalName == "ID" && e.Value == id.Value))
            {
                Remove("R3 creditor identifier is no seller id", new[] { id });
            }
        }
        foreach (XElement id in old.Elements(Cac + "AccountingSupplierParty").Descendants(Cac + "PartyIdentification").Elements(Cbc + "ID").Where(e => !e.HasAttributes).ToArray())
        {
            if (IsCreditorId(id.Value) && !ours.Elements(Cac + "AccountingSupplierParty").Descendants(Cac + "PartyIdentification").Elements(Cbc + "ID").Any(e => !e.HasAttributes && e.Value == id.Value))
            {
                Remove("R3 creditor identifier is no seller id", new[] { id.Parent });
            }
        }
        if (!Named(old, "CreditorReferenceID").Any(e => e.Value.Length > 0))
        {
            Remove("R17 creditor identifier of the payee", Named(ours, "CreditorReferenceID"));
        }
        if (!old.Descendants().Any(e => (string)e.Attribute("schemeID") == "SEPA"))
        {
            Remove("R17 creditor identifier of the payee", ours.Descendants().Where(e => (string)e.Attribute("schemeID") == "SEPA").Select(e => e.Parent));
        }
        if (!old.Descendants().Any(e => !string.IsNullOrEmpty((string)e.Attribute("schemeAgencyID"))))
        {
            Remove("R17 creditor identifier of the payee", ours.Descendants().Where(e => e.Attribute("schemeAgencyID") != null && e.Parent.Name.LocalName == "SpecifiedTradeSettlementPaymentMeans"));
        }
        foreach (XElement amount in old.Descendants().Where(e => (string)e.Attribute("currencyID") == "AED").ToArray())
        {
            Use("R12 no invented codes");
            amount.SetAttributeValue("currencyID", (string)ours.Descendants().Attributes("currencyID").FirstOrDefault());
        }
        XElement[] taxIds = Named(old, "SpecifiedTaxRegistration").Elements().ToArray(), ourTaxIds = Named(ours, "SpecifiedTaxRegistration").Elements().ToArray();
        foreach (XElement id in ourTaxIds.Where(i => (string)i.Attribute("schemeID") == "VA" && !taxIds.Any(t => t.Value == i.Value && (string)t.Attribute("schemeID") == "VA")
            && (Source == null || Source.Descendants().Any(e => e.Value == i.Value && (string)e.Attribute("schemeID") == "VAT"))))
        {
            // a tax number that was no VAT number for the released package, which does not write it in small profiles
            Use("R14 VAT is VA");
            id.SetAttributeValue("schemeID", "FC");
            if (!taxIds.Any(t => t.Value == id.Value))
            {
                id.Parent.Remove();
            }
        }
        foreach (XElement id in old.Descendants(Cac + "TaxScheme").Elements(Cbc + "ID").Where(i => i.Value == "ID").ToArray())
        {
            string number = (string)id.Parent.Parent.Element(Cbc + "CompanyID");
            XElement ourId = ours.Descendants(Cac + "PartyTaxScheme").Where(s => (string)s.Element(Cbc + "CompanyID") == number).Elements(Cac + "TaxScheme").Elements(Cbc + "ID").FirstOrDefault();
            if (ourId?.Value == "VAT")
            {
                Use("R14 VAT is VA");
                id.Value = "VAT";
            }
        }
        foreach (XElement id in ours.Descendants().Where(e => (string)e.Attribute("schemeID") is "AAD" or "AIR"
            && !old.Descendants(e.Name).Any(o => o.Value == e.Value && o.Attribute("schemeID") != null)).ToArray())
        {
            Use("R13 more codes are known");
            id.Attribute("schemeID").Remove();
        }
        foreach (XElement id in old.Descendants(Cac + "TaxScheme").Elements(Cbc + "ID").Where(i => i.Value == "Unknown"))
        {
            Use("R13 more codes are known");
            id.Value = "ID";
        }
    }

    /// <summary>Effects of the reader on files that were loaded and saved again.</summary>
    private static void Reader(XElement old, XElement ours)
    {
        foreach (string name in new[] { "SpecifiedTradeAllowanceCharge", "AppliedTradeAllowanceCharge", "AllowanceCharge" })
        {
            // Header and lines on their own: ours can have more charges in the header (C5, U6).
            foreach ((XElement charge, XElement ourCharge) in Named(old, name).Where(InHeader).Zip(Named(ours, name).Where(InHeader))
                         .Concat(Named(old, name).Where(c => !InHeader(c)).Zip(Named(ours, name).Where(c => !InHeader(c)))))
            {
                XElement code = charge.Elements().FirstOrDefault(e => e.Name.LocalName is "ReasonCode" or "AllowanceChargeReasonCode");
                if (code != null && code.Value is "41" or "AA" && ourCharge.Element(code.Name) == null && ChargeWithout(ourCharge, "ReasonCode", "AllowanceChargeReasonCode"))
                {
                    Remove("R1 missing reason codes", new[] { code });
                }
                XElement basis = charge.Elements().FirstOrDefault(e => e.Name.LocalName is "BasisAmount" or "BaseAmount");
                if (basis != null && Number(new[] { basis }) == 0 && ourCharge.Element(basis.Name) == null && ChargeWithout(ourCharge, "BasisAmount", "BaseAmount"))
                {
                    Remove("R2 missing base amounts", new[] { basis });
                }
            }
        }
        string[] accounts = { "AccountingCost", "ReceivableSpecifiedTradeAccountingAccount" };
        ILookup<bool, XElement> costs = accounts.SelectMany(n => Named(old, n)).ToLookup(InHeader), ourCosts = accounts.SelectMany(n => Named(ours, n)).ToLookup(InHeader);
        if (!ourCosts[true].Any() && (Source == null || !accounts.SelectMany(n => Named(Source, n)).Any(InHeader)))
        {
            Remove("R6 accounting cost of a line", costs[true]);
        }
        if (!costs[false].Any())
        {
            Remove("R6 accounting cost of a line", ourCosts[false]);
        }
        foreach (XElement party in Named(old, "SellerTaxRepresentativeTradeParty").Where(p => !p.Elements().Any(e => e.Name.LocalName == "Name")
                     && Named(ours, "SellerTaxRepresentativeTradeParty").Elements().Any(e => e.Name.LocalName == "Name")))
        {
            Remove("R5 name and tax id of the seller tax representative", Named(ours, "SellerTaxRepresentativeTradeParty").Elements()
                .Where(e => e.Name.LocalName is "Name" or "SpecifiedTaxRegistration"));
        }
        bool set = Named(ours, "AdditionalReferencedDocument").Elements().Any(e => e.Name.LocalName == "TypeCode" && e.Value == "0"); // by the caller
        foreach (XElement code in Named(old, "AdditionalReferencedDocument").Elements().Where(e => e.Name.LocalName == "TypeCode" && e.Value == "0" && !set))
        {
            Use("R4 type of supporting documents");
            code.Value = "916";
        }
    }

    private const string ProfileUrn = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0";

    /// <summary>The tax element of each line, null if a line has none.</summary>
    private static XElement[] TaxesOfLines(XElement root)
    {
        return root.Descendants().Where(e => e.Name.LocalName is "IncludedSupplyChainTradeLineItem" or "InvoiceLine" or "CreditNoteLine" or "SubInvoiceLine")
            .Select(l => l.Name.Namespace == Cac ? l.Element(Cac + "Item")?.Element(Cac + "ClassifiedTaxCategory") : l.Elements().Elements().FirstOrDefault(e => e.Name.LocalName == "ApplicableTradeTax")).ToArray();
    }

    /// <summary>The elements that hold the documents of a line, in all formats.</summary>
    private static XElement[] DocumentsOfLines(XElement root)
    {
        return root.Descendants().Where(e => e.Name.LocalName is "SpecifiedLineTradeAgreement" or "SpecifiedLineTradeSettlement" or "SpecifiedSupplyChainTradeAgreement" or "InvoiceLine" or "CreditNoteLine" or "SubInvoiceLine").ToArray();
    }

    private static bool IsLineDocument(XElement e)
    {
        return e.Name.LocalName == "AdditionalReferencedDocument" || e.Name == Cac + "DocumentReference";
    }

    private static bool InHeader(XElement charge)
    {
        return charge.Parent.Parent == null || charge.Parent.Name.LocalName is "ApplicableHeaderTradeSettlement" or "ApplicableSupplyChainTradeSettlement";
    }

    private static XElement[] Named(XElement root, string name)
    {
        return root.Descendants().Where(e => e.Name.LocalName == name).ToArray();
    }

    private static void Cii23(XElement old, XElement ours, string profile)
    {
        XElement transaction = old.Elements().First(e => e.Name.LocalName == "SupplyChainTradeTransaction");
        XElement ourTransaction = ours.Elements().First(e => e.Name.LocalName == "SupplyChainTradeTransaction");
        XElement settlement = transaction.Element(Ram + "ApplicableHeaderTradeSettlement");
        XElement ourSettlement = ourTransaction.Element(Ram + "ApplicableHeaderTradeSettlement");
        bool extended = profile == "Extended";

        if (profile == "Minimum")
        {
            Minimum(transaction);
            // xml comments keep their parent, also if nothing else is left in it
            RemoveIfEmpty(ourTransaction.Element(Ram + "ApplicableHeaderTradeAgreement"));
            RemoveIfEmpty(ourSettlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation"));
        }
        if (!extended)
        {
            Remove("C1 one contact name", old.Descendants(Ram + "DefinedTradeContact")
                .Where(c => c.Element(Ram + "PersonName") != null).Elements(Ram + "DepartmentName"));
            Remove("C4 date of the contract", transaction.Elements(Ram + "ApplicableHeaderTradeAgreement")
                .Elements(Ram + "ContractReferencedDocument").Elements(Ram + "FormattedIssueDateTime"));

            XElement[] services = settlement.Elements(Ram + "SpecifiedLogisticsServiceCharge").ToArray();
            XElement[] ourCharges = ourSettlement.Elements(Ram + "SpecifiedTradeAllowanceCharge").ToArray();
            int added = ourCharges.Length - settlement.Elements(Ram + "SpecifiedTradeAllowanceCharge").Count();
            if (added > 0 && (services.Length == 0 || services.Length == added))
            {
                Remove("C5 service charges", services);
                Remove("C5 service charges", ourCharges.Skip(ourCharges.Length - added));
            }
        }
        if (transaction.Element(Ram + "ApplicableHeaderTradeDelivery") == null
            && ourTransaction.Element(Ram + "ApplicableHeaderTradeDelivery") is XElement delivery && !delivery.HasElements && delivery.Value.Length == 0)
        {
            Use("C3 empty delivery");
            settlement.AddBeforeSelf(new XElement(delivery));
        }
        Remove("C6 no rate for category O", old.Descendants().Where(e => (e.Name == Ram + "CategoryTradeTax" || e.Name == Ram + "AppliedTradeTax")
            && (string)e.Element(Ram + "CategoryCode") == "O").Elements(Ram + "RateApplicablePercent"));
        if ((profile == "Basic" || profile == "BasicWL") && ourSettlement.Element(Ram + "TaxCurrencyCode") is XElement currency
            && settlement.Descendants(Ram + "TaxTotalAmount").Any(a => (string)a.Attribute("currencyID") == currency.Value))
        {
            Use("C7 tax currency");
            settlement.Element(Ram + "InvoiceCurrencyCode").AddBeforeSelf(new XElement(currency));
        }
        if (profile == "Basic")
        {
            Remove("C8 percentage of line allowances", old.Descendants(Ram + "SpecifiedLineTradeSettlement")
                .Elements(Ram + "SpecifiedTradeAllowanceCharge").Elements(Ram + "CalculationPercent"));
        }
        if (profile == "Comfort" || profile == "Basic")
        {
            Remove("C9 elements unknown to Comfort", old.Descendants(Ram + "DesignatedProductClassification").Elements(Ram + "ClassName"));
        }
        if (profile == "Comfort")
        {
            Remove("C9 elements unknown to Comfort", old.Descendants(Ram + "DefinedTradeContact")
                .Where(c => c.Parent.Name != Ram + "SellerTradeParty" && c.Parent.Name != Ram + "BuyerTradeParty"));
        }
        if (profile == "Minimum" || profile == "BasicWL" || profile == "Basic")
        {
            Remove("C13 tax number of the seller", ourTransaction.Elements(Ram + "ApplicableHeaderTradeAgreement").Elements(Ram + "SellerTradeParty")
                .Elements(Ram + "SpecifiedTaxRegistration").Where(r => (string)r.Element(Ram + "ID")?.Attribute("schemeID") == "FC"));
            RemoveIfEmpty(ourTransaction.Elements(Ram + "ApplicableHeaderTradeAgreement").Elements(Ram + "SellerTradeParty").FirstOrDefault());
            // written as "Unknown" by the released package (R13)
            Remove(null, transaction.Elements(Ram + "ApplicableHeaderTradeAgreement").Elements(Ram + "SellerTradeParty")
                .Elements(Ram + "SpecifiedTaxRegistration").Where(r => (string)r.Element(Ram + "ID")?.Attribute("schemeID") == "FC"));
        }
        if (profile == "Basic")
        {
            Remove("C14 gross price", ourTransaction.Descendants(Ram + "GrossPriceProductTradePrice"));
        }
        if (!profile.StartsWith("XRechnung", StringComparison.Ordinal))
        {
            Remove("C15 account of the payer", old.Descendants(Ram + "PayerPartyDebtorFinancialAccount").Elements().Where(e => e.Name != Ram + "IBANID"));
        }
        else
        {
            foreach (XElement e in old.Descendants().Where(e => (e.Name == Ram + "IBANID" || (e.Name == Ram + "IssuerAssignedID"
                && e.Parent.Name.LocalName is "ContractReferencedDocument" or "DespatchAdviceReferencedDocument" or "ReceivingAdviceReferencedDocument")) && string.IsNullOrWhiteSpace(e.Value)).ToArray())
            {
                Use("C16 no empty elements");
                XElement parent = e;
                while (parent != null && !parent.Name.LocalName.StartsWith("ApplicableHeader", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(parent.Value))
                {
                    XElement child = parent;
                    parent = parent.Parent;
                    child.Remove();
                }
            }
            // a draft without a seller has neither of them; xml comments keep their parent
            foreach (string name in new[] { "ApplicableHeaderTradeAgreement", "ApplicableHeaderTradeDelivery" })
            {
                XElement group = transaction.Element(Ram + name), ourGroup = ourTransaction.Element(Ram + name);
                if (group == null || ourGroup == null)
                {
                    RemoveIfEmpty(group ?? (name == "ApplicableHeaderTradeAgreement" ? ourGroup : null));
                }
            }
        }
        XElement[] lines = transaction.Elements(Ram + "IncludedSupplyChainTradeLineItem").ToArray();
        XElement[] ourLines = ourTransaction.Elements(Ram + "IncludedSupplyChainTradeLineItem").ToArray();
        for (int i = 0; i < Math.Min(lines.Length, ourLines.Length); i++)
        {
            XElement product = lines[i].Element(Ram + "SpecifiedTradeProduct"), ourProduct = ourLines[i].Element(Ram + "SpecifiedTradeProduct");
            if (ourProduct?.Element(Ram + "Name")?.Value == "TEXT" && product?.Element(Ram + "Name") == null)
            {
                Use("C10 comment lines");
                Remove(null, ourProduct.Elements(Ram + "Name"));
                RemoveIfEmpty(ourProduct);
            }
            XElement tax = lines[i].Element(Ram + "SpecifiedLineTradeSettlement")?.Element(Ram + "ApplicableTradeTax");
            XElement ourTax = ourLines[i].Element(Ram + "SpecifiedLineTradeSettlement")?.Element(Ram + "ApplicableTradeTax");
            if (!extended && (string)tax?.Element(Ram + "CategoryCode") == "O" && (string)ourTax?.Element(Ram + "CategoryCode") != "O"
                && Number(lines[i].Descendants(Ram + "BilledQuantity")) == 0 && Number(lines[i].Descendants(Ram + "LineTotalAmount")) == 0)
            {
                Use("C10 comment lines");
                ourTax.ReplaceWith(new XElement(tax));
            }
        }
        RoundTo(4, "C11 quantities", ours.Descendants().Where(e => e.Name == Ram + "BasisQuantity" || e.Name == Ram + "BilledQuantity"));
        if (profile.StartsWith("XRechnung", StringComparison.Ordinal))
        {
            Remove("C17 due date without a text", settlement.Elements(Ram + "SpecifiedTradePaymentTerms").Elements(Ram + "Description").Where(d => d.Value.Length == 0));
            foreach (XElement terms in settlement.Elements(Ram + "SpecifiedTradePaymentTerms").ToArray())
            {
                RemoveIfEmpty(terms);
            }
            foreach (XElement note in settlement.Elements(Ram + "SpecifiedTradePaymentTerms").Elements(Ram + "Description"))
            {
                string text = Regex.Replace(note.Value,
                    @"#VERZUG#TAGE=(-?\d+)#PROZENT=(-?[0-9.]+)(?:#BASISBETRAG=(-?[0-9.]+))?#",
                    m => "Verzugszinsen nach " + m.Groups[1].Value + " Tagen: " + m.Groups[2].Value + " %" + (m.Groups[3].Success ? " auf " + m.Groups[3].Value : ""));
                if (text != note.Value)
                {
                    Use("C12 late payment terms");
                    note.Value = text;
                }
            }
        }
    }

    private static void Cii20(XElement old, XElement ours, string profile)
    {
        bool extended = profile == "Extended", noLines = profile == "Minimum" || profile == "BasicWL";
        XElement transaction = old.Elements().First(e => e.Name.LocalName == "SupplyChainTradeTransaction");
        XElement ourTransaction = ours.Elements().First(e => e.Name.LocalName == "SupplyChainTradeTransaction");
        XElement agreement = transaction.Element(Ram + "ApplicableHeaderTradeAgreement"), settlement = transaction.Element(Ram + "ApplicableHeaderTradeSettlement");
        XElement ourSettlement = ourTransaction.Element(Ram + "ApplicableHeaderTradeSettlement");

        if (noLines)
        {
            const string rule = "Z1 elements unknown to Minimum and BasicWL";
            Remove(rule, transaction.Elements(Ram + "IncludedSupplyChainTradeLineItem"));
            Remove(rule, old.Descendants(Ram + "DefinedTradeContact"));
            Remove(rule, agreement?.Elements(Ram + "AdditionalReferencedDocument"));
            foreach (XElement means in settlement.Elements(Ram + "SpecifiedTradeSettlementPaymentMeans"))
            {
                Remove(rule, means.Elements(Ram + "Information"));
                Remove(rule, means.Elements(Ram + "PayeePartyCreditorFinancialAccount").Elements(Ram + "AccountName"));
                Remove(rule, means.Elements(Ram + "PayeeSpecifiedCreditorFinancialInstitution"));
            }
        }

        foreach (XElement[] pair in transaction.Elements(Ram + "IncludedSupplyChainTradeLineItem")
                     .Zip(ourTransaction.Elements(Ram + "IncludedSupplyChainTradeLineItem"), (l, r) => new[] { l, r }).ToArray())
        {
            XElement line = pair[0], ourLine = pair[1];
            if (line.Elements().Count() == 1 && line.Element(Ram + "AssociatedDocumentLineDocument") != null)
            {
                Remove("Z2 comment lines", ourLine.Elements().Where(e => e.Name != Ram + "AssociatedDocumentLineDocument"));
                continue;
            }
            if (!extended)
            {
                Remove("Z3 documents of lines", line.Elements(Ram + "SpecifiedLineTradeAgreement").Elements(Ram + "AdditionalReferencedDocument"));
                Remove("Z3 documents of lines", ourLine.Elements(Ram + "SpecifiedLineTradeSettlement").Elements(Ram + "AdditionalReferencedDocument"));
            }
        }
        foreach (string name in new[] { "AdditionalReferencedDocument", "DeliveryNoteReferencedDocument", "SpecifiedLineTradeDelivery" })
        {
            foreach ((XElement a, XElement b) in old.Descendants(Ram + name).Zip(ours.Descendants(Ram + name)).ToArray())
            {
                if (extended && name != "SpecifiedLineTradeDelivery")
                {
                    foreach (XElement date in new[] { a, b }.Elements(Ram + "FormattedIssueDateTime"))
                    {
                        date.Value = date.Value.Replace("-", "").Trim()[..8];
                    }
                }
                string before = string.Join(",", a.Elements().Select(e => e.Name.LocalName));
                foreach (XElement e in new[] { a, b })
                {
                    e.ReplaceNodes(e.Elements().OrderBy(c => c.Name.LocalName, StringComparer.Ordinal).ToArray());
                }
                if (a.ToString() == b.ToString() && before != string.Join(",", a.Elements().Select(e => e.Name.LocalName)))
                {
                    Use("Z4 order of elements");
                }
            }
        }
        if (!extended)
        {
            const string rule = "Z5 elements only known to Extended";
            foreach (string name in new[] { "LineStatusCode", "LineStatusReasonCode", "ContentCode", "IncludedReferencedProduct", "DeliveryNoteReferencedDocument", "InvoicerTradeParty" })
            {
                Remove(rule, old.Descendants(Ram + name));
            }
            Remove(rule, old.Descendants(Ram + "SpecifiedLineTradeDelivery").Elements(Ram + "ActualDeliverySupplyChainEvent"));
            Remove(rule, old.Descendants(Ram + "AppliedTradeAllowanceCharge").Elements().Where(e => e.Name == Ram + "BasisAmount" || e.Name == Ram + "Reason"
                || (e.Name == Ram + "ChargeIndicator" && e.Value == "false")));
            Remove(rule, old.Descendants(Ram + "SpecifiedLineTradeAgreement").Elements(Ram + "BuyerOrderReferencedDocument").Elements()
                .Where(e => e.Name != Ram + "LineID"));
            foreach (XElement order in old.Descendants(Ram + "SpecifiedLineTradeAgreement").Elements(Ram + "BuyerOrderReferencedDocument").ToArray())
            {
                RemoveIfEmpty(order);
            }
            Remove(rule, agreement?.Elements().Where(e => e.Name == Ram + "BuyerOrderReferencedDocument" || e.Name == Ram + "AdditionalReferencedDocument")
                .Elements(Ram + "FormattedIssueDateTime"));

            XElement[] services = settlement.Elements(Ram + "SpecifiedLogisticsServiceCharge").ToArray();
            XElement[] ourCharges = ourSettlement.Elements(Ram + "SpecifiedTradeAllowanceCharge").ToArray();
            if (profile == "Minimum")
            {
                Remove(rule, services);
            }
            int added = ourCharges.Length - settlement.Elements(Ram + "SpecifiedTradeAllowanceCharge").Count();
            if (added > 0 && (services.Length == 0 || services.Length == added))
            {
                Remove("Z6 service charges", services);
                Remove("Z6 service charges", ourCharges.Skip(ourCharges.Length - added));
            }

            XElement terms = settlement.Element(Ram + "SpecifiedTradePaymentTerms"), ourTerms = ourSettlement.Element(Ram + "SpecifiedTradePaymentTerms");
            if (terms?.ToString() != ourTerms?.ToString() && !profile.StartsWith("XRechnung", StringComparison.Ordinal))
            {
                if (ourTerms != null && Source != null && !ourTerms.Elements(Ram + "DueDateDateTime").All(d => WrittenFromSource("Z7", d)))
                {
                    return;
                }
                Use("Z7 payment terms");
                foreach ((string name, string value) in (terms?.Elements() ?? Array.Empty<XElement>()).Where(e => e.Name.LocalName is "DueDateDateTime" or "DirectDebitMandateID").Select(e => (e.Name.LocalName, e.Value)))
                {
                    if ((string)ourTerms?.Element(Ram + name) != value)
                    {
                        return; // the rest of the document stays different and is reported
                    }
                }
                string text = (string)terms?.Element(Ram + "Description"), ourText = (string)ourTerms?.Element(Ram + "Description");
                if (text != null && !noLines && text.Split('\n').Select(l => l.Trim()).Except((ourText ?? "").Split('\n').Select(l => l.Trim())).Any())
                {
                    return;
                }
                Remove(null, new[] { terms, ourTerms }.Where(t => t != null));
            }
            if (!settlement.Ancestors().Elements().Elements(Ram + "ApplicableHeaderTradeDelivery").Elements(Ram + "ShipToTradeParty").Any())
            {
                Remove("Z8 delivery address", ourTransaction.Elements(Ram + "ApplicableHeaderTradeDelivery").Elements(Ram + "ShipToTradeParty"));
            }
        }
        if (noLines || profile == "Basic")
        {
            string currency = (string)settlement.Element(Ram + "InvoiceCurrencyCode");
            Remove("Z9 second tax total", settlement.Elements(Ram + "TaxCurrencyCode"));
            Remove("Z9 second tax total", settlement.Elements(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation").Elements(Ram + "TaxTotalAmount")
                .Where(t => (string)t.Attribute("currencyID") != currency));
        }
        Remove("Z10 no rate for category O", old.Descendants().Where(e => e.Name.LocalName is "CategoryTradeTax" or "AppliedTradeTax" or "ApplicableTradeTax"
            && e.Parent != settlement && (string)e.Element(Ram + "CategoryCode") == "O").Elements(Ram + "RateApplicablePercent"));
        Remove("Z11 accounts", old.Descendants(Ram + "GermanBankleitzahlID"));
        Remove("Z11 accounts", old.Descendants(Ram + "PayerPartyDebtorFinancialAccount").Elements(Ram + "ProprietaryID"));
        if (transaction.Element(Ram + "ApplicableHeaderTradeDelivery") == null)
        {
            Remove("Z12 empty delivery", ourTransaction.Elements(Ram + "ApplicableHeaderTradeDelivery").Where(e => !e.HasElements));
        }
        if (ourTransaction.Element(Ram + "ApplicableHeaderTradeDelivery") == null)
        {
            RemoveIfEmpty(transaction.Element(Ram + "ApplicableHeaderTradeDelivery"));
        }
        // xml comments keep their parent, also if nothing else is left in it
        RemoveIfEmpty(ourTransaction.Element(Ram + "ApplicableHeaderTradeAgreement"));
        RemoveIfEmpty(agreement);
    }

    private static void Minimum(XElement transaction)
    {
        const string rule = "C2 elements unknown to Minimum";
        XElement agreement = transaction.Element(Ram + "ApplicableHeaderTradeAgreement");
        XElement settlement = transaction.Element(Ram + "ApplicableHeaderTradeSettlement");
        if (agreement != null)
        {
            XElement seller = agreement.Element(Ram + "SellerTradeParty"), buyer = agreement.Element(Ram + "BuyerTradeParty");
            XElement address = seller?.Element(Ram + "PostalTradeAddress");
            Remove(rule, address?.Elements().Where(e => e.Name != Ram + "CountryID"));
            RemoveIfEmpty(address);
            foreach (string name in new[] { "ID", "GlobalID", "URIUniversalCommunication" })
            {
                Remove(rule, seller?.Elements(Ram + name));
                Remove(rule, buyer?.Elements(Ram + name));
            }
            Remove(rule, buyer?.Elements(Ram + "PostalTradeAddress"));
            Remove(rule, buyer?.Elements(Ram + "SpecifiedTaxRegistration"));
            RemoveIfEmpty(seller);
            RemoveIfEmpty(buyer);
            Remove(rule, agreement.Elements(Ram + "SellerTaxRepresentativeTradeParty"));
            Remove(rule, agreement.Elements(Ram + "ContractReferencedDocument"));
            RemoveIfEmpty(agreement);
        }
        Remove(rule, transaction.Elements(Ram + "ApplicableHeaderTradeDelivery").Elements(Ram + "ActualDeliverySupplyChainEvent"));
        RemoveIfEmpty(transaction.Element(Ram + "ApplicableHeaderTradeDelivery"));
        Remove(rule, settlement.Elements(Ram + "ApplicableTradeTax"));
        Remove(rule, settlement.Elements(Ram + "SpecifiedLogisticsServiceCharge"));
        XElement totals = settlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation");
        Remove(rule, totals?.Elements(Ram + "TotalPrepaidAmount"));
        Remove(rule, totals?.Elements(Ram + "TaxTotalAmount").Where(a => (string)a.Attribute("currencyID") != (string)settlement.Element(Ram + "InvoiceCurrencyCode")));
        RemoveIfEmpty(totals);
    }

    private static void Cii1(XElement old)
    {
        XElement settlement = old.Descendants(Ram1 + "ApplicableSupplyChainTradeSettlement").FirstOrDefault();
        Move("V1 payment reference", settlement?.Element(Ram1 + "PaymentReference"), settlement?.Element(Ram1 + "InvoiceCurrencyCode"));
        foreach (XElement document in old.Descendants(Ram1 + "AdditionalReferencedDocument").Where(d => d.Parent.Name == Ram1 + "ApplicableSupplyChainTradeAgreement"))
        {
            Move("V2 order in document references", document.Element(Ram1 + "ID"), document.Element(Ram1 + "ReferenceTypeCode"));
        }
        Remove("V3 currency of a percentage", old.Descendants(Ram1 + "AppliedTradeAllowanceCharge").Elements(Ram1 + "CalculationPercent").Attributes("currencyID"));
        foreach (XElement delivery in old.Descendants(Ram1 + "SpecifiedSupplyChainTradeDelivery"))
        {
            Move("V4 delivery date of lines", delivery.Element(Ram1 + "ActualDeliverySupplyChainEvent"), delivery.Element(Ram1 + "DeliveryNoteReferencedDocument"));
        }
        foreach (XElement description in old.Descendants(Ram1 + "PostalTradeAddress").Select(a => a.Parent.Element(Ram1 + "Description")).Where(d => d != null).ToArray())
        {
            Remove("V5 elements unknown to ZUGFeRD 1.0", new[] { description });
        }
        foreach (XElement party in old.Descendants(Ram1 + "Description").Select(d => d.Parent).Where(p => p.Name.LocalName.EndsWith("TradeParty", StringComparison.Ordinal)).ToArray())
        {
            Remove("V5 elements unknown to ZUGFeRD 1.0", party.Elements(Ram1 + "Description"));
            RemoveWithEmptyParents(party);
        }
        foreach (XElement mandate in old.Descendants(Ram1 + "DirectDebitMandateID").ToArray())
        {
            XElement terms = mandate.Parent;
            Remove("V5 elements unknown to ZUGFeRD 1.0", new[] { mandate });
            RemoveIfEmpty(terms);
        }
    }

    private static void Ubl(XElement old, XElement ours)
    {
        XElement id = old.Element(Cbc + "CustomizationID"), ourId = ours.Element(Cbc + "CustomizationID");
        if (ourId != null && id != null && ourId.Value == id.Value + "#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0"
            && ours.Descendants().Any(e => e.Name.LocalName is "SubInvoiceLine" or "SubCreditNoteLine" or "PrepaidPayment"))
        {
            Use("U29 identifier of the XRechnung extension");
            ourId.Value = id.Value;
        }
        Remove("U33 payments to third parties", ours.Elements(Cac + "PrepaidPayment"));
        if (Lines(ours).Count() > Lines(old).Count())
        {
            string[] known = Lines(old).Select(l => (string)l.Element(Cbc + "ID")).ToArray();
            Remove("U31 lines whose parent is missing", Lines(ours).Where(l => !known.Contains((string)l.Element(Cbc + "ID"))));
        }
        if (old.Name.LocalName == "Invoice" && ours.Name.LocalName == "CreditNote")
        {
            Use("U30 credit notes stay credit notes, all types can be saved");
            old.ReplaceAttributes(ours.Attributes());
            foreach (XElement e in old.DescendantsAndSelf().Where(e => e.Name.LocalName is "Invoice" or "InvoiceLine" or "InvoicedQuantity" or "InvoiceTypeCode"))
            {
                e.Name = (e == old ? ours.Name.Namespace : e.Name.Namespace) + e.Name.LocalName.Replace("Invoiced", "Credited").Replace("Invoice", "CreditNote");
            }
        }
        XElement empty = ours.Descendants().FirstOrDefault(e => !e.HasElements && !e.HasAttributes && e.Value.Length == 0);
        // payment means stay for now, because they are compared by position
        RemoveEmpty("U14 no empty elements", old, e => !e.AncestorsAndSelf(Cac + "PaymentMeans").Any());
        foreach (XElement address in old.Descendants().Where(e => e.Name == Cac + "PostalAddress").ToArray())
        {
            XElement line = address.Element(Cac + "AddressLine");
            Move("U1 order in addresses", line, address.Element(Cac + "Country"), address);
        }
        foreach (XElement address in old.Elements(Cac + "Delivery").Elements(Cac + "DeliveryLocation").Elements(Cac + "Address")
                     .Concat(ours.Elements(Cac + "Delivery").Elements(Cac + "DeliveryLocation").Elements(Cac + "Address")).ToArray())
        {
            Remove("U2 delivery address lines", address.Elements().Where(e => e.Name == Cbc + "AdditionalStreetName" || e.Name == Cac + "AddressLine"));
            RemoveWithEmptyParents(address);
        }
        UblAdditions(old, ours);
        XElement[] documents = old.Elements(Cac + "AdditionalDocumentReference").Where(d => (string)d.Element(Cbc + "DocumentTypeCode") != "130").ToArray();
        Remove("U3 type of supporting documents", documents.Elements(Cbc + "DocumentTypeCode"));
        Remove("U3 type of supporting documents", documents.Elements(Cbc + "ID").Attributes("schemeID"));
        Remove("U14 no empty elements", old.Elements(Cac + "AdditionalDocumentReference").Elements(Cbc + "ID").Where(i => string.IsNullOrWhiteSpace(i.Value)));
        Remove("U4 network of a card", ours.Descendants(Cac + "CardAccount").Elements(Cbc + "NetworkID"));
        if (old.Name.LocalName == "CreditNote")
        {
            foreach (XElement project in old.Elements(Cac + "ProjectReference").ToArray())
            {
                Use("U5 project and due date of credit notes");
                project.Name = Cac + "AdditionalDocumentReference";
                project.Add(new XElement(Cbc + "DocumentTypeCode", "50"));
            }
            Remove("U5 project and due date of credit notes", ours.Elements(Cac + "PaymentMeans").Elements(Cbc + "PaymentDueDate"));
        }
        XElement[] services = ours.Elements(Cac + "AllowanceCharge").ToArray();
        Remove("U6 service charges", services.Skip(old.Elements(Cac + "AllowanceCharge").Count()));
        foreach (XElement group in old.Descendants(Cac + "CommodityClassification").ToArray())
        {
            XElement[] codes = group.Elements().ToArray();
            if (codes.Length > 1)
            {
                Use("U7 classification codes");
                group.ReplaceWith(codes.Select(c => new XElement(Cac + "CommodityClassification", c)));
            }
        }
        Remove("U8 rates of category O", old.Descendants().Where(e => (e.Name == Cac + "ClassifiedTaxCategory"
            || (e.Name == Cac + "TaxCategory" && e.Parent.Name == Cac + "AllowanceCharge")) && (string)e.Element(Cbc + "ID") == "O").Elements(Cbc + "Percent"));
        Remove("U8 rates of category O", ours.Descendants(Cac + "TaxSubtotal").Elements(Cac + "TaxCategory")
            .Where(e => (string)e.Element(Cbc + "ID") == "O").Elements(Cbc + "Percent"));
        foreach (string side in new[] { "seller tax representative" })
        {
            XElement party = ours.Element(Cac + "TaxRepresentativeParty"), oldParty = old.Element(Cac + "TaxRepresentativeParty");
            XElement legal = oldParty?.Element(Cac + "PartyLegalEntity");
            if (legal != null && legal.Value.Length > 0 && legal.ToString() != party?.Element(Cac + "PartyLegalEntity")?.ToString())
            {
                continue; // this part was written before
            }
            foreach (XElement p in new[] { party, oldParty }.Where(p => p != null))
            {
                Remove("U9 " + side, p.Elements(Cac + "PartyName"));
                Remove("U9 " + side, p.Elements(Cac + "PartyTaxScheme"));
                Remove("U9 " + side, p.Elements(Cac + "PartyLegalEntity"));
                RemoveIfEmpty(p);
            }
        }
        foreach (XElement[] pair in Lines(old).Zip(Lines(ours), (l, r) => new[] { l, r }).ToArray())
        {
            XElement line = pair[0], ourLine = pair[1], item = line.Element(Cac + "Item"), ourItem = ourLine.Element(Cac + "Item");
            Remove("U10 documents of lines", line.Elements(Cac + "DocumentReference").Where(d => (string)d.Element(Cbc + "DocumentTypeCode") != "130" || string.IsNullOrWhiteSpace((string)d.Element(Cbc + "ID"))));
            Remove("U11 percentage without base amount", line.Elements(Cac + "AllowanceCharge").Where(a => a.Element(Cbc + "BaseAmount") == null).Elements(Cbc + "MultiplierFactorNumeric"));
            if ((string)ourItem?.Element(Cbc + "Name") == "TEXT" && string.IsNullOrWhiteSpace((string)item?.Element(Cbc + "Name")))
            {
                Remove("U12 comment lines", ourItem.Elements(Cbc + "Name"));
            }
            XElement tax = item?.Element(Cac + "ClassifiedTaxCategory"), ourTax = ourItem?.Element(Cac + "ClassifiedTaxCategory");
            if ((string)tax?.Element(Cbc + "ID") == "O" && (string)ourTax?.Element(Cbc + "ID") != "O"
                && Number(line.Elements().Where(e => e.Name.LocalName.EndsWith("edQuantity", StringComparison.Ordinal))) == 0 && Number(line.Elements(Cbc + "LineExtensionAmount")) == 0)
            {
                Use("U12 comment lines");
                ourTax.ReplaceWith(new XElement(tax));
            }
            if (ourLine.Name.LocalName.StartsWith("Sub", StringComparison.Ordinal) && ourLine.Element(Cac + "Price") == null)
            {
                Remove("U32 lines that are a sum", line.Elements().Where(e => (e.Name.LocalName.EndsWith("edQuantity", StringComparison.Ordinal) || e.Name == Cac + "Price")));
            }
            RoundTo(4, "U13 quantities and price parts", ourLine.Elements().Where(e => e.Name.LocalName.EndsWith("edQuantity", StringComparison.Ordinal)));
            RoundTo(2, "U13 quantities and price parts", ourLine.Elements(Cac + "Price").Elements(Cbc + "BaseQuantity"));
            RoundTo(2, "U13 quantities and price parts", ourLine.Elements(Cac + "Price").Elements(Cac + "AllowanceCharge").Elements());
        }
        Remove("U14 no empty elements", old.Descendants(Cac + "PartyTaxScheme").Where(s => s.Element(Cbc + "CompanyID") == null));
        RemoveEmpty("U14 no empty elements", old, e => e.AncestorsAndSelf(Cac + "PaymentMeans").Any());
        // what the rules above have emptied
        RemoveEmpty(null, old);
        if (empty == null)
        {
            RemoveEmpty(null, ours);
        }
    }

    /// <summary>Values that the released package did not write.</summary>
    private static void UblAdditions(XElement old, XElement ours)
    {
        XElement process = old.Element(Cbc + "ProfileID"), ourProcess = ours.Element(Cbc + "ProfileID");
        if (process != null && ourProcess != null && process.Value != ourProcess.Value && process.Value == "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0" && InSource(ourProcess.Value))
        {
            Use("U16 business process");
            ourProcess.Value = process.Value;
        }
        if (old.Element(Cac + "OrderReference") == null)
        {
            Remove("U17 order number of the seller", ours.Elements(Cac + "OrderReference")
                .Where(o => (string)o.Element(Cbc + "ID") == "NA" && o.Element(Cbc + "SalesOrderID") != null));
        }
        Remove("U18 more than one preceding invoice", ours.Elements(Cac + "BillingReference").Skip(old.Elements(Cac + "BillingReference").Count()));
        Remove("U19 tax point", ours.Elements(Cbc + "TaxPointDate"));
        XElement period = ours.Element(Cac + "InvoicePeriod");
        Remove("U19 tax point", period?.Elements(Cbc + "DescriptionCode"));
        RemoveIfEmpty(period);
        foreach (XElement tender in ours.Elements(Cac + "OriginatorDocumentReference").ToArray())
        {
            XElement document = old.Elements(Cac + "AdditionalDocumentReference")
                .FirstOrDefault(d => (string)d.Element(Cbc + "DocumentTypeCode") == "50" && (string)d.Element(Cbc + "ID") == (string)tender.Element(Cbc + "ID"));
            if (document != null)
            {
                Remove("U20 tender", new[] { tender, document });
            }
        }
        foreach (XElement attachment in ours.Elements(Cac + "AdditionalDocumentReference").Elements(Cac + "Attachment").ToArray())
        {
            Remove("U21 link of a document", attachment.Elements(Cac + "ExternalReference"));
            RemoveIfEmpty(attachment);
        }
        Remove("U22 payee", ours.Elements(Cac + "PayeeParty"));

        XElement[] Ids(XElement root) => root.Elements(Cac + "AccountingSupplierParty").Elements(Cac + "Party").Elements(Cac + "PartyIdentification").ToArray();
        Remove("U23 identifiers", Ids(ours).Skip(Ids(old).Length));
        XElement Location(XElement root) => root.Elements(Cac + "Delivery").Elements(Cac + "DeliveryLocation").FirstOrDefault();
        XElement place = Location(old), ourPlace = Location(ours);
        if (string.IsNullOrWhiteSpace((string)place?.Element(Cbc + "ID")))
        {
            Remove("U23 identifiers", ourPlace?.Elements(Cbc + "ID"));
            RemoveWithEmptyParents(ourPlace);
        }
        else if (place.Element(Cbc + "ID").Attribute("schemeID") == null)
        {
            Remove("U23 identifiers", ourPlace.Elements(Cbc + "ID").Attributes("schemeID"));
        }

        int fewer = old.Elements(Cac + "PaymentMeans").Count() - ours.Elements(Cac + "PaymentMeans").Count();
        if (fewer > 0)
        {
            Remove("U14 no empty elements", old.Elements(Cac + "PaymentMeans").Where(m => m.Value.Length == 0).Take(fewer));
        }
        foreach ((XElement means, XElement ourMeans) in old.Elements(Cac + "PaymentMeans").Zip(ours.Elements(Cac + "PaymentMeans")).ToArray())
        {
            Remove("U24 payment means", ourMeans.Elements(Cbc + "PaymentMeansCode").Attributes("name"));
            if (means.Element(Cac + "PaymentMandate") == null)
            {
                Remove("U24 payment means", ourMeans.Elements(Cac + "PaymentMandate"));
            }
            foreach (string account in new[] { "PayeeFinancialAccount", "PayerFinancialAccount" })
            {
                XElement a = means.Descendants(Cac + account).FirstOrDefault(), ourA = ourMeans.Descendants(Cac + account).FirstOrDefault();
                if (string.IsNullOrWhiteSpace((string)a?.Element(Cbc + "ID")))
                {
                    Remove("U24 payment means", ourA?.Elements(Cbc + "ID"));
                    RemoveIfEmpty(ourA);
                }
            }
        }

        XElement terms = ours.Element(Cac + "PaymentTerms"), text = terms?.Element(Cbc + "Note"), oldText = old.Elements(Cac + "PaymentTerms").Elements(Cbc + "Note").FirstOrDefault();
        if (text != null && text.Value != oldText?.Value)
        {
            string[] rest = text.Value.Split('\n').Where(l => !Regex.IsMatch(l, @"^\s*(#SKONTO#TAGE=|Verzugszinsen nach -?\d+ Tagen: )")).ToArray();
            Use("U25 cash discount and late payment");
            text.Value = string.Join("\n", rest);
            if (oldText == null && rest.All(string.IsNullOrWhiteSpace))
            {
                terms.Remove();
            }
        }

        foreach ((XElement note, XElement ourNote) in old.Elements(Cbc + "Note").Zip(ours.Elements(Cbc + "Note")))
        {
            if (ourNote.Value != note.Value && Regex.IsMatch(ourNote.Value, "^#[A-Z]{3}#") && ourNote.Value[5..] == note.Value)
            {
                Use("U26 subject of a note");
                ourNote.Value = note.Value;
            }
        }

        foreach (string side in new[] { "AccountingSupplierParty", "AccountingCustomerParty" })
        {
            XElement contact = old.Elements(Cac + side).Descendants(Cac + "Contact").FirstOrDefault(), ourContact = ours.Elements(Cac + side).Descendants(Cac + "Contact").FirstOrDefault();
            if (string.IsNullOrWhiteSpace((string)contact?.Element(Cbc + "Name")))
            {
                Remove("U27 department", ourContact?.Elements(Cbc + "Name"));
            }
        }

        foreach ((XElement line, XElement ourLine) in Lines(old).Zip(Lines(ours)).ToArray())
        {
            Remove("U28 order line, item number, origin", ourLine.Elements(Cac + "OrderLineReference"));
            Remove("U28 order line, item number, origin", ourLine.Elements(Cac + "Item").Elements()
                .Where(e => e.Name == Cac + "StandardItemIdentification" || e.Name == Cac + "OriginCountry"));
        }
    }

    private static IEnumerable<XElement> Lines(XElement root)
    {
        return root.Descendants().Where(e => e.Name.Namespace == Cac && e.Name.LocalName.EndsWith("Line", StringComparison.Ordinal) && e.Element(Cac + "Item") != null);
    }

    private static decimal? Number(IEnumerable<XElement> elements)
    {
        XElement element = elements.FirstOrDefault();
        return element == null ? 0m : decimal.Parse(element.Value, CultureInfo.InvariantCulture);
    }

    /// <summary>Rounds our values like the released package did.</summary>
    private static void RoundTo(int decimals, string rule, IEnumerable<XElement> elements)
    {
        foreach (XElement element in elements.ToArray())
        {
            int point = element.Value.IndexOf('.');
            if (point >= 0 && element.Value.Length - point - 1 > decimals
                && decimal.TryParse(element.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
            {
                Use(rule);
                element.Value = Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("F" + decimals, CultureInfo.InvariantCulture);
            }
        }
    }

    private static void Move(string rule, XElement element, XElement before, XElement parent = null)
    {
        if (element == null || (before == null && parent == null) || element.NextNode == before)
        {
            return;
        }
        Use(rule);
        element.Remove();
        if (before != null)
        {
            before.AddBeforeSelf(element);
        }
        else
        {
            parent.Add(element);
        }
    }

    private static void Remove(string rule, IEnumerable<XElement> elements)
    {
        foreach (XElement element in elements?.ToArray() ?? Array.Empty<XElement>())
        {
            if (rule != null && Source != null && element.AncestorsAndSelf().Last() == OurRoot && !WrittenFromSource(rule, element))
            {
                continue; // the rule fits, but the values are not from the file
            }
            if (rule != null && rule.StartsWith("R12", StringComparison.Ordinal) && Source != null && element.AncestorsAndSelf().Last() != OurRoot
                && !element.HasElements && element.Value != "0" && HasCode(element))
            {
                continue; // the file has this code
            }
            Use(rule);
            element.Remove();
        }
    }

    private static void Remove(string rule, IEnumerable<XAttribute> attributes)
    {
        foreach (XAttribute attribute in attributes.ToArray())
        {
            Use(rule);
            attribute.Remove();
        }
    }

    private static void RemoveIfEmpty(XElement element)
    {
        if (element != null && element.Parent != null && !element.HasElements && element.Value.Length == 0)
        {
            element.Remove();
        }
    }

    private static void RemoveWithEmptyParents(XElement element)
    {
        while (element != null && element.Parent != null && !element.HasElements && element.Value.Length == 0)
        {
            XElement parent = element.Parent;
            element.Remove();
            element = parent;
        }
    }

    private static void RemoveEmpty(string rule, XElement root, Func<XElement, bool> where = null)
    {
        foreach (XElement element in root.Descendants().Reverse().ToArray())
        {
            if (!element.HasElements && element.Value.Length == 0 && !element.HasAttributes && (where == null || where(element)))
            {
                Use(rule);
                element.Remove();
            }
        }
    }

    private static void Use(string rule)
    {
        if (rule != null)
        {
            LastRules?.Add(rule.Split(' ')[0]);
            lock (Used)
            {
                Used[rule] = Used.TryGetValue(rule, out int count) ? count + 1 : 1;
            }
        }
    }
}
