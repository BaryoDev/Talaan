// Part of EveryInvoice, not of ZUGFeRD.PDF-csharp. Licensed under the Apache License, Version 2.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace s2industries.ZUGFeRD.PDF
{
    /// <summary>
    /// Tells whether two xml files of a PDF are the same invoice in two formats. Some programs embed ZUGFeRD 1.0 beside
    /// ZUGFeRD 2, so that older programs can read the PDF too. EveryInvoice.Validation follows the same rules.
    /// </summary>
    internal sealed class InvoiceIdentity
    {
        private static readonly string[] _Ubl =
        {
            "ID", "IssueDate", "AccountingSupplierParty/Party/PartyLegalEntity/RegistrationName", "DocumentCurrencyCode", "LegalMonetaryTotal/TaxInclusiveAmount"
        };

        // local names below the root: number, date, seller, currency, total with VAT
        private static readonly Dictionary<string, string[]> _Paths = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["CrossIndustryDocument"] = new[]
            {
                "HeaderExchangedDocument/ID",
                "HeaderExchangedDocument/IssueDateTime/DateTimeString",
                "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeAgreement/SellerTradeParty/Name",
                "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeSettlement/InvoiceCurrencyCode",
                "SpecifiedSupplyChainTradeTransaction/ApplicableSupplyChainTradeSettlement/SpecifiedTradeSettlementMonetarySummation/GrandTotalAmount"
            },
            ["CrossIndustryInvoice"] = new[]
            {
                "ExchangedDocument/ID",
                "ExchangedDocument/IssueDateTime/DateTimeString",
                "SupplyChainTradeTransaction/ApplicableHeaderTradeAgreement/SellerTradeParty/Name",
                "SupplyChainTradeTransaction/ApplicableHeaderTradeSettlement/InvoiceCurrencyCode",
                "SupplyChainTradeTransaction/ApplicableHeaderTradeSettlement/SpecifiedTradeSettlementHeaderMonetarySummation/GrandTotalAmount"
            },
            ["Invoice"] = _Ubl,
            ["CreditNote"] = _Ubl
        };


        /// <summary>The five values as text, equal for the same invoice in another format</summary>
        internal string Key { get; private set; }

        /// <summary>1 for ZUGFeRD 1.0, 2 for ZUGFeRD 2.0, 3 for all others</summary>
        internal int Age { get; private set; }

        /// <summary>The profiles Minimum and Basic WL have no lines. Such a file is only used if no other one has lines.</summary>
        internal bool HasLines { get; private set; }


        /// <returns>null if one of the values is missing, there twice or not in the expected form</returns>
        internal static InvoiceIdentity Read(byte[] xml)
        {
            XElement root;
            try
            {
                using (XmlReader reader = XmlReader.Create(new MemoryStream(xml, writable: false), new XmlReaderSettings() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    root = XDocument.Load(reader, LoadOptions.PreserveWhitespace).Root;
                }
            }
            catch (Exception ex) when (ex is XmlException || ex is ArgumentException || ex is NotSupportedException)
            {
                return null;
            }

            if (!_Paths.TryGetValue(root.Name.LocalName, out string[] paths))
            {
                return null;
            }
            XElement[] values = paths.Select(p => _Single(root, p)).ToArray();
            if (values.Any(v => (v == null) || v.HasElements))
            {
                return null;
            }

            bool cii = root.Name.LocalName.StartsWith("Cross", StringComparison.Ordinal);
            if (cii && (((string)values[1].Attribute("format"))?.Trim() != "102"))
            {
                return null;
            }
            string number = values[0].Value.Trim();
            string seller = String.Join(" ", values[2].Value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            string currency = values[3].Value.Trim();
            if (!DateTime.TryParseExact(values[1].Value.Trim(), cii ? "yyyyMMdd" : "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)
                || !Decimal.TryParse(values[4].Value.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal total)
                || (number.Length == 0) || (seller.Length == 0) || (currency.Length == 0))
            {
                return null;
            }

            bool zugferd20 = _Find(root, "ExchangedDocumentContext/GuidelineSpecifiedDocumentContextParameter/ID").Any(id => id.Value.Contains(":2p0:"));
            return new InvoiceIdentity()
            {
                // G29 writes 119 and 119.00 the same
                Key = String.Join("\n", number, date.ToString("yyyyMMdd", CultureInfo.InvariantCulture), seller, currency, total.ToString("G29", CultureInfo.InvariantCulture)),
                Age = (root.Name.LocalName == "CrossIndustryDocument") ? 1 : zugferd20 ? 2 : 3,
                HasLines = cii ? root.Elements().Elements().Any(e => e.Name.LocalName == "IncludedSupplyChainTradeLineItem")
                    : root.Elements().Any(e => (e.Name.LocalName == "InvoiceLine") || (e.Name.LocalName == "CreditNoteLine"))
            };
        } // !Read()


        private static XElement _Single(XElement root, string path)
        {
            XElement[] found = _Find(root, path).Take(2).ToArray();
            return (found.Length == 1) ? found[0] : null;
        } // !_Single()


        private static IEnumerable<XElement> _Find(XElement root, string path)
        {
            IEnumerable<XElement> retval = new[] { root };
            foreach (string name in path.Split('/'))
            {
                retval = retval.Elements().Where(e => e.Name.LocalName == name);
            }
            return retval;
        } // !_Find()
    }
}
