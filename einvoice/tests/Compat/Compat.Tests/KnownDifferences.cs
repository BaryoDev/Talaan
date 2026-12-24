using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Compat.Tests;

/// <summary>
/// The intended differences to the released package, as rules that turn a released document into ours.
/// The numbers are those of docs/differences-from-zugferd-csharp.md. Whatever is left after the rules is a mistake.
/// </summary>
internal static class KnownDifferences
{
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Ram1 = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:12";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

    /// <summary>Rules that changed something, to notice entries that no longer apply.</summary>
    public static readonly SortedDictionary<string, int> Used = new SortedDictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Applies all rules to both documents.</summary>
    public static (string Before, string After) Apply(string key, string before, string after)
    {
        string[] parts = key.Split('|');
        int start = Array.FindIndex(parts, p => p.StartsWith("Version", StringComparison.Ordinal));
        string version = parts[start], profile = parts[start + 1], format = parts[start + 2];

        XDocument left = Parse(before), right = Parse(after);
        if (format == "UBL")
        {
            Ubl(left.Root, right.Root);
        }
        else if (version == "Version1")
        {
            Cii1(left.Root);
        }
        else if (version == "Version23")
        {
            Cii23(left.Root, right.Root, profile);
        }
        return (left.ToString(), right.ToString());
    }

    /// <summary>Differences that are not between two documents: exceptions and what the readers return.</summary>
    public static bool IsKnown(string key, string before, string after)
    {
        return false;
    }

    private static XDocument Parse(string text)
    {
        XDocument document = XDocument.Parse(text.TrimStart('\uFEFF'));
        // Xml comments follow the elements they describe.
        document.DescendantNodes().OfType<XComment>().Remove();
        return document;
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
            && ourTransaction.Element(Ram + "ApplicableHeaderTradeDelivery") is XElement delivery && !delivery.HasElements)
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
            foreach (XElement note in settlement.Elements(Ram + "SpecifiedTradePaymentTerms").Elements(Ram + "Description"))
            {
                string text = System.Text.RegularExpressions.Regex.Replace(note.Value,
                    @"#VERZUG#TAGE=(\d+)#PROZENT=(-?[0-9.]+)(?:#BASISBETRAG=(-?[0-9.]+))?#",
                    m => "Verzugszinsen nach " + m.Groups[1].Value + " Tagen: " + m.Groups[2].Value + " %" + (m.Groups[3].Success ? " auf " + m.Groups[3].Value : ""));
                if (text != note.Value)
                {
                    Use("C12 late payment terms");
                    note.Value = text;
                }
            }
        }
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
        XElement totals = settlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation");
        Remove(rule, totals?.Elements(Ram + "TotalPrepaidAmount"));
        Remove(rule, totals?.Elements(Ram + "TaxTotalAmount").Skip(1));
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
            RemoveIfEmpty(party);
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
        XElement[] documents = old.Elements(Cac + "AdditionalDocumentReference").Where(d => (string)d.Element(Cbc + "DocumentTypeCode") != "130").ToArray();
        Remove("U3 type of supporting documents", documents.Elements(Cbc + "DocumentTypeCode"));
        Remove("U3 type of supporting documents", documents.Elements(Cbc + "ID").Attributes("schemeID"));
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
            foreach (XElement p in new[] { party, oldParty }.Where(p => p != null))
            {
                Remove("U9 " + side, p.Elements(Cac + "PartyName"));
                Remove("U9 " + side, p.Elements(Cac + "PartyTaxScheme"));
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
            RoundTo(4, "U13 quantities and price parts", ourLine.Elements().Where(e => e.Name.LocalName.EndsWith("edQuantity", StringComparison.Ordinal)));
            RoundTo(2, "U13 quantities and price parts", ourLine.Elements(Cac + "Price").Elements(Cbc + "BaseQuantity"));
            RoundTo(2, "U13 quantities and price parts", ourLine.Elements(Cac + "Price").Elements(Cac + "AllowanceCharge").Elements());
        }
        RemoveEmpty("U14 no empty elements", old);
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

    private static void RemoveEmpty(string rule, XElement root)
    {
        foreach (XElement element in root.Descendants().Reverse().ToArray())
        {
            if (!element.HasElements && element.Value.Length == 0 && !element.HasAttributes)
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
            lock (Used)
            {
                Used[rule] = Used.TryGetValue(rule, out int count) ? count + 1 : 1;
            }
        }
    }
}
