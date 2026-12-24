/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */
// Changed for EveryInvoice: element order, credit note details, category O rates, tax representative, line nesting; see docs/differences-from-zugferd-csharp.md.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace s2industries.ZUGFeRD
{
    internal class InvoiceDescriptor22UBLWriter : IInvoiceDescriptorWriter
    {
        private ProfileAwareXmlTextWriter _Writer;
        private InvoiceDescriptor _Descriptor;
        private ILookup<string, TradeLineItem> _LinesByParentLineID;
        private HashSet<string> _LineIDs;
        private HashSet<TradeLineItem> _WrittenLines;

        // UBL nests sub lines, so writing them is recursive. Files with deeper nesting are broken or hostile.
        // What Peppol writes for the mandatory order number if only the number of the seller is known.
        internal const string NO_ORDER_NUMBER = "NA";

        private const int MAX_LINE_DEPTH = 100;

        private readonly Profile ALL_PROFILES = Profile.Minimum | Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung;

        /// <summary>
        /// Schreibt UBL; BR-53 und R054 koppeln BT-6 an die tatsächliche BT-111-Ausgabe.
        /// </summary>
        public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.UBL, InvoiceFormatOptions options = null)
        {
            if (!stream.CanWrite || !stream.CanSeek)
            {
                throw new IllegalStreamException("Cannot write to stream");
            }


            long streamPosition = stream.Position;

            this._Descriptor = descriptor;
            this._Options = options ?? new InvoiceFormatOptions();
            this._Writer = new ProfileAwareXmlTextWriter(stream, descriptor.Profile, options?.AutomaticallyCleanInvalidCharacters ?? false);
            bool isInvoice = (descriptor._UblDocument?.Key == descriptor.Type)
                ? descriptor._UblDocument.Value.Value // saved as it was loaded
                : _IsInvoiceAccordingToUBLSpecification(descriptor.Type);
            this._PaymentMeansTextWritten = false;

            Dictionary<string, string> namespaces = new Dictionary<string, string>()
            {
                { "cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2" },
                { "cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" },
                { "ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2" },
                { "xs", "http://www.w3.org/2001/XMLSchema" }
            };

            if (isInvoice)
            {
                namespaces.Add("ubl", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            }
            else
            {
                namespaces.Add("ubl", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
            }
            this._Writer.SetNamespaces(namespaces);


            _Writer.WriteStartDocument();
            _WriteHeaderComments(_Writer, options);

            #region Kopfbereich
            // UBL has different namespace for different types
            if (isInvoice)
            {
                _Writer.WriteStartElement("ubl", "Invoice");
                _Writer.WriteAttributeString("xmlns", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            }
            else
            {
                _Writer.WriteStartElement("ubl", "CreditNote");
                _Writer.WriteAttributeString("xmlns", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
            }
            _Writer.WriteAttributeString("xmlns", "cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            _Writer.WriteAttributeString("xmlns", "cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
            _Writer.WriteAttributeString("xmlns", "ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2");
            _Writer.WriteAttributeString("xmlns", "xs", "http://www.w3.org/2001/XMLSchema");
            #endregion


            // Lines below lines and payments for others are only valid in the extension.
            _LineIDs = new HashSet<string>(descriptor.GetTradeLineItems().Select(t => t.AssociatedDocument?.LineID).Where(id => !String.IsNullOrEmpty(id)));
            bool needsExtension = (isInvoice && descriptor.ThirdPartyPayments.Any()) || descriptor.GetTradeLineItems().Any(_IsSubLine);
            _Writer.WriteOptionalElementString("cbc", "CustomizationID", needsExtension ? ProfileExtensions.XRECHNUNG_EXTENSION : descriptor._XRechnungExtension ?? ProfileExtensions.XRECHNUNG);
            _Writer.WriteOptionalElementString("cbc", "ProfileID", String.IsNullOrWhiteSpace(this._Descriptor.BusinessProcess) ? "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0" : this._Descriptor.BusinessProcess); // BT-23

            _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.InvoiceNo); //Rechnungsnummer

            if (this._Descriptor.InvoiceDate.HasValue)
            {
                _Writer.WriteOptionalElementString("cbc", "IssueDate", _formatDate(this._Descriptor.InvoiceDate.Value, false, true));
            }


            // DueDate (BT-9)
            // has cardinality 0..1
            DateTime? dueDate = this._Descriptor.GetTradePaymentTerms().FirstOrDefault(x => x.DueDate != null)?.DueDate;
            if (isInvoice)
            {
                if (dueDate != null)
                {
                    _Writer.WriteOptionalElementString("cbc", "DueDate", _formatDate(dueDate.Value, false, true));
                }
            }

            // BT-7 and BT-8 exclude each other (BR-CO-03). UBL has one value for the invoice, not one for each tax rate.
            DateTime? taxPointDate = this._Descriptor.GetApplicableTradeTaxes().FirstOrDefault(t => t.TaxPointDate.HasValue)?.TaxPointDate;
            DateTypeCodes? taxPointDateCode = taxPointDate.HasValue ? null : this._Descriptor.GetApplicableTradeTaxes().FirstOrDefault(t => t.DueDateTypeCode.HasValue)?.DueDateTypeCode;
            if (!isInvoice && taxPointDate.HasValue)
            {
                _Writer.WriteOptionalElementString("cbc", "TaxPointDate", _formatDate(taxPointDate.Value, false, true));
            }

            if (isInvoice)
            {
                _Writer.WriteOptionalElementString("cbc", "InvoiceTypeCode", String.Format("{0}", EnumExtensions.EnumToString<InvoiceType>(this._Descriptor.Type))); //Code für den Rechnungstyp
            }
            else
            {
                _Writer.WriteOptionalElementString("cbc", "CreditNoteTypeCode", String.Format("{0}", EnumExtensions.EnumToString<InvoiceType>(this._Descriptor.Type))); //Code für den Rechnungstyp
            }


            _writeNotes(_Writer, this._Descriptor.Notes);

            if (isInvoice && taxPointDate.HasValue)
            {
                _Writer.WriteOptionalElementString("cbc", "TaxPointDate", _formatDate(taxPointDate.Value, false, true));
            }

            _Writer.WriteOptionalElementString("cbc", "DocumentCurrencyCode", this._Descriptor.Currency.EnumToString());

            //   BT-6
            // BR-53/R054: BT-6 nur zusammen mit der tatsächlich geschriebenen BT-111-Gruppe.
            // R005 verlangt eine andere Währung; auch die Voraussetzungen für BT-110 gehören zur Bedingung.
            bool writeAccountingCurrency = this._Descriptor.AnyApplicableTradeTaxes() &&
                this._Descriptor.TaxTotalAmount.HasValue &&
                this._Descriptor.TaxCurrency.HasValue &&
                this._Descriptor.TaxCurrency.Value != this._Descriptor.Currency &&
                this._Descriptor.TaxTotalAmountInAccountingCurrency.HasValue;
            if (writeAccountingCurrency)
            {
                _Writer.WriteOptionalElementString("cbc", "TaxCurrencyCode", this._Descriptor.TaxCurrency.Value.EnumToString());
            }

            //   BT-19
            if (this._Descriptor.AnyReceivableSpecifiedTradeAccountingAccounts())
            {
                foreach (ReceivableSpecifiedTradeAccountingAccount traceAccountingAccount in this._Descriptor.GetReceivableSpecifiedTradeAccountingAccounts())
                {
                    if (string.IsNullOrWhiteSpace(traceAccountingAccount.TradeAccountID))
                    {
                        continue;
                    }

                    _Writer.WriteOptionalElementString("cbc", "AccountingCost", traceAccountingAccount.TradeAccountID);

                    break; // Cardinality 0..1
                }
            }

            _Writer.WriteOptionalElementString("cbc", "BuyerReference", this._Descriptor.ReferenceOrderNo);

            if (this._Descriptor.BillingPeriodStart.HasValue || this._Descriptor.BillingPeriodEnd.HasValue || taxPointDateCode.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod");

                if (this._Descriptor.BillingPeriodStart.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "StartDate", _formatDate(this._Descriptor.BillingPeriodStart.Value, false, true));
                }
                if (this._Descriptor.BillingPeriodEnd.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "EndDate", _formatDate(this._Descriptor.BillingPeriodEnd.Value, false, true));
                }
                if (taxPointDateCode.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "DescriptionCode", UBLTaxPointDateCodeMapper.Map(taxPointDateCode.Value)); // BT-8
                }

                _Writer.WriteEndElement(); // !InvoicePeriod
            }

            // OrderReference is optional
            if (!string.IsNullOrWhiteSpace(this._Descriptor.OrderNo) || !string.IsNullOrWhiteSpace(this._Descriptor.SellerOrderReferencedDocument?.ID))
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerOrderReferencedDocumentComment);
                _Writer.WriteStartElement("cac", "OrderReference");
                _Writer.WriteOptionalElementString("cbc", "ID", string.IsNullOrWhiteSpace(this._Descriptor.OrderNo) ? NO_ORDER_NUMBER : this._Descriptor.OrderNo); // mandatory in the schema
                _Writer.WriteOptionalElementString("cbc", "SalesOrderID",
                    this._Descriptor.SellerOrderReferencedDocument?.ID);
                _Writer.WriteEndElement(); // !OrderReference
            }

            // BillingReference, one group for each preceding invoice (BG-3)
            foreach (InvoiceReferencedDocument invoiceReferencedDocument in this._Descriptor.GetInvoiceReferencedDocuments().Where((d, i) => (i == 0) || !String.IsNullOrWhiteSpace(d.ID)))
            {
                _Writer.WriteStartElement("cac", "BillingReference");
                _Writer.WriteStartElement("cac", "InvoiceDocumentReference", Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                _Writer.WriteOptionalElementString("cbc", "ID", invoiceReferencedDocument.ID);
                if (invoiceReferencedDocument.IssueDateTime.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "IssueDate", _formatDate(invoiceReferencedDocument.IssueDateTime.Value, false, true));
                }
                _Writer.WriteEndElement(); // !cac:InvoiceDocumentReference
                _Writer.WriteEndElement(); // !cac:BillingReference
            }

            // DespatchDocumentReference
            if (this._Descriptor.DespatchAdviceReferencedDocument != null)
            {
                _WriteComment(_Writer, options, InvoiceCommentConstants.DespatchAdviceReferencedDocumentComment);
                _Writer.WriteStartElement("cac", "DespatchDocumentReference");
                _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.DespatchAdviceReferencedDocument.ID);
                _Writer.WriteEndElement(); // !DespatchDocumentReference
            }

            // ReceiptDocumentReference
            if (this._Descriptor.ReceivingAdviceReferencedDocument != null)
            {
                _Writer.WriteStartElement("cac", "ReceiptDocumentReference", Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.ReceivingAdviceReferencedDocument.ID);
                _Writer.WriteEndElement(); // !ReceiptDocumentReference
            }

            // OriginatorDocumentReference (BT-17), not more than one. The two schemas have it at different positions.
            AdditionalReferencedDocument tender = this._Descriptor.AdditionalReferencedDocuments
                .FirstOrDefault(d => (d.TypeCode == AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse) && !String.IsNullOrWhiteSpace(d.ID) &&
                                     (d.AttachmentBinaryObject == null) && String.IsNullOrWhiteSpace(d.URIID));
            if (isInvoice)
            {
                _writeOriginatorDocumentReference(tender);
            }

            // ContractDocumentReference
            if (this._Descriptor.ContractReferencedDocument != null)
            {
                _Writer.WriteStartElement("cac", "ContractDocumentReference");
                _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.ContractReferencedDocument.ID);
                _Writer.WriteEndElement(); // !ContractDocumentReference
            }

            if (this._Descriptor.AdditionalReferencedDocuments.Count > 0)
            {
                foreach (AdditionalReferencedDocument document in this._Descriptor.AdditionalReferencedDocuments.Where(d => d != tender))
                {
                    _Writer.WriteStartElement("cac", "AdditionalDocumentReference");
                    _Writer.WriteStartElement("cbc", "ID"); // BT-18, BT-122

                    // UBL-SR-43: only an invoiced object (type 130) has a scheme and a type code
                    bool isInvoicedObject = document.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet;
                    if (document.ReferenceTypeCode.HasValue && isInvoicedObject && !String.IsNullOrWhiteSpace(document.ID))
                    {
                        _Writer.WriteAttributeString("schemeID", document.ReferenceTypeCode.Value.EnumToString()); // BT-18-1
                    }

                    if (!String.IsNullOrWhiteSpace(document.ID))
                    {
                        _Writer.WriteValue(document.ID);
                    }
                    _Writer.WriteEndElement(); // !cbc:ID
                    if (isInvoicedObject)
                    {
                        _Writer.WriteOptionalElementString("cbc", "DocumentTypeCode", EnumExtensions.EnumToString<AdditionalReferencedDocumentTypeCode>(document.TypeCode.Value));
                    }
                    _Writer.WriteOptionalElementString("cbc", "DocumentDescription", document.Name); // BT-123

                    if ((document.AttachmentBinaryObject != null) || !String.IsNullOrWhiteSpace(document.URIID))
                    {
                        _Writer.WriteStartElement("cac", "Attachment");

                        if (document.AttachmentBinaryObject != null)
                        {
                            _Writer.WriteStartElement("cbc", "EmbeddedDocumentBinaryObject"); // BT-125
                            _Writer.WriteAttributeString("filename", document.Filename);
                            _Writer.WriteAttributeString("mimeCode", MimeTypeMapper.GetMimeType(document.Filename, document._MimeType));
                            _Writer.WriteValue(Convert.ToBase64String(document.AttachmentBinaryObject));
                            _Writer.WriteEndElement(); // !cbc:EmbeddedDocumentBinaryObject
                        }

                        if (!String.IsNullOrWhiteSpace(document.URIID))
                        {
                            _Writer.WriteStartElement("cac", "ExternalReference");
                            _Writer.WriteOptionalElementString("cbc", "URI", document.URIID); // BT-124
                            _Writer.WriteEndElement(); // !cac:ExternalReference
                        }

                        _Writer.WriteEndElement(); // !cac:Attachment
                    }

                    _Writer.WriteEndElement(); // !AdditionalDocumentReference
                }
            }

            // ProjectReference
            if ((this._Descriptor.SpecifiedProcuringProject != null) && !isInvoice)
            {
                // The credit note schema has no ProjectReference, EN 16931 uses a document reference of type 50 instead.
                if (!String.IsNullOrWhiteSpace(this._Descriptor.SpecifiedProcuringProject.ID))
                {
                    _Writer.WriteStartElement("cac", "AdditionalDocumentReference");
                    _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.SpecifiedProcuringProject.ID); // BT-11
                    _Writer.WriteOptionalElementString("cbc", "DocumentTypeCode", "50");
                    _Writer.WriteEndElement(); // !AdditionalDocumentReference
                }
            }
            else if (this._Descriptor.SpecifiedProcuringProject != null)
            {
                _Writer.WriteStartElement("cac", "ProjectReference");
                _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.SpecifiedProcuringProject.ID);
                _Writer.WriteEndElement(); // !ProjectReference
            }

            if (!isInvoice)
            {
                _writeOriginatorDocumentReference(tender);
            }


            #region SellerTradeParty

            // AccountingSupplierParty = PartyTypes.SellerTradeParty
            _WriteComment(_Writer, options, InvoiceCommentConstants.SellerTradePartyComment);
            _writeOptionalParty(_Writer, PartyTypes.SellerTradeParty, this._Descriptor.Seller, this._Descriptor.SellerContact, this._Descriptor.SellerElectronicAddress, this._Descriptor.SellerTaxRegistration);
            #endregion

            #region BuyerTradeParty
            //AccountingCustomerParty = PartyTypes.BuyerTradeParty
            _WriteComment(_Writer, options, InvoiceCommentConstants.BuyerTradePartyComment);
            _writeOptionalParty(_Writer, PartyTypes.BuyerTradeParty, this._Descriptor.Buyer, this._Descriptor.BuyerContact, this._Descriptor.BuyerElectronicAddress, this._Descriptor.BuyerTaxRegistration);
            #endregion

            _writePayee(this._Descriptor.Payee);

            if (this._Descriptor.SellerTaxRepresentative != null)
            {
                _writeOptionalParty(_Writer, PartyTypes.SellerTaxRepresentativeTradeParty, this._Descriptor.SellerTaxRepresentative, taxRegistrations: this._Descriptor.SellerTaxRepresentativeTaxRegistration);
            }

            // Delivery = ShipToTradeParty
            if ((this._Descriptor.ShipTo != null) || (this._Descriptor.ActualDeliveryDate.HasValue))
            {
                _Writer.WriteStartElement("cac", "Delivery");

                if (this._Descriptor.ActualDeliveryDate.HasValue)
                {
                    _Writer.WriteStartElement("cbc", "ActualDeliveryDate");
                    _Writer.WriteValue(_formatDate(this._Descriptor.ActualDeliveryDate.Value, false, true));
                    _Writer.WriteEndElement(); // !ActualDeliveryDate
                }

                if (this._Descriptor.ShipTo != null)
                {
                    _Writer.WriteStartElement("cac", "DeliveryLocation");

                    _writeId(String.IsNullOrWhiteSpace(this._Descriptor.ShipTo.ID?.ID) ? this._Descriptor.ShipTo.GlobalID : this._Descriptor.ShipTo.ID); // BT-71, only one
                    _Writer.WriteStartElement("cac", "Address");
                    _Writer.WriteOptionalElementString("cbc", "StreetName", this._Descriptor.ShipTo.Street);
                    _Writer.WriteOptionalElementString("cbc", "AdditionalStreetName", this._Descriptor.ShipTo.Street2);
                    _Writer.WriteOptionalElementString("cbc", "CityName", this._Descriptor.ShipTo.City);
                    _Writer.WriteOptionalElementString("cbc", "PostalZone", this._Descriptor.ShipTo.Postcode);
                    _Writer.WriteOptionalElementString("cbc", "CountrySubentity", this._Descriptor.ShipTo.CountrySubdivisionName);
                    _writeAddressLine(this._Descriptor.ShipTo.AddressLine3);
                    _Writer.WriteStartElement("cac", "Country");
                    if (this._Descriptor.ShipTo.Country.HasValue)
                    {
                        _Writer.WriteOptionalElementString("cbc", "IdentificationCode", this._Descriptor.ShipTo.Country.Value.EnumToString());
                    }
                    _Writer.WriteEndElement(); // !Country
                    _Writer.WriteEndElement(); // !Address
                    _Writer.WriteEndElement(); // !DeliveryLocation

                    if (!string.IsNullOrWhiteSpace(this._Descriptor.ShipTo.Name))
                    {
                        _Writer.WriteStartElement("cac", "DeliveryParty");
                        _Writer.WriteStartElement("cac", "PartyName");
                        _Writer.WriteStartElement("cbc", "Name");
                        _Writer.WriteValue(this._Descriptor.ShipTo.Name);
                        _Writer.WriteEndElement(); // !Name
                        _Writer.WriteEndElement(); // !PartyName
                        _Writer.WriteEndElement(); // !DeliveryParty
                    }
                }

                _Writer.WriteEndElement(); // !Delivery
            }

            // PaymentMeans
            _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableHeaderTradeSettlementComment);
            if (!this._Descriptor.AnyCreditorFinancialAccount() && !this._Descriptor.AnyDebitorFinancialAccount())
            {
                if (this._Descriptor.PaymentMeans != null)
                {

                    if ((this._Descriptor.PaymentMeans != null) && this._Descriptor.PaymentMeans.TypeCode.HasValue)
                    {
                        _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                        _Writer.WriteStartElement("cac", "PaymentMeans", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                        _writePaymentMeansCode();
                        if (!isInvoice && dueDate.HasValue)
                        {
                            // the credit note schema has no DueDate, BT-9 belongs here
                            _Writer.WriteOptionalElementString("cbc", "PaymentDueDate", _formatDate(dueDate.Value, false, true));
                        }
                        _Writer.WriteOptionalElementString("cbc", "PaymentID", this._Descriptor.PaymentReference);

                        if (!String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.FinancialCard?.Id) || !String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.FinancialCard?.CardholderName))
                        {
                            _Writer.WriteStartElement("cac", "CardAccount", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                            _Writer.WriteOptionalElementString("cbc", "PrimaryAccountNumberID", this._Descriptor.PaymentMeans.FinancialCard.Id);
                            _Writer.WriteOptionalElementString("cbc", "NetworkID", "NA"); // mandatory in the schema, EN 16931 has no such term
                            _Writer.WriteOptionalElementString("cbc", "HolderName", this._Descriptor.PaymentMeans.FinancialCard.CardholderName);
                            _Writer.WriteEndElement(); //!CardAccount
                        }

                        if (this._Descriptor.PaymentMeans.TypeCode.In(PaymentMeansTypeCodes.DirectDebit, PaymentMeansTypeCodes.SEPADirectDebit) && !String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.SEPAMandateReference))
                        {
                            _Writer.WriteStartElement("cac", "PaymentMandate");
                            _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.PaymentMeans.SEPAMandateReference); // BT-89, the debtor account is not known
                            _Writer.WriteEndElement(); // !PaymentMandate
                        }
                        _Writer.WriteEndElement(); // !PaymentMeans
                    }
                }
            }
            else
            {
                foreach (BankAccount account in this._Descriptor.GetCreditorFinancialAccounts())
                {
                    _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementPaymentMeansComment);
                    _Writer.WriteStartElement("cac", "PaymentMeans", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

                    if ((this._Descriptor.PaymentMeans != null) && this._Descriptor.PaymentMeans.TypeCode.HasValue)
                    {
                        _writePaymentMeansCode();
                        if (!isInvoice && dueDate.HasValue)
                        {
                            // the credit note schema has no DueDate, BT-9 belongs here
                            _Writer.WriteOptionalElementString("cbc", "PaymentDueDate", _formatDate(dueDate.Value, false, true));
                        }
                        _Writer.WriteOptionalElementString("cbc", "PaymentID", this._Descriptor.PaymentReference);

                        if (!String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.FinancialCard?.Id) || !String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.FinancialCard?.CardholderName))
                        {
                            _Writer.WriteStartElement("cac", "CardAccount", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);
                            _Writer.WriteOptionalElementString("cbc", "PrimaryAccountNumberID", this._Descriptor.PaymentMeans.FinancialCard.Id);
                            _Writer.WriteOptionalElementString("cbc", "NetworkID", "NA"); // mandatory in the schema, EN 16931 has no such term
                            _Writer.WriteOptionalElementString("cbc", "HolderName", this._Descriptor.PaymentMeans.FinancialCard.CardholderName);
                            _Writer.WriteEndElement(); //!CardAccount
                        }
                    }

                    // PayeeFinancialAccount
                    _Writer.WriteStartElement("cac", "PayeeFinancialAccount");
                    _Writer.WriteOptionalElementString("cbc", "ID", String.IsNullOrWhiteSpace(account.IBAN) ? account.ID : account.IBAN); // BT-84, BT-91
                    _Writer.WriteOptionalElementString("cbc", "Name", account.Name);

                    if (!string.IsNullOrWhiteSpace(account.BIC))
                    {
                        _Writer.WriteStartElement("cac", "FinancialInstitutionBranch");
                        _Writer.WriteOptionalElementString("cbc", "ID", account.BIC);

                        //[UBL - CR - 664] - A UBL invoice should not include the FinancialInstitutionBranch FinancialInstitution
                        //_Writer.WriteStartElement("cac", "FinancialInstitution");
                        //_Writer.WriteOptionalElementString("cbc", "Name", account.BankName);

                        //_Writer.WriteEndElement(); // !FinancialInstitution
                        _Writer.WriteEndElement(); // !FinancialInstitutionBranch
                    }

                    _Writer.WriteEndElement(); // !PayeeFinancialAccount

                    _Writer.WriteEndElement(); // !PaymentMeans
                }

                //[BR - 67] - An Invoice shall contain maximum one Payment Mandate(BG - 19).
                foreach (BankAccount account in this._Descriptor.GetDebitorFinancialAccounts())
                {
                    _Writer.WriteStartElement("cac", "PaymentMeans", Profile.BasicWL | Profile.Basic | Profile.Comfort | Profile.Extended | Profile.XRechnung1 | Profile.XRechnung);

                    if ((this._Descriptor.PaymentMeans != null) && this._Descriptor.PaymentMeans.TypeCode.HasValue)
                    {
                        _writePaymentMeansCode();
                        if (!isInvoice && dueDate.HasValue)
                        {
                            // the credit note schema has no DueDate, BT-9 belongs here
                            _Writer.WriteOptionalElementString("cbc", "PaymentDueDate", _formatDate(dueDate.Value, false, true));
                        }
                        _Writer.WriteOptionalElementString("cbc", "PaymentID", this._Descriptor.PaymentReference);
                    }

                    _Writer.WriteStartElement("cac", "PaymentMandate");

                    //PEPPOL-EN16931-R061: Mandate reference MUST be provided for direct debit.
                    _Writer.WriteOptionalElementString("cbc", "ID", this._Descriptor.PaymentMeans?.SEPAMandateReference);

                    _Writer.WriteStartElement("cac", "PayerFinancialAccount");

                    _Writer.WriteOptionalElementString("cbc", "ID", String.IsNullOrWhiteSpace(account.IBAN) ? account.ID : account.IBAN); // BT-84, BT-91

                    //[UBL-CR-440]-A UBL invoice should not include the PaymentMeans PaymentMandate PayerFinancialAccount Name
                    //_Writer.WriteOptionalElementString("cbc", "Name", account.Name);

                    //[UBL-CR-446]-A UBL invoice should not include the PaymentMeans PaymentMandate PayerFinancialAccount FinancialInstitutionBranch
                    //_Writer.WriteStartElement("cac", "FinancialInstitutionBranch");
                    //_Writer.WriteOptionalElementString("cbc", "ID", account.BIC);

                    //[UBL - CR - 664] - A UBL invoice should not include the FinancialInstitutionBranch FinancialInstitution
                    //_Writer.WriteStartElement("cac", "FinancialInstitution");
                    //_Writer.WriteOptionalElementString("cbc", "Name", account.BankName);

                    //_Writer.WriteEndElement(); // !FinancialInstitution
                    //_Writer.WriteEndElement(); // !FinancialInstitutionBranch

                    _Writer.WriteEndElement(); // !PayerFinancialAccount
                    _Writer.WriteEndElement(); // !PaymentMandate

                    _Writer.WriteEndElement(); // !PaymentMeans
                }
            }

            // PaymentTerms (optional)
            if (this._Descriptor.GetTradePaymentTerms().Any(x => !string.IsNullOrWhiteSpace(x.Description) || (_GetStructuredPaymentTerm(x) != null)))
            {
                _Writer.WriteStartElement("cac", "PaymentTerms");
                _Writer.WriteStartElement("cbc", "Note");

                foreach (PaymentTerms paymentTerms in this._Descriptor.GetTradePaymentTerms())
                {
                    if (!string.IsNullOrEmpty(paymentTerms.Description))
                    {
                        _Writer.WriteRawString(Environment.NewLine);
                        _Writer.WriteRawIndention();
                        _Writer.WriteValue(paymentTerms.Description);
                    }

                    string structuredTerm = _GetStructuredPaymentTerm(paymentTerms);
                    if (structuredTerm != null)
                    {
                        _Writer.WriteRawString(Environment.NewLine);
                        _Writer.WriteRawIndention();
                        _Writer.WriteValue(structuredTerm);
                    }
                }

                _Writer.WriteRawString(Environment.NewLine);
                _Writer.WriteEndElement(); // !Note()
                _Writer.WriteEndElement(); // !PaymentTerms
            }

            foreach (ThirdPartyPayment payment in isInvoice ? descriptor.ThirdPartyPayments : new List<ThirdPartyPayment>()) // the credit note schema has no PrepaidPayment
            {
                _Writer.WriteStartElement("cac", "PrepaidPayment"); // BG-DEX-09
                _Writer.WriteOptionalElementString("cbc", "ID", payment.Type);
                _writeOptionalAmount(_Writer, "cbc", "PaidAmount", payment.Amount, forceCurrency: true);
                _Writer.WriteOptionalElementString("cbc", "InstructionID", payment.Description);
                _Writer.WriteEndElement(); // !PrepaidPayment
            }

            #region AllowanceCharge
            foreach (TradeAllowance allowance in descriptor.GetTradeAllowances())
            {
                _WriteDocumentLevelAllowanceCharges(_Writer, allowance);
            } // !foreach(allowance)

            foreach (TradeCharge charge in descriptor.GetTradeCharges())
            {
                _WriteDocumentLevelAllowanceCharges(_Writer, charge);
            } // !foreach(charge)            

            // UBL has no group for logistics service charges. Without them the sum of charges is wrong (BR-CO-12).
            foreach (TradeCharge charge in descriptor._GetLogisticsServiceChargesAsTradeCharges())
            {
                _WriteDocumentLevelAllowanceCharges(_Writer, charge);
            }
            #endregion

            // Tax Total
            if (this._Descriptor.AnyApplicableTradeTaxes() && (this._Descriptor.TaxTotalAmount != null))
            {
                _Writer.WriteStartElement("cac", "TaxTotal");
                _writeOptionalAmount(_Writer, "cbc", "TaxAmount", this._Descriptor.TaxTotalAmount, forceCurrency: true);

                foreach (Tax tax in this._Descriptor.GetApplicableTradeTaxes())
                {
                    _WriteComment(_Writer, options, InvoiceCommentConstants.ApplicableTradeTaxComment);
                    _Writer.WriteStartElement("cac", "TaxSubtotal");
                    _writeOptionalAmount(_Writer, "cbc", "TaxableAmount", tax.BasisAmount, forceCurrency: true);
                    _writeOptionalAmount(_Writer, "cbc", "TaxAmount", tax.TaxAmount, forceCurrency: true);

                    _Writer.WriteStartElement("cac", "TaxCategory");
                    _Writer.WriteOptionalElementString("cbc", "ID", tax.CategoryCode.ToString());

                    _Writer.WriteOptionalElementString("cbc", "Percent", _formatDecimal(tax.Percent)); // BR-DE-14: also for category O

                    if (_AllowsTaxExemptionReason(tax.CategoryCode))
                    {
                        if (tax.ExemptionReasonCode.HasValue)
                        {
                            _Writer.WriteOptionalElementString("cbc", "TaxExemptionReasonCode", tax.ExemptionReasonCode.Value.EnumToString());
                        }
                        _Writer.WriteOptionalElementString("cbc", "TaxExemptionReason", tax.ExemptionReason);
                    }
                    _Writer.WriteStartElement("cac", "TaxScheme");
                    _Writer.WriteOptionalElementString("cbc", "ID", tax.TypeCode.EnumToString());
                    _Writer.WriteEndElement(); // !TaxScheme

                    _Writer.WriteEndElement(); // !TaxCategory
                    _Writer.WriteEndElement(); // !TaxSubtotal
                }

                _Writer.WriteEndElement(); // !TaxTotal
            }

            if (writeAccountingCurrency)
            {
                // BT-111 uses a separate TaxTotal group without TaxSubtotal elements.
                // BR-CO-14: Der Buchungswährungsbetrag darf nicht gegen die BT-110-Aufschlüsselung geprüft werden.
                _Writer.WriteStartElement("cac", "TaxTotal");
                _Writer.WriteStartElement("cbc", "TaxAmount");
                _Writer.WriteAttributeString("currencyID", this._Descriptor.TaxCurrency.Value.EnumToString());
                _Writer.WriteValue(_formatDecimal(this._Descriptor.TaxTotalAmountInAccountingCurrency.Value));
                _Writer.WriteEndElement(); // !TaxAmount
                _Writer.WriteEndElement(); // !TaxTotal
            }

            _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementHeaderMonetarySummationComment);
            _Writer.WriteStartElement("cac", "LegalMonetaryTotal");
            _writeOptionalAmount(_Writer, "cbc", "LineExtensionAmount", this._Descriptor.LineTotalAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "TaxExclusiveAmount", this._Descriptor.TaxBasisAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "TaxInclusiveAmount", this._Descriptor.GrandTotalAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "AllowanceTotalAmount", this._Descriptor.AllowanceTotalAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "ChargeTotalAmount", this._Descriptor.ChargeTotalAmount, forceCurrency: true);
            //_writeOptionalAmount(_Writer, "cbc", "TaxAmount", this._Descriptor.TaxTotalAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "PrepaidAmount", this._Descriptor.TotalPrepaidAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "PayableRoundingAmount", this._Descriptor.RoundingAmount, forceCurrency: true);
            _writeOptionalAmount(_Writer, "cbc", "PayableAmount", this._Descriptor.DuePayableAmount, forceCurrency: true);            
            _Writer.WriteEndElement(); //!LegalMonetaryTotal            

            _LinesByParentLineID = this._Descriptor.GetTradeLineItems()
                .Where(_IsSubLine)
                .ToLookup(t => t.AssociatedDocument.ParentLineID);
            _WrittenLines = new HashSet<TradeLineItem>();
            foreach (TradeLineItem tradeLineItem in this._Descriptor.GetTradeLineItems())
            {
                //Skip items with parent line id because these are written recursively in the _WriteTradeLineItem method
                if (!_IsSubLine(tradeLineItem))
                {
                    _WriteComment(_Writer, options, InvoiceCommentConstants.IncludedSupplyChainTradeLineItemComment);
                    _WriteTradeLineItem(tradeLineItem, isInvoice, options);
                }
            }


            if (_WrittenLines.Count < new HashSet<TradeLineItem>(this._Descriptor.GetTradeLineItems()).Count)
            {
                throw new UnsupportedException("The ParentLineID of some invoice lines leads back to the line itself.");
            }

            _Writer.WriteEndDocument(); //Invoice
            _Writer.Flush();

            stream.Seek(streamPosition, SeekOrigin.Begin);

        }


        private void _WriteDocumentLevelAllowanceCharges(ProfileAwareXmlTextWriter writer, AbstractTradeAllowanceCharge tradeAllowanceCharge)
        {
            if (tradeAllowanceCharge == null)
            {
                return;
            }

            _Writer.WriteStartElement("cac", "AllowanceCharge");

            _Writer.WriteOptionalElementString("cbc", "ChargeIndicator", tradeAllowanceCharge.ChargeIndicator ? "true" : "false");

            if ((tradeAllowanceCharge is TradeAllowance allowance) && (allowance.ReasonCode != null))
            {
                _Writer.WriteStartElement("cbc", "AllowanceChargeReasonCode"); // BT-97                
                string s = EnumExtensions.EnumToString<AllowanceReasonCodes>(allowance.ReasonCode);
                _Writer.WriteValue(EnumExtensions.EnumToString<AllowanceReasonCodes>(allowance.ReasonCode));
                _Writer.WriteEndElement();
            }
            else if ((tradeAllowanceCharge is TradeCharge charge) && (charge.ReasonCode != null))
            {
                _Writer.WriteStartElement("cbc", "AllowanceChargeReasonCode"); // BT-104
                _Writer.WriteValue(EnumExtensions.EnumToString<ChargeReasonCodes>(charge.ReasonCode));
                _Writer.WriteEndElement();
            }

            if (!string.IsNullOrWhiteSpace(tradeAllowanceCharge.Reason))
            {
                _Writer.WriteStartElement("cbc", "AllowanceChargeReason"); // BT-97 / BT-104
                _Writer.WriteValue(tradeAllowanceCharge.Reason);
                _Writer.WriteEndElement();
            }

            if (tradeAllowanceCharge.ChargePercentage.HasValue && tradeAllowanceCharge.BasisAmount != null)
            {
                _Writer.WriteStartElement("cbc", "MultiplierFactorNumeric");
                _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ChargePercentage.Value, 2));
                _Writer.WriteEndElement();
            }

            _Writer.WriteStartElement("cbc", "Amount"); // BT-92 / BT-99
            _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.ActualAmount));
            _Writer.WriteEndElement();

            if (tradeAllowanceCharge.BasisAmount != null)
            {
                _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-93 / BT-100
                _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
                _Writer.WriteValue(_formatDecimal(tradeAllowanceCharge.BasisAmount));
                _Writer.WriteEndElement();
            }

            if (tradeAllowanceCharge.Tax == null)
            {
                _Writer.WriteEndElement(); // !AllowanceCharge()
                return;
            }

            _Writer.WriteStartElement("cac", "TaxCategory");
            _Writer.WriteOptionalElementString("cbc", "ID", tradeAllowanceCharge.Tax.CategoryCode.ToString());
            if (tradeAllowanceCharge.Tax.CategoryCode != TaxCategoryCodes.O) // BR-O-06, BR-O-07
            {
                _Writer.WriteOptionalElementString("cbc", "Percent", _formatDecimal(tradeAllowanceCharge.Tax.Percent));
            }
            _Writer.WriteStartElement("cac", "TaxScheme");
            _Writer.WriteOptionalElementString("cbc", "ID", tradeAllowanceCharge.Tax.TypeCode.EnumToString());
            _Writer.WriteEndElement(); // cac:TaxScheme
            _Writer.WriteEndElement(); // cac:TaxCategory

            _Writer.WriteEndElement(); // !AllowanceCharge()            
        } // !_WriteDocumentLevelAllowanceCharges()


        /// <summary>
        /// A line whose parent is not in the invoice is a line of its own, otherwise it would be missing.
        /// </summary>
        private bool _IsSubLine(TradeLineItem tradeLineItem)
        {
            return !String.IsNullOrEmpty(tradeLineItem.AssociatedDocument?.ParentLineID) && _LineIDs.Contains(tradeLineItem.AssociatedDocument.ParentLineID);
        } // !_IsSubLine()


        private void _WriteTradeLineItem(TradeLineItem tradeLineItem, bool isInvoice = true, InvoiceFormatOptions options = null, int depth = 0)
        {
            if (!_WrittenLines.Add(tradeLineItem))
            {
                return; // the line is its own ancestor or its line id is used twice
            }

            if (depth > MAX_LINE_DEPTH)
            {
                throw new UnsupportedException($"Invoice lines are nested more than {MAX_LINE_DEPTH} levels deep.");
            }

            if (!_IsSubLine(tradeLineItem))
            {
                if (isInvoice)
                {
                    _Writer.WriteStartElement("cac", "InvoiceLine");
                }
                else
                {
                    _Writer.WriteStartElement("cac", "CreditNoteLine");
                }
            }
            else
            {
                if (isInvoice)
                {
                    _Writer.WriteStartElement("cac", "SubInvoiceLine");
                }
                else
                {
                    _Writer.WriteStartElement("cac", "SubCreditNoteLine");
                }
            }
            _Writer.WriteOptionalElementString("cbc", "ID", tradeLineItem.AssociatedDocument.LineID);

            if (tradeLineItem.AssociatedDocument?.Notes?.Count > 0)
            {
                // BT-127
                _Writer.WriteOptionalElementString("cbc", "Note", String.Join(Environment.NewLine, tradeLineItem.AssociatedDocument.Notes.Select(n => n.Content)));
            }

            // A line below another line can be a mere sum without quantity and price.
            bool isSum = _IsSubLine(tradeLineItem) && (tradeLineItem.BilledQuantity == 0) && !tradeLineItem.UnitCode.HasValue && (tradeLineItem.NetUnitPrice == 0);
            if (!isSum)
            {
                _Writer.WriteStartElement("cbc", isInvoice ? "InvoicedQuantity" : "CreditedQuantity");
                _Writer.WriteAttributeString("unitCode", tradeLineItem.UnitCode.EnumToString());
                _Writer.WriteValue(_formatDecimalKeepingPrecision(tradeLineItem.BilledQuantity, 4));
                _Writer.WriteEndElement(); // !InvoicedQuantity || CreditedQuantity
            }

            _WriteComment(_Writer, options, InvoiceCommentConstants.SpecifiedTradeSettlementLineMonetarySummationComment);
            decimal lineTotalAmount = 0m;
            if (tradeLineItem.LineTotalAmount.HasValue)
            {
                lineTotalAmount = tradeLineItem.LineTotalAmount.Value;
            }
            else
            {
                lineTotalAmount = tradeLineItem.NetUnitPrice * tradeLineItem.BilledQuantity;
                if (tradeLineItem.NetQuantity.HasValue && (tradeLineItem.NetQuantity.Value != 0))
                {
                    lineTotalAmount /= tradeLineItem.NetQuantity.Value;
                }
            }
            _Writer.WriteStartElement("cbc", "LineExtensionAmount");
            _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatDecimal(lineTotalAmount));
            _Writer.WriteEndElement(); // cbc:LineExtensionAmount

            _Writer.WriteOptionalElementString("cbc", "AccountingCost", tradeLineItem.ReceivableSpecifiedTradeAccountingAccounts?
                .FirstOrDefault(a => !String.IsNullOrWhiteSpace(a.TradeAccountID))?.TradeAccountID); // BT-133, cardinality 0..1

            if (tradeLineItem.BillingPeriodStart.HasValue || tradeLineItem.BillingPeriodEnd.HasValue)
            {
                _Writer.WriteStartElement("cac", "InvoicePeriod");

                if (tradeLineItem.BillingPeriodStart.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "StartDate", _formatDate(tradeLineItem.BillingPeriodStart.Value, false, true));
                }

                if (tradeLineItem.BillingPeriodEnd.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "EndDate", _formatDate(tradeLineItem.BillingPeriodEnd.Value, false, true));
                }

                _Writer.WriteEndElement(); // !InvoicePeriod
            }

            if (!String.IsNullOrWhiteSpace(tradeLineItem.BuyerOrderReferencedDocument?.LineID))
            {
                _Writer.WriteStartElement("cac", "OrderLineReference");
                _Writer.WriteOptionalElementString("cbc", "LineID", tradeLineItem.BuyerOrderReferencedDocument.LineID); // BT-132
                _Writer.WriteEndElement(); // !OrderLineReference
            }

            if (tradeLineItem.AdditionalReferencedDocuments.Count > 0)
            {
                // PEPPOL-EN16931-R101: a line can only refer to an invoiced object (BT-128)
                foreach (AdditionalReferencedDocument document in tradeLineItem.AdditionalReferencedDocuments
                             .Where(d => (d.TypeCode == AdditionalReferencedDocumentTypeCode.InvoiceDataSheet) && !String.IsNullOrWhiteSpace(d.ID)))
                {
                    _Writer.WriteStartElement("cac", "DocumentReference");
                    _Writer.WriteStartElement("cbc", "ID"); // BT-18, BT-22

                    if (document.ReferenceTypeCode.HasValue)
                    {
                        _Writer.WriteAttributeString("schemeID", document.ReferenceTypeCode.Value.EnumToString()); // BT-18-1
                    }

                    _Writer.WriteValue(document.ID);
                    _Writer.WriteEndElement(); // !cbc:ID
                    if (document.TypeCode.HasValue)
                    {
                        _Writer.WriteOptionalElementString("cbc", "DocumentTypeCode", EnumExtensions.EnumToString<AdditionalReferencedDocumentTypeCode>(document.TypeCode.Value));
                    }
                    _Writer.WriteOptionalElementString("cbc", "DocumentDescription", document.Name); // BT-123

                    _Writer.WriteEndElement(); // !DocumentReference
                }
            }

            foreach (var specifiedTradeAllowanceCharge in tradeLineItem.GetSpecifiedTradeAllowances())
            {
                _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeAllowanceCharge);
            }

            foreach (var specifiedTradeAllowanceCharge in tradeLineItem.GetSpecifiedTradeCharges())
            {
                _WriteItemLevelSpecifiedTradeAllowanceCharge(specifiedTradeAllowanceCharge);
            }

            _Writer.WriteStartElement("cac", "Item");

            _Writer.WriteOptionalElementString("cbc", "Description", tradeLineItem.Description);
            // BR-25: a name is mandatory, comment lines often have none
            bool isCommentItem = (tradeLineItem.AssociatedDocument.Notes?.Count > 0) && (tradeLineItem.BilledQuantity == 0) && String.IsNullOrWhiteSpace(tradeLineItem.Description);
            _Writer.WriteOptionalElementString("cbc", "Name", isCommentItem && String.IsNullOrWhiteSpace(tradeLineItem.Name) ? "TEXT" : tradeLineItem.Name);

            if (!string.IsNullOrWhiteSpace(tradeLineItem.BuyerAssignedID))
            {
                _Writer.WriteStartElement("cac", "BuyersItemIdentification");
                _Writer.WriteOptionalElementString("cbc", "ID", tradeLineItem.BuyerAssignedID);
                _Writer.WriteEndElement(); //!BuyersItemIdentification
            }

            if (!string.IsNullOrWhiteSpace(tradeLineItem.SellerAssignedID))
            {
                _Writer.WriteStartElement("cac", "SellersItemIdentification");
                _Writer.WriteOptionalElementString("cbc", "ID", tradeLineItem.SellerAssignedID);
                _Writer.WriteEndElement(); //!SellersItemIdentification
            }

            if (!string.IsNullOrWhiteSpace(tradeLineItem.GlobalID?.ID) && tradeLineItem.GlobalID.SchemeID.HasValue) // BR-64: not without scheme
            {
                _Writer.WriteStartElement("cac", "StandardItemIdentification");
                _writeId(tradeLineItem.GlobalID); // BT-157
                _Writer.WriteEndElement(); //!StandardItemIdentification
            }

            if (tradeLineItem.OriginTradeCountry.HasValue)
            {
                _Writer.WriteStartElement("cac", "OriginCountry");
                _Writer.WriteOptionalElementString("cbc", "IdentificationCode", tradeLineItem.OriginTradeCountry.Value.EnumToString()); // BT-159
                _Writer.WriteEndElement(); //!OriginCountry
            }

            _writeIncludedReferencedProducts(_Writer, tradeLineItem.IncludedReferencedProducts);
            _WriteCommodityClassification(_Writer, tradeLineItem.GetDesignatedProductClassifications());

            //[UBL-SR-48] - Invoice lines shall have one and only one classified tax category.
            _Writer.WriteStartElement("cac", "ClassifiedTaxCategory");
            Tax commentTax = _GetTaxOfCommentLine(this._Descriptor, tradeLineItem);
            TaxTypes? taxType = (commentTax != null) ? commentTax.TypeCode : tradeLineItem.TaxType;
            TaxCategoryCodes? taxCategoryCode = (commentTax != null) ? commentTax.CategoryCode : tradeLineItem.TaxCategoryCode;
            _Writer.WriteOptionalElementString("cbc", "ID", taxCategoryCode.EnumToString());
            if (taxCategoryCode != TaxCategoryCodes.O) // BR-O-05
            {
                _Writer.WriteOptionalElementString("cbc", "Percent", _formatDecimal((commentTax != null) ? commentTax.Percent : tradeLineItem.TaxPercent));
            }

            _Writer.WriteStartElement("cac", "TaxScheme");
            _Writer.WriteOptionalElementString("cbc", "ID", taxType.EnumToString());
            _Writer.WriteEndElement();// !TaxScheme

            _Writer.WriteEndElement();// !ClassifiedTaxCategory

            _writeApplicableProductCharacteristics(_Writer, tradeLineItem.ApplicableProductCharacteristics);

            _Writer.WriteEndElement(); //!Item

            if (!isSum)
            {
                _Writer.WriteStartElement("cac", "Price");  // BG-29

                _WriteComment(_Writer, options, InvoiceCommentConstants.NetPriceProductTradePriceComment);
                _Writer.WriteStartElement("cbc", "PriceAmount");
                _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
                // UBL-DT-01 explicitly excempts the price amount from the 2 decimal rule for amount elements,
                // thus allowing for 4 decimal places (needed for e.g. fuel prices)
                _Writer.WriteValue(_Options.ExactUnitPrices ? _formatDecimalKeepingPrecision(tradeLineItem.NetUnitPrice, 4) : _formatDecimal(tradeLineItem.NetUnitPrice, 4));
                _Writer.WriteEndElement();

                if (tradeLineItem.NetQuantity.HasValue)
                {
                    _Writer.WriteStartElement("cbc", "BaseQuantity"); // BT-149
                    _Writer.WriteAttributeString("unitCode", tradeLineItem.UnitCode.EnumToString()); // BT-150
                    _Writer.WriteValue(_formatDecimalKeepingPrecision(tradeLineItem.NetQuantity.Value, 2));
                    _Writer.WriteEndElement();
                }

                IList<AbstractTradeAllowanceCharge> charges = tradeLineItem.GetTradeAllowanceCharges();
                if (charges.Count > 0) // only one charge possible in UBL
                {
                    if (charges[0] is AbstractTradeAllowanceCharge tradeAllowanceCharge)
                    {
                        _Writer.WriteStartElement("cac", "AllowanceCharge");

                        if (tradeAllowanceCharge is TradeAllowance)
                        {
                            _Writer.WriteOptionalElementString("cbc", "ChargeIndicator", "false");
                        }
                        else
                        {
                            _Writer.WriteOptionalElementString("cbc", "ChargeIndicator", "true");
                        }

                        _Writer.WriteStartElement("cbc", "Amount"); // BT-147
                        _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
                        _Writer.WriteValue(_formatPricePart(tradeAllowanceCharge.ActualAmount));
                        _Writer.WriteEndElement();

                        if (tradeAllowanceCharge.BasisAmount != null) // BT-148 is optional
                        {
                            _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-148
                            _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
                            _Writer.WriteValue(_formatPricePart(tradeAllowanceCharge.BasisAmount.Value));
                            _Writer.WriteEndElement();
                        }

                        _Writer.WriteEndElement(); // !AllowanceCharge()
                    }
                }

                _Writer.WriteEndElement(); //!Price
            }

            // TODO Add Tax Information for the tradeline item

            //Write sub invoice lines recursively
            if (!String.IsNullOrEmpty(tradeLineItem.AssociatedDocument.LineID))
            {
                foreach (TradeLineItem subTradeLineItem in _LinesByParentLineID[tradeLineItem.AssociatedDocument.LineID])
                {
                    _WriteTradeLineItem(subTradeLineItem, isInvoice, options, depth + 1);
                }
            }

            _Writer.WriteEndElement(); //!InvoiceLine
        }

        private void _WriteItemLevelSpecifiedTradeAllowanceCharge(AbstractTradeAllowanceCharge specifiedTradeAllowanceCharge)
        {
            _Writer.WriteStartElement("cac", "AllowanceCharge");
            _Writer.WriteOptionalElementString("cbc", "ChargeIndicator",
                specifiedTradeAllowanceCharge.ChargeIndicator ? "true" : "false"); // BG-28-0
            switch (specifiedTradeAllowanceCharge)
            {
                case TradeAllowance allowance when allowance.ReasonCode != null:
                    _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReasonCode", allowance.ReasonCode.EnumToString()); // BT-140
                    break;
                case TradeCharge charge when charge.ReasonCode != null:
                    _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReasonCode", charge.ReasonCode.EnumToString()); // BT-145
                    break;
            }

            _Writer.WriteOptionalElementString("cbc", "AllowanceChargeReason",
                specifiedTradeAllowanceCharge.Reason); // BT-139, BT-144

            // PEPPOL-EN16931-R041: a percentage needs a base amount
            if (specifiedTradeAllowanceCharge.ChargePercentage.HasValue && specifiedTradeAllowanceCharge.BasisAmount.HasValue)
            {
                _Writer.WriteOptionalElementString("cbc", "MultiplierFactorNumeric",
                    _formatDecimal(specifiedTradeAllowanceCharge.ChargePercentage));
            }

            _Writer.WriteStartElement("cbc", "Amount");
            _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
            _Writer.WriteValue(_formatDecimal(specifiedTradeAllowanceCharge.ActualAmount));
            _Writer.WriteEndElement(); // !Amount
            if (specifiedTradeAllowanceCharge.BasisAmount.HasValue)
            {
                _Writer.WriteStartElement("cbc", "BaseAmount"); // BT-137, BT-142
                _Writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
                _Writer.WriteValue(_formatDecimal(specifiedTradeAllowanceCharge.BasisAmount));
                _Writer.WriteEndElement(); // !BaseAmount
            }

            _Writer.WriteEndElement(); // !AllowanceCharge
        }


        private void _WriteCommodityClassification(ProfileAwareXmlTextWriter writer, List<DesignatedProductClassification> designatedProductClassifications)
        {
            if ((designatedProductClassifications == null) || (designatedProductClassifications.Count == 0))
            {
                return;
            }

            foreach (DesignatedProductClassification classification in designatedProductClassifications)
            {
                if (classification.ListID == null)
                {
                    continue;
                }

                // the schema allows one code per group
                writer.WriteStartElement("cac", "CommodityClassification");
                writer.WriteStartElement("cbc", "ItemClassificationCode"); // BT-158
                _Writer.WriteAttributeString("listID", classification.ListID.EnumToString()); // BT-158-1

                if (!String.IsNullOrWhiteSpace(classification.ListVersionID))
                {
                    _Writer.WriteAttributeString("listVersionID", classification.ListVersionID); // BT-158-2
                }

                // no name attribute in Peppol Billing!
                writer.WriteValue(classification.ClassCode, profile: ALL_PROFILES);

                writer.WriteEndElement(); // !ItemClassificationCode
                writer.WriteEndElement(); // !CommodityClassification
            }
        } // !_WriteCommodityClassification()


        private void _writeOptionalParty(ProfileAwareXmlTextWriter writer, PartyTypes partyType, Party party, Contact contact = null, ElectronicAddress ElectronicAddress = null, List<TaxRegistration> taxRegistrations = null)
        {
            // filter according to https://github.com/stephanstapel/ZUGFeRD-csharp/pull/221
            switch (partyType)
            {
                case PartyTypes.Unknown:
                    return;
                case PartyTypes.SellerTradeParty:
                    break;
                case PartyTypes.BuyerTradeParty:
                    break;
                case PartyTypes.SellerTaxRepresentativeTradeParty:
                    break;
                case PartyTypes.ShipFromTradeParty:
                    return;
                case PartyTypes.ShipToTradeParty: // ship to trade party/ cac:Delivery has very minimized information, thus generic _writeOptionalParty() cannot be used
                    return;
                default:
                    return;
            }

            if (party != null)
            {
                switch (partyType)
                {
                    case PartyTypes.SellerTradeParty:
                        writer.WriteStartElement("cac", "AccountingSupplierParty", this._Descriptor.Profile);
                        break;
                    case PartyTypes.BuyerTradeParty:
                        writer.WriteStartElement("cac", "AccountingCustomerParty", this._Descriptor.Profile);
                        break;
                    case PartyTypes.SellerTaxRepresentativeTradeParty:
                        writer.WriteStartElement("cac", "TaxRepresentativeParty", this._Descriptor.Profile);
                        break;
                        //case PartyTypes.ShipToTradeParty:
                        //    writer.WriteStartElement("ram", "ShipToTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.UltimateShipToTradeParty:
                        //    writer.WriteStartElement("ram", "UltimateShipToTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.ShipFromTradeParty:
                        //    writer.WriteStartElement("ram", "ShipFromTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.InvoiceeTradeParty:
                        //    writer.WriteStartElement("ram", "InvoiceeTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.PayeeTradeParty:
                        //    writer.WriteStartElement("ram", "PayeeTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.PayerTradeParty:
                        //    writer.WriteStartElement("ram", "PayerTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.SalesAgentTradeParty:
                        //    writer.WriteStartElement("ram", "SalesAgentTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.BuyerTaxRepresentativeTradeParty:
                        //    writer.WriteStartElement("ram", "BuyerTaxRepresentativeTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.ProductEndUserTradeParty:
                        //    writer.WriteStartElement("ram", "ProductEndUserTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.BuyerAgentTradeParty:
                        //    writer.WriteStartElement("ram", "BuyerAgentTradeParty", this._Descriptor.Profile);
                        //    break;
                        //case PartyTypes.InvoicerTradeParty:
                        //    writer.WriteStartElement("ram", "InvoicerTradeParty", this._Descriptor.Profile);
                        //    break;
                }

                // TaxRepresentativeParty is already of type PartyType in UBL, no nested cac:Party needed
                if (partyType != PartyTypes.SellerTaxRepresentativeTradeParty)
                    writer.WriteStartElement("cac", "Party", this._Descriptor.Profile);

                if (!String.IsNullOrWhiteSpace(ElectronicAddress?.Address))
                {
                    writer.WriteStartElement("cbc", "EndpointID");
                    writer.WriteAttributeString("schemeID", ElectronicAddress.ElectronicAddressSchemeID.EnumToString());
                    writer.WriteValue(ElectronicAddress.Address);
                    writer.WriteEndElement();
                }

                if (partyType == PartyTypes.SellerTradeParty)
                {
                    // This is the identification of the seller, not the buyer
                    if (!string.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans?.SEPACreditorIdentifier))
                    {
                        writer.WriteStartElement("cac", "PartyIdentification");
                        writer.WriteStartElement("cbc", "ID"); // BT-90
                        writer.WriteAttributeString("schemeID", "SEPA");
                        writer.WriteValue(this._Descriptor.PaymentMeans.SEPACreditorIdentifier);
                        writer.WriteEndElement();//!ID
                        writer.WriteEndElement();//!PartyIdentification
                    }
                    // no 'else' because the cardinality is 0..n
                    if ((party.ID != null) && (!String.IsNullOrWhiteSpace(party.ID.ID)))
                    {
                        writer.WriteStartElement("cac", "PartyIdentification");
                        writer.WriteStartElement("cbc", "ID"); // BT-29
                        // 'SchemeID' is optional
                        if (party.ID.SchemeID.HasValue)
                        {
                            writer.WriteAttributeString("schemeID", party.ID.SchemeID.Value.EnumToString());
                        }
                        writer.WriteValue(party.ID.ID);
                        writer.WriteEndElement();//!ID
                        writer.WriteEndElement();//!PartyIdentification
                    }
                    if ((_Options.StrictProfiles || this._Descriptor._UblDocument.HasValue) && !String.IsNullOrWhiteSpace(party.GlobalID?.ID))
                    {
                        // Only as an option or if it comes from a UBL file, TestPartyIdentificationShouldExistOneTime() has none for the seller.
                        writer.WriteStartElement("cac", "PartyIdentification");
                        _writeId(party.GlobalID); // BT-29
                        writer.WriteEndElement();//!PartyIdentification
                    }
                }
                else if (partyType == PartyTypes.BuyerTradeParty)
                {
                    if ((party.GlobalID != null) && (!String.IsNullOrWhiteSpace(party.GlobalID.ID)))
                    {
                        writer.WriteStartElement("cac", "PartyIdentification");
                        writer.WriteStartElement("cbc", "ID");

                        if (party.GlobalID.SchemeID.HasValue)
                        {
                            writer.WriteAttributeString("schemeID", party.GlobalID.SchemeID.Value.EnumToString());
                        }
                        writer.WriteValue(party.GlobalID.ID);
                        writer.WriteEndElement();//!ID
                        writer.WriteEndElement();//!PartyIdentification
                    }
                    else if ((party.ID != null) && (!String.IsNullOrWhiteSpace(party.ID.ID)))
                    {
                        writer.WriteStartElement("cac", "PartyIdentification");
                        writer.WriteStartElement("cbc", "ID");

                        if (party.ID.SchemeID.HasValue)
                        {
                            writer.WriteAttributeString("schemeID", party.ID.SchemeID.Value.EnumToString());
                        }

                        writer.WriteValue(party.ID.ID);
                        writer.WriteEndElement();//!ID
                        writer.WriteEndElement();//!PartyIdentification
                    }
                }

                if (partyType == PartyTypes.SellerTaxRepresentativeTradeParty)
                {
                    writer.WriteStartElement("cac", "PartyName");
                    writer.WriteOptionalElementString("cbc", "Name", party.Name); // BT-62, BR-18
                    writer.WriteEndElement();//!PartyName
                }
                else if (!string.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization?.TradingBusinessName))
                {
                    writer.WriteStartElement("cac", "PartyName");
                    writer.WriteStartElement("cbc", "Name");
                    writer.WriteValue(party.SpecifiedLegalOrganization.TradingBusinessName);
                    writer.WriteEndElement();//!Name
                    writer.WriteEndElement();//!PartyName
                }

                writer.WriteStartElement("cac", "PostalAddress");
                _Writer.WriteOptionalElementString("cbc", "StreetName", party.Street);
                _Writer.WriteOptionalElementString("cbc", "AdditionalStreetName", party.Street2);
                _Writer.WriteOptionalElementString("cbc", "CityName", party.City);
                _Writer.WriteOptionalElementString("cbc", "PostalZone", party.Postcode);
                _Writer.WriteOptionalElementString("cbc", "CountrySubentity", party.CountrySubdivisionName);
                _writeAddressLine(party.AddressLine3);

                writer.WriteStartElement("cac", "Country");
                if (party.Country.HasValue)
                {
                    _Writer.WriteOptionalElementString("cbc", "IdentificationCode", party.Country.Value.EnumToString());
                }
                writer.WriteEndElement(); //!Country

                writer.WriteEndElement(); //!PostalTradeAddress


                if (taxRegistrations != null)
                {
                    foreach (var tax in taxRegistrations.Where(t => !String.IsNullOrWhiteSpace(t.No)))
                    {
                        if ((partyType == PartyTypes.SellerTaxRepresentativeTradeParty) && (tax.SchemeID != TaxRegistrationSchemeID.VA))
                        {
                            continue; // BT-63 is a VAT identifier
                        }

                        _Writer.WriteStartElement("cac", "PartyTaxScheme");
                        _Writer.WriteOptionalElementString("cbc", "CompanyID", tax.No);
                        _Writer.WriteStartElement("cac", "TaxScheme");
                        _Writer.WriteOptionalElementString("cbc", "ID", UBLTaxRegistrationSchemeIDMapper.Map(tax.SchemeID));
                        _Writer.WriteEndElement(); //!TaxScheme
                        _Writer.WriteEndElement(); //!PartyTaxScheme
                    }
                }
                
                if ((party.SpecifiedLegalOrganization != null) || !String.IsNullOrWhiteSpace(party.Description) || !String.IsNullOrWhiteSpace(party.Name))
                {
                    writer.WriteStartElement("cac", "PartyLegalEntity");

                    if ((party.SpecifiedLegalOrganization != null) || !String.IsNullOrWhiteSpace(party.Name))
                    {
                        writer.WriteOptionalElementString("cbc", "RegistrationName", party.Name);

                        if (party.SpecifiedLegalOrganization?.ID != null && !String.IsNullOrWhiteSpace(party.SpecifiedLegalOrganization.ID.ID))
                        {
                            //Party legal registration identifier (BT-30)
                            _Writer.WriteStartElement("cbc", "CompanyID");

                            if (party.SpecifiedLegalOrganization.ID.SchemeID.HasValue)
                            {
                                _Writer.WriteAttributeString("schemeID", party.SpecifiedLegalOrganization.ID.SchemeID.Value.EnumToString());
                            }
                            _Writer.WriteValue(party.SpecifiedLegalOrganization.ID.ID);
                            _Writer.WriteEndElement(); // !CompanyID
                        }
                    }

                    //Party additional legal information (BT-33)
                    _Writer.WriteOptionalElementString("cbc", "CompanyLegalForm", party.Description);

                    writer.WriteEndElement(); //!PartyLegalEntity
                }

                if (contact != null)
                {
                    writer.WriteStartElement("cac", "Contact");
                    writer.WriteOptionalElementString("cbc", "Name", String.IsNullOrWhiteSpace(contact.Name) ? contact.OrgUnit : contact.Name); // BT-41, person or department
                    writer.WriteOptionalElementString("cbc", "Telephone", contact.PhoneNo);
                    writer.WriteOptionalElementString("cbc", "ElectronicMail", contact.EmailAddress);
                    writer.WriteEndElement(); // !Contact
                }

                if (partyType != PartyTypes.SellerTaxRepresentativeTradeParty)
                    writer.WriteEndElement(); //!Party
                _Writer.WriteEndElement(); //!*TradeParty
            }
        } // !_writeOptionalParty()

        /// <summary>EN 16931 has a name, one identifier and a registration number for the payee (BG-10).</summary>
        private void _writePayee(Party payee)
        {
            // BR-17: a payee needs a name and is somebody else than the seller
            Party seller = this._Descriptor.Seller;
            if (String.IsNullOrWhiteSpace(payee?.Name) ||
                (payee.Name == seller?.SpecifiedLegalOrganization?.TradingBusinessName) || (payee.Name == seller?.Name))
            {
                return;
            }

            _Writer.WriteStartElement("cac", "PayeeParty");
            GlobalID id = String.IsNullOrWhiteSpace(payee.GlobalID?.ID) ? payee.ID : payee.GlobalID;
            if (!String.IsNullOrWhiteSpace(id?.ID) && (id.ID != seller?.ID?.ID) && (id.ID != seller?.GlobalID?.ID))
            {
                _Writer.WriteStartElement("cac", "PartyIdentification");
                _writeId(id); // BT-60
                _Writer.WriteEndElement(); // !PartyIdentification
            }
            _Writer.WriteStartElement("cac", "PartyName");
            _Writer.WriteOptionalElementString("cbc", "Name", payee.Name); // BT-59
            _Writer.WriteEndElement(); // !PartyName
            if (!String.IsNullOrWhiteSpace(payee.SpecifiedLegalOrganization?.ID?.ID))
            {
                _Writer.WriteStartElement("cac", "PartyLegalEntity");
                _writeId(payee.SpecifiedLegalOrganization.ID, "CompanyID"); // BT-61
                _Writer.WriteEndElement(); // !PartyLegalEntity
            }
            _Writer.WriteEndElement(); // !PayeeParty
        } // !_writePayee()


        private void _writeId(GlobalID id, string tagName = "ID")
        {
            if (String.IsNullOrWhiteSpace(id?.ID))
            {
                return;
            }

            _Writer.WriteStartElement("cbc", tagName);
            if (id.SchemeID.HasValue)
            {
                _Writer.WriteAttributeString("schemeID", id.SchemeID.Value.EnumToString());
            }
            _Writer.WriteValue(id.ID);
            _Writer.WriteEndElement();
        } // !_writeId()


        private void _writeOriginatorDocumentReference(AdditionalReferencedDocument tender)
        {
            if (tender == null)
            {
                return;
            }

            _Writer.WriteStartElement("cac", "OriginatorDocumentReference");
            _Writer.WriteOptionalElementString("cbc", "ID", tender.ID);
            _Writer.WriteEndElement(); // !OriginatorDocumentReference
        } // !_writeOriginatorDocumentReference()


        private bool _PaymentMeansTextWritten;


        private void _writePaymentMeansCode()
        {
            _Writer.WriteStartElement("cbc", "PaymentMeansCode"); // BT-81
            if (!String.IsNullOrWhiteSpace(this._Descriptor.PaymentMeans.Information) && !_PaymentMeansTextWritten)
            {
                _PaymentMeansTextWritten = true; // only once in the document (UBL-SR-46)
                _Writer.WriteAttributeString("name", this._Descriptor.PaymentMeans.Information); // BT-82
            }
            _Writer.WriteValue(this._Descriptor.PaymentMeans.TypeCode.EnumToString());
            _Writer.WriteEndElement(); // !PaymentMeansCode
        } // !_writePaymentMeansCode()


        // The net price has four decimals, its gross price and discount need the same (PEPPOL-EN16931-R046).
        private string _formatPricePart(decimal value)
        {
            return _formatDecimalKeepingPrecision(_Options.ExactUnitPrices ? value : Math.Round(value, 4, MidpointRounding.AwayFromZero), 2);
        } // !_formatPricePart()


        private void _writeAddressLine(string line)
        {
            _Writer.WriteStartElement("cac", "AddressLine");
            _Writer.WriteOptionalElementString("cbc", "Line", line);
            _Writer.WriteEndElement(); //!AddressLine
        } // !_writeAddressLine()


        private void _writeIncludedReferencedProducts(ProfileAwareXmlTextWriter writer, List<IncludedReferencedProduct> includedReferencedProducts)
        {
            if (includedReferencedProducts.Count > 0)
            {
                foreach (var item in includedReferencedProducts)
                {
                    //TODO:
                }
            }
        }

        private void _writeApplicableProductCharacteristics(ProfileAwareXmlTextWriter writer, List<ApplicableProductCharacteristic> productCharacteristics)
        {

            if (productCharacteristics.Count > 0)
            {
                foreach (var characteristic in productCharacteristics)
                {
                    writer.WriteStartElement("cac", "AdditionalItemProperty");
                    writer.WriteOptionalElementString("cbc", "Name", characteristic.Description);
                    writer.WriteOptionalElementString("cbc", "Value", characteristic.Value);
                    writer.WriteEndElement();
                }
            }
        } // !_writeApplicableProductCharacteristics()

        private void _writeNotes(ProfileAwareXmlTextWriter writer, List<Note> notes)
        {
            if (notes.Count > 0)
            {
                foreach (Note note in notes)
                {
                    bool hasSubject = note.SubjectCode.HasValue && Enum.IsDefined(typeof(SubjectCodes), note.SubjectCode.Value) && !String.IsNullOrWhiteSpace(note.Content);
                    writer.WriteOptionalElementString("cbc", "Note", hasSubject ? $"#{note.SubjectCode.Value.EnumToString()}#{note.Content}" : note.Content); // BT-21, BT-22
                }
            }
        } // !_writeNotes()

        private void _writeOptionalAmount(ProfileAwareXmlTextWriter writer, string prefix, string tagName, decimal? value, int numDecimals = 2, bool forceCurrency = false, Profile profile = Profile.Unknown)
        {
            if (!value.HasValue)
            {
                return;
            }

            writer.WriteStartElement(prefix, tagName, profile);
            if (forceCurrency)
            {
                writer.WriteAttributeString("currencyID", this._Descriptor.Currency.EnumToString());
            }
            writer.WriteValue(_formatDecimal(value.Value, numDecimals));
            writer.WriteEndElement(); // !tagName
        } // !_writeOptionalAmount()


        internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
        {
            return true; // InvoiceDescriptor23Writer checks the invoice before it selects this writer
        }


        private bool _IsInvoiceAccordingToUBLSpecification(InvoiceType type)
        {
            switch (type)
            {
                // the codes that EN 16931 allows for cbc:CreditNoteTypeCode (BR-CL-01), all others are invoices
                case InvoiceType.CreditNoteRelatedToGoodsOrServices: // 81
                case InvoiceType.CreditNoteRelatedToFinancialAdjustments: // 83
                case InvoiceType.SelfBilledCreditNote: // 261
                case InvoiceType.ConsolidatedCreditNoteGoodsAndServices: // 262
                case InvoiceType.CreditNoteForPriceVariation: // 296
                case InvoiceType.DelcredereCreditNote: // 308
                case InvoiceType.CreditNote: // 381
                case InvoiceType.FactoredCreditNote: // 396
                case InvoiceType.OcrPaymentCreditNote: // 420
                case InvoiceType.ReversalOfCredit: // 458
                case InvoiceType.SelfBilledFactoredCreditNote: // 502
                case InvoiceType.PrepaymentCreditNoteCorrected: // 503
                case InvoiceType.ForwardersCreditNote: // 532
                    return false;
                default:
                    if (!Enum.IsDefined(typeof(InvoiceType), type))
                    {
                        throw new NotImplementedException($"Invoice type {type} not implemented in UBL writer.");
                    }
                    return true;
            }
        } // !_IsInvoiceAccordingToUBLSpecification()
    }
}
