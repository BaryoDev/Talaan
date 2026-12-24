using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Compat.Tests;

/// <summary>
/// Differences of invoices that were loaded from a file. What we read must be in that file, at the same place.
/// </summary>
internal static partial class KnownDifferences
{
    /// <summary>The file of the current output. Null if the invoice was built by code.</summary>
    [ThreadStatic]
    private static XElement Source;

    [ThreadStatic]
    private static HashSet<string> SourceValues;

    public static void SetSource(string file)
    {
        Source = file == null || !file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? null : XDocument.Load(file).Root;
        SourceValues = null;
    }

    /// <summary>A line of the source file and the two lines that were written for it.</summary>
    private sealed record Line(XElement Source, XElement Old, XElement Ours);

    private static bool IsUbl(XElement root) => root?.Element(Cbc + "CustomizationID") != null || root?.Element(Cbc + "ID") != null;

    private static XElement[] AllLines(XElement root)
    {
        return IsUbl(root) ? Lines(root).ToArray() : Named(root, "IncludedSupplyChainTradeLineItem");
    }

    private static string LineId(XElement line)
    {
        return (string)(line.Element(Cbc + "ID") ?? line.Elements().FirstOrDefault(e => e.Name.LocalName == "AssociatedDocumentLineDocument")?.Elements().FirstOrDefault(e => e.Name.LocalName == "LineID"));
    }

    private static string LineName(XElement line)
    {
        return (string)(line.Element(Cac + "Item") ?? line.Elements().FirstOrDefault(e => e.Name.LocalName == "SpecifiedTradeProduct"))?.Elements().FirstOrDefault(e => e.Name.LocalName == "Name");
    }

    private static XElement Child(XElement element, params string[] path)
    {
        foreach (string name in path)
        {
            element = element?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
        }
        return element;
    }

    private static bool SameNumber(string a, string b)
    {
        return decimal.TryParse(a, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal x)
            && decimal.TryParse(b, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal y)
            && Math.Round(x, 2, MidpointRounding.AwayFromZero) == Math.Round(y, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Corrects the released document where it differs from the UBL file that both have read.</summary>
    private static void UblSource(XElement old, XElement ours)
    {
        if (!IsUbl(Source))
        {
            return;
        }

        // Header
        XElement[] ownReferences = Source.Elements(Cac + "BillingReference").Elements(Cac + "InvoiceDocumentReference").Elements(Cbc + "ID").ToArray();
        string[] lineReferences = Source.Descendants(Cac + "BillingReference").Where(r => r.Parent != Source).Elements(Cac + "InvoiceDocumentReference").Elements(Cbc + "ID").Select(i => i.Value).ToArray();
        foreach (XElement reference in Named(old, "InvoiceReferencedDocument").Concat(old.Elements(Cac + "BillingReference")).ToArray())
        {
            string id = reference.Descendants().FirstOrDefault(e => e.Name.LocalName is "IssuerAssignedID" or "ID")?.Value;
            if (lineReferences.Contains(id) && !ownReferences.Any(r => r.Value == id))
            {
                Remove("R7 header values only from the header", new[] { reference });
            }
        }
        string[] sellerIds = Source.Elements(Cac + "AccountingSupplierParty").Elements(Cac + "Party").Elements(Cac + "PartyIdentification").Skip(1)
            .Elements(Cbc + "ID").Where(i => (string)i.Attribute("schemeID") != "SEPA").Select(i => i.Value.Trim()).ToArray();
        XElement sellerId = Child(Named(ours, "SellerTradeParty").FirstOrDefault(), "ID");
        if (sellerId != null && sellerIds.Contains(sellerId.Value) && Child(Named(old, "SellerTradeParty").FirstOrDefault(), "ID") == null)
        {
            Remove("R18 all identifiers of the seller", new[] { sellerId });
        }
        string sepa = Source.Elements(Cac + "PayeeParty").Elements(Cac + "PartyIdentification").Elements(Cbc + "ID").FirstOrDefault(i => (string)i.Attribute("schemeID") == "SEPA")?.Value;
        foreach (XElement id in Named(old, "PayeeTradeParty").Elements().Where(e => e.Name.LocalName == "ID" && e.Value == sepa).ToArray())
        {
            XElement payee = id.Parent;
            Remove("R3 creditor identifier is no seller id", new[] { id });
            RemoveIfEmpty(payee);
        }
        string due = Source.Name.LocalName != "CreditNote" ? null : Source.Elements(Cac + "PaymentMeans").Elements(Cbc + "PaymentDueDate").FirstOrDefault()?.Value.Trim().Replace("-", "");
        if (due != null && !Named(old, "DueDateDateTime").Any())
        {
            foreach (XElement date in Named(ours, "DueDateDateTime").Where(d => d.Value.Trim() == due).ToArray())
            {
                XElement terms = date.Parent;
                Remove("U5 project and due date of credit notes", new[] { date });
                RemoveIfEmpty(terms);
            }
        }
        ProjectOfCreditNote(old, ours);

        // Lines
        XElement[] source = AllLines(Source), left = AllLines(old), right = AllLines(ours);
        if (right.Length == source.Length && left.Length == source.Length - 1)
        {
            // The one that was dropped has the ID of another one.
            foreach (IGrouping<string, XElement> same in right.GroupBy(LineId).Where(g => g.Count() > 1 && left.Count(l => LineId(l) == g.Key) == g.Count() - 1).ToArray())
            {
                XElement lost = same.FirstOrDefault(l => !left.Any(o => LineId(o) == same.Key && LineName(o) == LineName(l)));
                if (lost != null)
                {
                    int index = Array.IndexOf(right, lost);
                    Remove("R22 sub-lines with the same ID", new[] { lost });
                    source = source.Where((_, i) => i != index).ToArray();
                    right = right.Where((_, i) => i != index).ToArray();
                }
            }
        }
        if (left.Length != source.Length || right.Length != source.Length || !source.Select(LineId).SequenceEqual(right.Select(LineId)))
        {
            return;
        }
        foreach (Line line in source.Select((s, i) => new Line(s, left[i], right[i])))
        {
            QuantityOfLine(line);
            PriceOfLine(line);
            DocumentsOfLine(line, source);
            string reason = (string)Child(line.Source, "Item", "ClassifiedTaxCategory", "TaxExemptionReason");
            XElement ourReason = Child(line.Ours, "SpecifiedLineTradeSettlement", "ApplicableTradeTax", "ExemptionReason");
            if (reason != null && ourReason?.Value == reason.Trim())
            {
                XElement oldReason = Child(line.Old, "SpecifiedLineTradeSettlement", "ApplicableTradeTax", "ExemptionReason");
                if (oldReason?.Value != ourReason.Value)
                {
                    Remove("R21 exemption reason of a line", new[] { oldReason, ourReason }.Where(e => e != null));
                }
            }
        }
    }

    private static XElement Quantity(XElement line)
    {
        return line.Elements().FirstOrDefault(e => e.Name.LocalName is "InvoicedQuantity" or "CreditedQuantity")
            ?? line.Elements().Elements().FirstOrDefault(e => e.Name.LocalName == "BilledQuantity");
    }

    /// <summary>A quantity or unit that the file has not, taken from a sub-line or from the first line.</summary>
    private static void QuantityOfLine(Line line)
    {
        const string rule = "R8 a line does not repeat what its sub-lines contain";
        XElement own = Quantity(line.Source), old = Quantity(line.Old), ours = Quantity(line.Ours);
        if (old == null)
        {
            return;
        }
        if (own == null)
        {
            XElement below = line.Source.Descendants().FirstOrDefault(e => e.Name.LocalName is "InvoicedQuantity" or "CreditedQuantity");
            if (below != null && SameNumber(below.Value, old.Value) && (ours == null || (Number(new[] { ours }) == 0 && (string)ours.Attribute("unitCode") == "")))
            {
                Use(rule);
                old.Value = ours?.Value ?? "0.0000";
                old.SetAttributeValue("unitCode", "");
            }
        }
        else if ((string)old.Attribute("unitCode") == "" && own.Attribute("unitCode") != null && (string)own.Attribute("unitCode") == (string)ours?.Attribute("unitCode"))
        {
            Use("R13 more codes are known");
            old.SetAttributeValue("unitCode", (string)own.Attribute("unitCode"));
        }
        else if (own.Attribute("unitCode") == null && (string)ours?.Attribute("unitCode") == "" && SameNumber(own.Value, old.Value))
        {
            if ((string)old.Attribute("unitCode") == (string)Source.Descendants(own.Name).FirstOrDefault(e => e.Attribute("unitCode") != null)?.Attribute("unitCode"))
            {
                Use(rule);
                old.SetAttributeValue("unitCode", "");
            }
        }
    }

    private static void PriceOfLine(Line line)
    {
        const string rule = "R8 a line does not repeat what its sub-lines contain";
        XElement NetPrice(XElement l) => l.Element(Cac + "Price") ?? l.Elements().Elements().FirstOrDefault(e => e.Name.LocalName == "NetPriceProductTradePrice");
        XElement own = line.Source.Element(Cac + "Price"), old = NetPrice(line.Old), ours = NetPrice(line.Ours);
        XElement Amount(XElement price) => Child(price, "PriceAmount") ?? Child(price, "ChargeAmount");
        XElement Basis(XElement price) => Child(price, "BaseQuantity") ?? Child(price, "BasisQuantity");
        if (old == null || (ours == null && own != null))
        {
            return;
        }
        if (own == null)
        {
            XElement below = line.Source.Descendants(Cac + "Price").FirstOrDefault();
            if (below != null && SameNumber(Amount(below).Value, Amount(old).Value) && (ours == null || Number(new[] { Amount(ours) }) == 0))
            {
                Use(rule);
                Amount(old).Value = Amount(ours)?.Value ?? "0.00";
            }
        }
        XElement oldBasis = Basis(old), ownBasis = Basis(own), ourBasis = Basis(ours);
        if (oldBasis == null)
        {
            return;
        }
        if (ownBasis == null)
        {
            XElement below = line.Source.Descendants(Cbc + "BaseQuantity").FirstOrDefault();
            if (ourBasis == null && below != null && SameNumber(below.Value, oldBasis.Value))
            {
                Remove(rule, new[] { oldBasis });
            }
        }
        else if (ourBasis != null && SameNumber(ownBasis.Value, oldBasis.Value) && SameNumber(ownBasis.Value, ourBasis.Value)
            && (string)ourBasis.Attribute("unitCode") == ((string)ownBasis.Attribute("unitCode") ?? "")
            && (string)oldBasis.Attribute("unitCode") != (string)ourBasis.Attribute("unitCode")
            && (string)oldBasis.Attribute("unitCode") == (string)Source.Descendants(Cbc + "BaseQuantity").FirstOrDefault(e => e.Attribute("unitCode") != null)?.Attribute("unitCode"))
        {
            // the unit of the first line, for units that are missing or were not known
            Use(rule);
            oldBasis.SetAttributeValue("unitCode", (string)ourBasis.Attribute("unitCode"));
        }
    }

    private static XElement DocumentId(XElement document) => document.Elements().FirstOrDefault(e => e.Name.LocalName is "IssuerAssignedID" or "ID");

    /// <summary>The documents that a line really has.</summary>
    private static void DocumentsOfLine(Line line, XElement[] all)
    {
        XElement[] Documents(XElement l) => l.Elements().Elements().Concat(l.Elements()).Where(IsLineDocument).ToArray();
        XElement[] own = line.Source.Elements(Cac + "DocumentReference").ToArray();
        List<string> left = own.Select(d => ((string)d.Element(Cbc + "ID"))?.Trim()).ToList();
        bool others = false;
        foreach (XElement document in Documents(line.Old))
        {
            string id = DocumentId(document)?.Value.Trim() ?? "";
            if (!left.Remove(id) && all.Elements(Cac + "DocumentReference").Any(d => ((string)d.Element(Cbc + "ID"))?.Trim() == id))
            {
                Remove("R8 a line does not repeat what its sub-lines contain", new[] { document });
                others = true;
            }
        }
        if (others && Documents(line.Old).Length == 0 && Documents(line.Ours).Length == 1 && own.Any(d => ((string)d.Element(Cbc + "ID"))?.Trim() == DocumentId(Documents(line.Ours)[0])?.Value))
        {
            // Comfort has one document for each line, and that was the one of another line.
            Remove("R8 a line does not repeat what its sub-lines contain", Documents(line.Ours));
        }
        foreach (XElement document in Documents(line.Old).Concat(Documents(line.Ours)).ToArray())
        {
            XElement ownDocument = own.FirstOrDefault(d => ((string)d.Element(Cbc + "ID"))?.Trim() == DocumentId(document)?.Value.Trim());
            if (ownDocument != null && ownDocument.Element(Cbc + "DocumentTypeCode") == null && !Documents(line.Ours).Elements().Any(e => e.Name.LocalName == "TypeCode"))
            {
                Remove("R4 type of supporting documents", Documents(line.Old).Elements().Where(e => e.Name.LocalName == "TypeCode" && e.Value is "0" or "916"));
            }
        }
    }

    /// <summary>In credit notes the project is a document of type 50, and the tender has an element of its own.</summary>
    private static void ProjectOfCreditNote(XElement old, XElement ours)
    {
        XElement project = Source.Name.LocalName != "CreditNote" ? null : Source.Elements(Cac + "AdditionalDocumentReference").FirstOrDefault(d => (string)d.Element(Cbc + "DocumentTypeCode") == "50")?.Element(Cbc + "ID");
        if (project == null)
        {
            return;
        }
        const string rule = "U5 project and due date of credit notes";
        XElement[] HeaderDocuments(XElement root) => root.Elements(Cac + "AdditionalDocumentReference")
            .Concat(Named(root, "AdditionalReferencedDocument").Where(d => d.Parent.Name.LocalName is "ApplicableHeaderTradeAgreement" or "ApplicableSupplyChainTradeAgreement")).ToArray();
        // before a supporting document, now SpecifiedProcuringProject
        Remove(rule, HeaderDocuments(old).Where(d => DocumentId(d)?.Value == project.Value && (d.Elements().FirstOrDefault(e => e.Name.LocalName is "TypeCode" or "DocumentTypeCode")?.Value ?? "50") == "50"));
        Remove(rule, ours.Elements(Cac + "AdditionalDocumentReference").Where(d => DocumentId(d)?.Value == project.Value && (string)d.Element(Cbc + "DocumentTypeCode") == "50"));
        XElement id = Child(Named(ours, "SpecifiedProcuringProject").FirstOrDefault(), "ID"), oldId = Child(Named(old, "SpecifiedProcuringProject").FirstOrDefault(), "ID");
        if (id?.Value == project.Value && oldId?.Value == "")
        {
            Use(rule);
            oldId.Value = id.Value;
        }
        string[] tenders = Source.Elements(Cac + "OriginatorDocumentReference").Elements(Cbc + "ID").Select(i => i.Value).ToArray();
        Remove("R11 more of UBL", HeaderDocuments(ours).Where(d => tenders.Contains(DocumentId(d)?.Value) && d.Elements().Any(e => e.Name.LocalName == "TypeCode" && e.Value == "50")));
        Remove("R11 more of UBL", ours.Elements(Cac + "OriginatorDocumentReference").Where(d => tenders.Contains(DocumentId(d)?.Value)));
    }

    /// <summary>Codes and types of documents and attachments, for UBL and CII files.</summary>
    private static void DocumentsOfSource(XElement old, XElement ours)
    {
        (string Id, string Scheme)[] schemes = Source.Descendants().Where(e => e.Name.LocalName is "AdditionalDocumentReference" or "DocumentReference" or "AdditionalReferencedDocument")
            .Select(d => (DocumentId(d)?.Value.Trim(), (string)DocumentId(d)?.Attribute("schemeID") ?? (string)Child(d, "ReferenceTypeCode")))
            .Where(d => d.Item1 != null && d.Item2 != null).ToArray();
        XElement[] Documents(XElement root) => root.Descendants().Where(e => e.Name.LocalName is "AdditionalDocumentReference" or "DocumentReference" or "AdditionalReferencedDocument").ToArray();
        ILookup<string, XElement> known = Documents(old).ToLookup(d => DocumentId(d)?.Value.Trim() ?? "");
        foreach (XElement document in Documents(ours))
        {
            XElement id = DocumentId(document);
            string scheme = (string)id?.Attribute("schemeID") ?? (string)Child(document, "ReferenceTypeCode");
            if (id != null && scheme != null && schemes.Contains((id.Value.Trim(), scheme)) && known[id.Value.Trim()].Any()
                && known[id.Value.Trim()].All(d => DocumentId(d)?.Attribute("schemeID") == null && Child(d, "ReferenceTypeCode") == null))
            {
                Use("R13 more codes are known");
                id.Attribute("schemeID")?.Remove();
                Child(document, "ReferenceTypeCode")?.Remove();
            }
        }
        XElement[] Attachments(XElement root) => root.Descendants().Where(e => e.Name.LocalName is "EmbeddedDocumentBinaryObject" or "AttachmentBinaryObject").ToArray();
        foreach (XElement attachment in Attachments(old).Where(a => (string)a.Attribute("mimeCode") == "application/octet-stream"))
        {
            XElement our = Attachments(ours).FirstOrDefault(a => a.Value == attachment.Value && (string)a.Attribute("filename") == (string)attachment.Attribute("filename"));
            string type = (string)our?.Attribute("mimeCode");
            if (type != null && type != "application/octet-stream" && Attachments(Source).Any(a => (string)a.Attribute("mimeCode") == type && (string)a.Attribute("filename") == (string)our.Attribute("filename")))
            {
                Use("C19 type of an attachment");
                attachment.SetAttributeValue("mimeCode", type);
            }
        }
    }

    /// <summary>What was read from the lines of a UBL file and of its header: the rule if our value is that of the file.</summary>
    private static string RuleOfProperty(string property, string before, string after)
    {
        if (before != "0" && IsMisreadNumber(before) && (after is "null" or "Unknown" || (after != "(missing)" && InSource(property, after))))
        {
            return "R12 no invented codes";
        }
        if (!IsUbl(Source))
        {
            return null;
        }
        after = after.TrimEnd('\n');
        if (property == "._ReceivableSpecifiedTradeAccountingAccounts.Count" && after == Source.Elements(Cbc + "AccountingCost").Count().ToString(CultureInfo.InvariantCulture))
        {
            return "R6 accounting cost of a line";
        }
        if (property == ".SpecifiedProcuringProject.ID" && before == "\"\"" && Source.Name.LocalName == "CreditNote"
            && Source.Elements(Cac + "AdditionalDocumentReference").Any(d => (string)d.Element(Cbc + "DocumentTypeCode") == "50" && "\"" + (string)d.Element(Cbc + "ID") + "\"" == after))
        {
            return "U5 project and due date of credit notes";
        }
        Match line = Regex.Match(property, @"^\.TradeLineItems\[(\d+)\]\.TaxExemptionReason$");
        if (line.Success && before == "null" && AllLines(Source).ElementAtOrDefault(int.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture)) is XElement source
            && "\"" + ((string)Child(source, "Item", "ClassifiedTaxCategory", "TaxExemptionReason"))?.Trim() + "\"" == after)
        {
            return "R21 exemption reason of a line";
        }
        return null;
    }

    /// <summary>If a sub-line was dropped because another one has the same ID, the lines after it have other numbers.</summary>
    private static void AlignLines(Dictionary<string, string> old, Dictionary<string, string> ours)
    {
        const string count = ".TradeLineItems.Count";
        if (!IsUbl(Source) || !old.TryGetValue(count, out string a) || !ours.TryGetValue(count, out string b) || int.Parse(b, CultureInfo.InvariantCulture) - int.Parse(a, CultureInfo.InvariantCulture) != 1)
        {
            return;
        }
        string Id(Dictionary<string, string> lines, int i) => lines.GetValueOrDefault(".TradeLineItems[" + i + "].AssociatedDocument.LineID");
        string Name(Dictionary<string, string> lines, int i) => lines.GetValueOrDefault(".TradeLineItems[" + i + "].Name");
        int total = int.Parse(b, CultureInfo.InvariantCulture);
        int lost = Enumerable.Range(0, total).First(i => i == total - 1 || Id(old, i) != Id(ours, i) || Name(old, i) != Name(ours, i));
        if (Enumerable.Range(0, total).Count(i => Id(ours, i) == Id(ours, lost)) < 2)
        {
            return;
        }
        Use("R22 sub-lines with the same ID");
        ours[count] = a;
        foreach (string key in ours.Keys.Where(k => k.StartsWith(".TradeLineItems[", StringComparison.Ordinal)).ToArray())
        {
            Match m = Regex.Match(key, @"^\.TradeLineItems\[(\d+)\](.*)$", RegexOptions.Singleline);
            int index = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            if (index >= lost)
            {
                string value = ours[key];
                ours.Remove(key);
                if (index > lost)
                {
                    ours[".TradeLineItems[" + (index - 1) + "]" + m.Groups[2].Value] = value;
                }
            }
        }
    }

    private static readonly Lazy<Dictionary<string, string[]>> Codes_ = new Lazy<Dictionary<string, string[]>>(() =>
    {
        // Names of our enum members and the codes they stand for
        List<(string Name, string Code)> all = new List<(string, string)>();
        foreach (Type type in System.Reflection.Assembly.Load("EveryInvoice").GetTypes().Where(t => t.IsEnum && t.IsPublic))
        {
            foreach (System.Reflection.FieldInfo field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                all.Add((field.Name, field.Name));
                if (!field.CustomAttributes.Any(a => a.AttributeType.Name == "EnumStringValueAttribute"))
                {
                    all.Add((field.Name, Convert.ToInt64(field.GetRawConstantValue(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)));
                }
                foreach (System.Reflection.CustomAttributeData attribute in field.CustomAttributes.Where(a => a.AttributeType.Name == "EnumStringValueAttribute"))
                {
                    all.Add((field.Name, (string)attribute.ConstructorArguments[0].Value));
                }
            }
        }
        return all.GroupBy(a => a.Name).ToDictionary(g => g.Key, g => g.Select(a => a.Code).Distinct().ToArray());
    });

    private static string Plain(string value)
    {
        value = Regex.Replace(value.Trim(), @"\s+", " ");
        Match date = Regex.Match(value, @"^(\d{4})-(\d\d)-(\d\d)(T00:00:00(\.0+)?)?([zZ]|[+-]\d\d:\d\d)?$");
        if (date.Success)
        {
            return date.Groups[1].Value + date.Groups[2].Value + date.Groups[3].Value;
        }
        return Regex.IsMatch(value, @"^-?\d+\.\d+$") ? decimal.Parse(value, CultureInfo.InvariantCulture).ToString("0.############", CultureInfo.InvariantCulture) : value;
    }

    /// <summary>True if the file has this value, as text or attribute, or as the code of an enum member. Always true without a file.</summary>
    private static bool InSource(string value)
    {
        if (Source == null)
        {
            return true;
        }
        SourceValues ??= Source.DescendantsAndSelf().Where(e => !e.HasElements).Select(e => e.Value).Concat(Source.DescendantsAndSelf().Attributes().Select(a => a.Value)).Select(Plain).ToHashSet(StringComparer.Ordinal);
        value = Plain(value.Length > 1 && value[0] == '"' ? value.TrimEnd('\n')[1..^1] : value);
        return value.Length == 0 || SourceValues.Contains(value) || (Codes_.Value.TryGetValue(value, out string[] codes) && codes.Any(SourceValues.Contains));
    }

    /// <summary>The same for a property: some values are the translation of what the file has.</summary>
    private static bool InSource(string property, string value)
    {
        value = value.TrimEnd('\n');
        if (Source == null || InSource(value))
        {
            return true;
        }
        string[] Values(XName name) => Source.Descendants(name).Select(e => e.Value.Trim()).ToArray();
        if (property.EndsWith(".DueDateTypeCode", StringComparison.Ordinal))
        {
            string code = value switch { "InvoiceDate" => "3", "DeliveryDate" => "35", "PaymentDate" => "432", _ => null };
            return Values(Cbc + "DescriptionCode").Contains(code);
        }
        if (property.EndsWith(".SubjectCode", StringComparison.Ordinal))
        {
            return Values(Cbc + "Note").Any(n => n.StartsWith("#" + value + "#", StringComparison.Ordinal));
        }
        if (property.EndsWith("TaxRegistration", StringComparison.Ordinal) || Regex.IsMatch(property, @"TaxRegistration\[\d+\]\.SchemeID$"))
        {
            // BT-32 has any scheme but VAT in UBL
            return value == "FC" && Source.Descendants(Cac + "TaxScheme").Elements(Cbc + "ID").Any(i => i.Value.Trim() != "VAT");
        }
        if (property == ".Profile")
        {
            return value == "XRechnung" && Source.Descendants().Any(e => !e.HasElements && Regex.IsMatch(e.Value.Trim(), "^urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:(xrechnung|extension:xrechnung|xrechnung:cvd)"));
        }
        if (Regex.IsMatch(property, @"^\.AdditionalReferencedDocuments\[\d+\]\."))
        {
            return value == "ReferenceDocument" || value == "\"application/octet-stream\""
                || (value == "PriceSalesCatalogueResponse" && Source.Elements(Cac + "OriginatorDocumentReference").Any());
        }
        return false;
    }

    /// <summary>True if all values of an element that only we write are from the file.</summary>
    private static bool WrittenFromSource(string rule, XElement element)
    {
        string[] Values(string name) => Source.Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value.Trim()).ToArray();
        foreach (XElement leaf in element.DescendantsAndSelf().Where(e => !e.HasElements && (e.Name.LocalName is "DescriptionCode" or "DueDateTypeCode" ? !Named(Source, e.Name.LocalName).Any(s => s.Value.Trim() == e.Value) : !InSource(e.Value))))
        {
            string value = leaf.Value.Trim();
            // C10, U12, Z2: the name of a line without one
            bool known = leaf.Name.LocalName == "Name" && value == "TEXT" && rule.EndsWith("comment lines", StringComparison.Ordinal)
                || rule == "Z2 comment lines" && Number(new[] { leaf }) == 0 // and the amounts of the complete line
                || leaf.Name.LocalName switch
            {
                // UBL and CII have different codes for the tax point
                "DueDateTypeCode" => Values("DescriptionCode").Contains(value switch { "5" => "3", "29" => "35", "72" => "432", _ => null }),
                "DescriptionCode" => Values("DueDateTypeCode").Contains(value switch { "3" => "5", "35" => "29", "432" => "72", _ => null }),
                // "#AAI#text" in UBL
                "SubjectCode" => Values("Note").Any(n => n.StartsWith("#" + value + "#", StringComparison.Ordinal)),
                // the tender, OriginatorDocumentReference in UBL
                "TypeCode" => value == "50" && Source.Elements(Cac + "OriginatorDocumentReference").Elements(Cbc + "ID").Any(i => i.Value.Trim() == DocumentId(leaf.Parent)?.Value),
                // the schema wants a value (U4, U17)
                "NetworkID" or "ID" => value == "NA" && leaf.Parent.Name.LocalName is "CardAccount" or "OrderReference",
                // UBL has the net price and the discount
                "ChargeAmount" => leaf.Parent.Name.LocalName == "GrossPriceProductTradePrice" && leaf.Parent.Parent.Elements().FirstOrDefault(e => e.Name.LocalName == "NetPriceProductTradePrice") is XElement net
                    && Number(new[] { leaf }) == Number(new[] { Child(net, "ChargeAmount") }) + Number(leaf.Parent.Descendants().Where(e => e.Name.LocalName == "ActualAmount")),
                _ => false
            };
            if (!known)
            {
                return false;
            }
        }
        return true;
    }

    private static string[] SortedTerms(IEnumerable<string> lines)
    {
        return lines.Select(l => l.Trim()).Where(l => l.Length > 0)
            .Select(l => Regex.IsMatch(l, @"^#(SKONTO|VERZUG)#TAGE=\d+#PROZENT=\d+\.\d\d#(BASISBETRAG=-?\d+\.\d\d#)?$") ? Regex.Replace(l, @"=0+(?=\d)", "=") : "text " + l)
            .OrderBy(l => l, StringComparer.Ordinal).ToArray();
    }

    /// <summary>True if the payment terms that we read are exactly the lines of the file.</summary>
    private static bool SamePaymentTerms(Dictionary<string, string> ours)
    {
        if (Source == null)
        {
            return true;
        }
        List<string> lines = new List<string>();
        for (int i = 0; ours.ContainsKey(".PaymentTerms[" + i + "].Description"); i++)
        {
            string Get(string name) => ours[".PaymentTerms[" + i + "]." + name].TrimEnd('\n');
            string Amount(string name) => decimal.Parse(Get(name), CultureInfo.InvariantCulture).ToString("0.00", CultureInfo.InvariantCulture);
            if (Get("DueDays") != "null" && Get("Percentage") != "null")
            {
                lines.Add("#" + Get("PaymentTermsType").ToUpperInvariant() + "#TAGE=" + Get("DueDays") + "#PROZENT=" + Amount("Percentage") + "#" + (Get("BaseAmount") == "null" ? "" : "BASISBETRAG=" + Amount("BaseAmount") + "#"));
            }
            if (Get("Description") != "null")
            {
                lines.AddRange(Get("Description")[1..^1].Split('\n'));
            }
        }
        IEnumerable<string> own = Source.Elements(Cac + "PaymentTerms").Elements(Cbc + "Note").Concat(Named(Source, "SpecifiedTradePaymentTerms").Elements().Where(e => e.Name.LocalName == "Description")).SelectMany(e => e.Value.Split('\n'));
        return SortedTerms(own).SequenceEqual(SortedTerms(lines));
    }

    /// <summary>The value is in the file, but at another place.</summary>
    private static bool AcceptedLoss(string property, string value)
    {
        string name = property[(property.LastIndexOf('.') + 1)..];
        if (property.StartsWith(".Notes[", StringComparison.Ordinal))
        {
            return name is "SubjectCode" or "ContentCode" && Named(Source, "IncludedNote").Any(n => Child(n, name) == null || !InSource(property, Child(n, name).Value) || Child(n, name).Value.Trim() != value);
        }
        if (name == "SchemeID" && property.Contains("TaxRegistration[", StringComparison.Ordinal))
        {
            return Named(Source, "SpecifiedTaxRegistration").Elements().Any(e => (string)e.Attribute("schemeID") is not ("VA" or "FC" or "VAT"));
        }
        // An electronic address needs a scheme. 0321 is none; the released package made 321 of it.
        return property.Contains("ElectronicAddress", StringComparison.Ordinal)
            && Source.Descendants().Any(e => "\"" + e.Value + "\"" == value.TrimEnd('\n') && (string)e.Attribute("schemeID") is "0321" or "0" or "7");
    }

    /// <summary>Files that only one of the two can load, or that have another exception.</summary>
    /// <param name="before">the exception, null if the file was loaded</param>
    public static bool IsKnownLoadDifference(string file, string before, string after)
    {
        if (before == after)
        {
            return true;
        }
        if (after == null)
        {
            // R16: the released package does not know the identifier of XRechnung CVD
            return File.ReadAllText(file).Contains(":xrechnung:cvd_", StringComparison.Ordinal);
        }
        // an invoice inside of another element
        return before != null && after == "EXCEPTION s2industries.ZUGFeRD.UnsupportedException: The root element of the file is no UBL invoice or credit note."
            && XDocument.Load(file).Root.Name.LocalName is not ("Invoice" or "CreditNote");
    }

    /// <summary>True if the file has this code, also as the subject of a note in UBL.</summary>
    private static bool HasCode(XElement element)
    {
        string code = element.Value;
        XElement note = element.Parent?.Name.LocalName == "IncludedNote" ? element.Parent : null;
        XElement[] same = Named(Source, "IncludedNote").Where(n => Child(n, "Content")?.Value.Trim() == Child(note, "Content")?.Value.Trim()).ToArray();
        if (note != null && same.Length > 0)
        {
            return same.Any(n => Child(n, element.Name.LocalName)?.Value.Trim() == code); // the code of this note, not of another one
        }
        if (element.Name.LocalName == "SubjectCode")
        {
            return Named(Source, "SubjectCode").Any(e => e.Value.Trim() == code) || Source.Elements(Cbc + "Note").Any(e => e.Value.Trim().StartsWith("#" + code + "#", StringComparison.Ordinal));
        }
        return Source.DescendantsAndSelf().Any(e => (!e.HasElements && e.Name.LocalName.EndsWith("Code", StringComparison.Ordinal) && e.Value.Trim() == code) || e.Attributes().Any(a => a.Value == code)
            || (e.Name == Cbc + "Note" && e.Value.Trim().StartsWith("#" + code + "#", StringComparison.Ordinal)));
    }

    /// <summary>True if the file has a charge of this amount without this element.</summary>
    private static bool ChargeWithout(XElement ours, params string[] names)
    {
        if (Source == null)
        {
            return true;
        }
        decimal? Amount(XElement charge) => Number(charge.Elements().Where(e => e.Name.LocalName is "ActualAmount" or "Amount").Take(1)) is decimal amount ? decimal.Round(amount, 2) : null;
        return Source.Descendants().Where(e => e.Name.LocalName is "SpecifiedTradeAllowanceCharge" or "AppliedTradeAllowanceCharge" or "AllowanceCharge" && Amount(e) == Amount(ours))
            .Any(e => !e.Elements().Any(c => names.Contains(c.Name.LocalName) && c.Value.Trim().Length > 0));
    }

    private static bool IsCreditorId(string id)
    {
        return Source == null || Source.Descendants(Cbc + "ID").Any(i => i.Value.Trim() == id && (string)i.Attribute("schemeID") == "SEPA");
    }

    /// <summary>
    /// What the released package made of numeric codes of the file that it did not know: the number, or the member at that position of the enum.
    /// </summary>
    private static bool IsMisreadNumber(string value)
    {
        if (Source == null)
        {
            return false;
        }
        foreach (string text in Source.DescendantsAndSelf().Where(e => !e.HasElements && Regex.IsMatch(e.Name.LocalName, "Code$|^ID$|^CountryID$")).Select(e => e.Value).Concat(Source.Descendants().Attributes().Select(a => a.Value)))
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && (value == number.ToString(CultureInfo.InvariantCulture) || Compat.Old.CodeWalk.NamesOf(number).Contains(value)))
            {
                return true;
            }
        }
        return false;
    }
}
