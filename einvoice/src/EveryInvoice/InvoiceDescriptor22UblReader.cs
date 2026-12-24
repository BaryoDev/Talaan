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
// Changed for EveryInvoice: hardened xml loading, missing reason codes stay empty, values are read from their own element only; see docs/differences-from-zugferd-csharp.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;


namespace s2industries.ZUGFeRD
{
    internal class InvoiceDescriptor22UBLReader : IInvoiceDescriptorReader
    {
        /// <summary>
        /// Parses the ZUGFeRD invoice from the given stream.
        ///
        /// Make sure that the stream is open, otherwise an IllegalStreamException exception is thrown.
        /// Important: the stream will not be closed by this function.
        /// </summary>
        /// <param name="stream"></param>
        /// <returns>The parsed ZUGFeRD invoice</returns>
        /// <remarks>BT-110 wird bei fehlender Währungszuordnung nur aus einer strukturell eindeutigen Kopfgruppe gelesen (R053).</remarks>
        public override InvoiceDescriptor Load(Stream stream)
        {
            if (!stream.CanRead)
            {
                throw new IllegalStreamException("Cannot read from stream");
            }

            stream.Position = 0;
            XmlDocument doc = _LoadXmlDocument(stream);
            XmlNamespaceManager nsmgr = new XmlNamespaceManager(doc.DocumentElement.OwnerDocument.NameTable);

            bool isInvoice = doc.DocumentElement.LocalName != "CreditNote"; // any prefix is allowed

            if (isInvoice)
            {
                nsmgr.AddNamespace("ubl", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2");
            }
            else
            {
                nsmgr.AddNamespace("ubl", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
            }

            nsmgr.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
            nsmgr.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");

            string typeSelector = "/*/cbc:InvoiceTypeCode";
            string tradeLineItemSelector = "/*/cac:InvoiceLine";
            XmlNode baseNode = null;
            if (isInvoice)
            {
                baseNode = doc.SelectSingleNode("/ubl:Invoice", nsmgr);
                if (baseNode == null)
                {
                    baseNode = doc.SelectSingleNode("/Invoice", nsmgr);
                }
            }
            else
            {
                typeSelector = "/*/cbc:CreditNoteTypeCode";
                tradeLineItemSelector = "/*/cac:CreditNoteLine";
                baseNode = doc.SelectSingleNode("/ubl:CreditNote", nsmgr);
                if (baseNode == null)
                {
                    baseNode = doc.SelectSingleNode("/CreditNote", nsmgr);
                }
                if (baseNode == null)
                {
                    baseNode = doc.SelectSingleNode("/ns0:CreditNote", nsmgr);
                }
            }

            if (baseNode == null)
            {
                throw new UnsupportedException("The root element of the file is no UBL invoice or credit note.");
            }

            InvoiceDescriptor retval = new InvoiceDescriptor
            {
                IsTest = XmlUtils.NodeAsBool(doc.DocumentElement, "/*/cbc:TestIndicator", nsmgr, false),
                BusinessProcess = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:ProfileID", nsmgr),
                Profile = Profile.XRechnung, //default(Profile).FromString(XmlUtils.NodeAsString(doc.DocumentElement, "//ram:GuidelineSpecifiedDocumentContextParameter/ram:ID", nsmgr)),
                InvoiceNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:ID", nsmgr),
                InvoiceDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cbc:IssueDate", nsmgr),
                Type = XmlUtils.NodeAsMandatoryCode(doc.DocumentElement, typeSelector, nsmgr, InvoiceType.Unknown)
            };
            string customization = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cbc:CustomizationID", nsmgr).Trim();
            retval._XRechnungExtension = ProfileExtensions.IsXRechnungExtension(customization) ? customization : null;
            retval._UblDocument = new KeyValuePair<InvoiceType, bool>(retval.Type, isInvoice);

            foreach (XmlNode node in baseNode.SelectNodes("./cbc:Note", nsmgr))
            {
                string content = XmlUtils.NodeAsString(node, ".", nsmgr);
                if (string.IsNullOrWhiteSpace(content)) continue;
                SubjectCodes? subjectCode = null;
                if ((content.Length > 5) && (content[0] == '#') && (content[4] == '#')) // "#AAI#text", BT-21 and BT-22
                {
                    subjectCode = EnumExtensions.StringToNullableEnum<SubjectCodes>(content.Substring(1, 3));
                    if (subjectCode.HasValue)
                    {
                        content = content.Substring(5);
                    }
                }
                retval.AddNote(content, subjectCode);
            }

            retval.ReferenceOrderNo = XmlUtils.NodeAsString(doc, "/*/cbc:BuyerReference", nsmgr);

            retval.Seller = _nodeAsParty(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party", nsmgr);

            if (doc.SelectSingleNode("/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID", nsmgr) != null)
            {
                string id = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID", nsmgr);
                string schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

                var eas = XmlUtils.NodeAsCode<ElectronicAddressSchemeIdentifiers>(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

                if (eas.HasValue)
                {
                    retval.SetSellerElectronicAddress(id, eas.Value);
                }
            }

            foreach (XmlNode node in doc.SelectNodes("/*/cac:AccountingSupplierParty/cac:Party/cac:PartyTaxScheme", nsmgr))
            {
                string id = XmlUtils.NodeAsString(node, ".//cbc:CompanyID", nsmgr);
                TaxRegistrationSchemeID schemeID = UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr));

                retval.AddSellerTaxRegistration(id, schemeID);
            }

            if (doc.SelectSingleNode("/*/cac:AccountingSupplierParty/cac:Party/cac:Contact", nsmgr) != null)
            {
                retval.SellerContact = new Contact()
                {
                    Name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:Name", nsmgr),
                    OrgUnit = String.Empty, // TODO: Find value //OrgUnit = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/ram:DefinedTradeContact/ram:DepartmentName", nsmgr),
                    PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:Telephone", nsmgr),
                    FaxNo = String.Empty, // TODO: Find value //FaxNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cac:Contact/", nsmgr),
                    EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingSupplierParty/cac:Party/cac:Contact/cbc:ElectronicMail", nsmgr)
                };
            }

            retval.Buyer = _nodeAsParty(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party", nsmgr);

            if (doc.SelectSingleNode("/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID", nsmgr) != null)
            {
                string id = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID", nsmgr);
                string schemeID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

                var eas = XmlUtils.NodeAsCode<ElectronicAddressSchemeIdentifiers>(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cbc:EndpointID/@schemeID", nsmgr);

                if (eas.HasValue)
                {
                    retval.SetBuyerElectronicAddress(id, eas.Value);
                }
            }

            foreach (XmlNode node in doc.SelectNodes("/*/cac:AccountingCustomerParty/cac:Party/cac:PartyTaxScheme", nsmgr))
            {
                string id = XmlUtils.NodeAsString(node, ".//cbc:CompanyID", nsmgr);
                TaxRegistrationSchemeID schemeID = UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, ".//cac:TaxScheme/cbc:ID", nsmgr));

                retval.AddBuyerTaxRegistration(id, schemeID);
            }

            if (doc.SelectSingleNode("/*/cac:AccountingCustomerParty/cac:Party/cac:Contact", nsmgr) != null)
            {
                retval.BuyerContact = new Contact()
                {
                    Name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:Name", nsmgr),
                    OrgUnit = String.Empty, // TODO: Find value //OrgUnit = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/ram:DefinedTradeContact/ram:DepartmentName", nsmgr),
                    PhoneNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:Telephone", nsmgr),
                    FaxNo = String.Empty, // TODO: Find value //FaxNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cac:Contact/", nsmgr),
                    EmailAddress = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:AccountingCustomerParty/cac:Party/cac:Contact/cbc:ElectronicMail", nsmgr)
                };
            }
            
            retval.SellerTaxRepresentative = _nodeAsParty(doc.DocumentElement, "/*/cac:TaxRepresentativeParty", nsmgr);
            if (retval.SellerTaxRepresentative != null)
            {
                // BT-62 is the party name, there is no legal entity in EN 16931
                string name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:TaxRepresentativeParty/cac:PartyName/cbc:Name", nsmgr);
                if (!String.IsNullOrWhiteSpace(name))
                {
                    retval.SellerTaxRepresentative.Name = name;
                }

                foreach (XmlNode node in doc.SelectNodes("/*/cac:TaxRepresentativeParty/cac:PartyTaxScheme", nsmgr))
                {
                    retval.AddSellerTaxRepresentativeTaxRegistration(XmlUtils.NodeAsString(node, "./cbc:CompanyID", nsmgr),
                        UBLTaxRegistrationSchemeIDMapper.Map(XmlUtils.NodeAsString(node, "./cac:TaxScheme/cbc:ID", nsmgr)));
                }
            }

            //Get all referenced and embedded documents (BG-24)
            // TODO //XmlNodeList referencedDocNodes = doc.SelectNodes(".//ram:ApplicableHeaderTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
            //foreach (XmlNode referenceNode in referencedDocNodes)
            //{
            //  retval._AdditionalReferencedDocuments.Add(_readAdditionalReferencedDocument(referenceNode, nsmgr));
            //}

            //-------------------------------------------------
            // hzi: With old implementation only the first document has been read instead of all documents
            //-------------------------------------------------
            //if (doc.SelectSingleNode("//ram:AdditionalReferencedDocument", nsmgr) != null)
            //{
            //    string _issuerAssignedID = XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:IssuerAssignedID", nsmgr);
            //    string _typeCode = XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:TypeCode", nsmgr);
            //    string _referenceTypeCode = XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:ReferenceTypeCode", nsmgr);
            //    string _name = XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:Name", nsmgr);
            //    DateTime? _date = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:AdditionalReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr);

            //    if (doc.SelectSingleNode("//ram:AdditionalReferencedDocument/ram:AttachmentBinaryObject", nsmgr) != null)
            //    {
            //        string _filename = XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:AttachmentBinaryObject/@filename", nsmgr);
            //        byte[] data = Convert.FromBase64String(XmlUtils.NodeAsString(doc, "//ram:AdditionalReferencedDocument/ram:AttachmentBinaryObject", nsmgr));

            //        retval.AddAdditionalReferencedDocument(id: _issuerAssignedID,
            //                                               typeCode: default(AdditionalReferencedDocumentTypeCode).FromString(_typeCode),
            //                                               issueDateTime: _date,
            //                                               referenceTypeCode: default(ReferenceTypeCodes).FromString(_referenceTypeCode),
            //                                               name: _name,
            //                                               attachmentBinaryObject: data,
            //                                               filename: _filename);
            //    }
            //    else
            //    {
            //        retval.AddAdditionalReferencedDocument(id: _issuerAssignedID,
            //                                               typeCode: default(AdditionalReferencedDocumentTypeCode).FromString(_typeCode),
            //                                               issueDateTime: _date,
            //                                               referenceTypeCode: default(ReferenceTypeCodes).FromString(_referenceTypeCode),
            //                                               name: _name);
            //    }
            //}
            //-------------------------------------------------

            XmlNode deliveryNode = doc.SelectSingleNode("/*/cac:Delivery", nsmgr);
            if (deliveryNode != null)
            {
                XmlNode deliveryLocationNode = deliveryNode.SelectSingleNode("./cac:DeliveryLocation", nsmgr);
                if (deliveryLocationNode != null)
                {
                    retval.ShipTo = _nodeAsAddressParty(deliveryNode, ".//cac:Address", nsmgr) ?? new Party();
                    retval.ShipTo.GlobalID = new GlobalID();
                    retval.ShipTo.ID = new GlobalID(XmlUtils.NodeAsCode<GlobalIDSchemeIdentifiers>(deliveryLocationNode, ".//cbc:ID/@schemeID", nsmgr), XmlUtils.NodeAsString(deliveryLocationNode, ".//cbc:ID", nsmgr));
                    retval.ShipTo.Name = XmlUtils.NodeAsString(deliveryNode, ".//cac:DeliveryParty/cac:PartyName/cbc:Name", nsmgr);
                }
                retval.ActualDeliveryDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cac:Delivery/cbc:ActualDeliveryDate", nsmgr);
            }
            // TODO: Find value //retval.ShipFrom = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:ShipFromTradeParty", nsmgr);

            // TODO: Find value //string _deliveryNoteNo = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr);
            // TODO: Find value //DateTime? _deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssueDateTime/udt:DateTimeString", nsmgr);

            //if (!_deliveryNoteDate.HasValue)
            //{
            //  _deliveryNoteDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssueDateTime", nsmgr);
            //}

            //if (_deliveryNoteDate.HasValue || !String.IsNullOrWhiteSpace(_deliveryNoteNo))
            //{
            //  retval.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            //  {
            //    ID = _deliveryNoteNo,
            //    IssueDateTime = _deliveryNoteDate
            //  };
            //}

            // TODO: Find value //retval.Invoicee = _nodeAsParty(doc.DocumentElement, "//ram:ApplicableHeaderTradeSettlement/ram:InvoiceeTradeParty", nsmgr);
            retval.Payee = _nodeAsParty(doc.DocumentElement, "/*/cac:PayeeParty", nsmgr);
            if ((retval.Payee != null) && String.IsNullOrWhiteSpace(retval.Payee.Name))
            {
                retval.Payee.Name = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PayeeParty/cac:PartyName/cbc:Name", nsmgr); // BT-59
            }

            if ((retval.Payee != null) && String.IsNullOrWhiteSpace(retval.Payee.Name) && String.IsNullOrWhiteSpace(retval.Payee.ID?.ID) && String.IsNullOrWhiteSpace(retval.Payee.GlobalID?.ID))
            {
                retval.Payee = null; // only the creditor identifier (BT-90), or nothing
            }

            retval.PaymentReference = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentMeans/cbc:PaymentID", nsmgr);
            // Der öffentliche Enum-Standard AED ist kein Präsenznachweis für BT-5.
            // Für die Summenzuordnung zählt nur eine tatsächlich gelesene Dokumentwährung.
            retval.Currency = XmlUtils.NodeAsMandatoryCode(doc.DocumentElement, "/*/cbc:DocumentCurrencyCode", nsmgr, CurrencyCodes.Unknown);
            // null if it could not be read: then it does not help to tell the two tax totals apart
            CurrencyCodes? documentCurrency = (retval.Currency == CurrencyCodes.Unknown) ? (CurrencyCodes?)null : retval.Currency;

            // BT-6: AED ist ein gültiger Code, kein Ersatz für eine fehlende Angabe.
            retval.TaxCurrency = XmlUtils.NodeAsCode<CurrencyCodes>(doc.DocumentElement, "/*/cbc:TaxCurrencyCode", nsmgr);

            foreach (XmlNode node in doc.SelectNodes("/*/cac:PrepaidPayment[cbc:PaidAmount or cbc:ID or cbc:InstructionID]", nsmgr)) // BG-DEX-09
            {
                retval.ThirdPartyPayments.Add(new ThirdPartyPayment()
                {
                    Type = XmlUtils.NodeAsString(node, "cbc:ID", nsmgr),
                    Amount = XmlUtils.NodeAsDecimal(node, "cbc:PaidAmount", nsmgr, 0).Value,
                    Description = XmlUtils.NodeAsString(node, "cbc:InstructionID", nsmgr)
                });
            }

            // TODO: Multiple SpecifiedTradeSettlementPaymentMeans can exist for each account/institution (with different SEPA?)
            PaymentMeans tempPaymentMeans = new PaymentMeans()
            {
                TypeCode = XmlUtils.NodeAsCode<PaymentMeansTypeCodes>(doc.DocumentElement, "/*/cac:PaymentMeans/cbc:PaymentMeansCode", nsmgr),
                Information = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentMeans/cbc:PaymentMeansCode/@name", nsmgr),
                SEPACreditorIdentifier = XmlUtils.NodeAsString(doc.DocumentElement, // BT-90, at the seller or at the payee
                    "/*/cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID[@schemeID='SEPA'] | /*/cac:PayeeParty/cac:PartyIdentification/cbc:ID[@schemeID='SEPA']", nsmgr),
                SEPAMandateReference = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentMeans/cac:PaymentMandate/cbc:ID", nsmgr)
            };

            var financialCardId = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentMeans/cac:CardAccount/cbc:PrimaryAccountNumberID", nsmgr);
            var financialCardCardholderName = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentMeans/cac:CardAccount/cbc:HolderName", nsmgr);

            if (!string.IsNullOrWhiteSpace(financialCardId) || !string.IsNullOrWhiteSpace(financialCardCardholderName))
            {
                tempPaymentMeans.FinancialCard = new FinancialCard()
                {
                    Id = financialCardId,
                    CardholderName = financialCardCardholderName
                };
            }

            retval.PaymentMeans = tempPaymentMeans;

            retval.BillingPeriodStart = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*[1]/cac:InvoicePeriod/cbc:StartDate", nsmgr); // do not find InvoicePeriod in <cac:InvoiceLine>
            retval.BillingPeriodEnd = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*[1]/cac:InvoicePeriod/cbc:EndDate", nsmgr);

            XmlNodeList creditorFinancialAccountNodes = doc.SelectNodes("/*/cac:PaymentMeans/cac:PayeeFinancialAccount", nsmgr);
            foreach (XmlNode node in creditorFinancialAccountNodes)
            {
                retval._AddCreditorFinancialAccount(_nodeAsBankAccount(node, ".", nsmgr));
            }

            XmlNodeList debitorFinancialAccountNodes = doc.SelectNodes("/*/cac:PaymentMeans/cac:PaymentMandate/cac:PayerFinancialAccount", nsmgr);
            foreach (XmlNode node in debitorFinancialAccountNodes)
            {
                retval._AddDebitorFinancialAccount(_nodeAsBankAccount(node, ".", nsmgr));
            }

            // BT-7 / BT-8, one value for the whole invoice
            DateTime? taxPointDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cbc:TaxPointDate", nsmgr);
            DateTypeCodes? taxPointDateCode = UBLTaxPointDateCodeMapper.Map(XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:InvoicePeriod/cbc:DescriptionCode", nsmgr));

            foreach (XmlNode node in doc.SelectNodes("/*/cac:TaxTotal/cac:TaxSubtotal", nsmgr))
            {
                retval._AddApplicableTradeTax(XmlUtils.NodeAsDecimal(node, "cbc:TaxableAmount", nsmgr, 0).Value,
                                              XmlUtils.NodeAsDecimal(node, "cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                                              XmlUtils.NodeAsDecimal(node, "cbc:TaxAmount", nsmgr, 0).Value,
                                              XmlUtils.NodeAsCode<TaxTypes>(node, "cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr),
                                              XmlUtils.NodeAsCode<TaxCategoryCodes>(node, "cac:TaxCategory/cbc:ID", nsmgr),
                                              null,
                                              XmlUtils.NodeAsCode<TaxExemptionReasonCodes>(node, "cac:TaxCategory/cbc:TaxExemptionReasonCode", nsmgr),
                                              XmlUtils.NodeAsString(node, "cac:TaxCategory/cbc:TaxExemptionReason", nsmgr)
                                              ).SetTaxPointDate(taxPointDate, taxPointDateCode);
            }

            // As both document level and document item level element have same name
            // only using the //cac:AllowanceCharge gives all the allowances from the file
            // so we specify the node with the parent node
            foreach (XmlNode node in baseNode.SelectNodes("./cac:AllowanceCharge", nsmgr))
            {
                bool chargeIndicator = XmlUtils.NodeAsBool(node, ".//cbc:ChargeIndicator", nsmgr);

                if (chargeIndicator) // charge
                {
                    retval._AddTradeCharge(XmlUtils.NodeAsDecimal(node, "./cbc:BaseAmount", nsmgr),
                                           retval.Currency,
                                           XmlUtils.NodeAsDecimal(node, ".//cbc:Amount", nsmgr, 0).Value,
                                           XmlUtils.NodeAsDecimal(node, ".//cbc:MultiplierFactorNumeric", nsmgr), // BT-101
                                           XmlUtils.NodeAsString(node, ".//cbc:AllowanceChargeReason", nsmgr),
                                           XmlUtils.NodeAsCode<TaxTypes>(node, ".//cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr),
                                           XmlUtils.NodeAsCode<TaxCategoryCodes>(node, ".//cac:TaxCategory/cbc:ID", nsmgr),
                                           XmlUtils.NodeAsDecimal(node, ".//cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                                           XmlUtils.NodeAsCode<ChargeReasonCodes>(node, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
                else // allowance
                {
                    retval._AddTradeAllowance(XmlUtils.NodeAsDecimal(node, "./cbc:BaseAmount", nsmgr),
                                              retval.Currency,
                                              XmlUtils.NodeAsDecimal(node, ".//cbc:Amount", nsmgr, 0).Value,
                                              XmlUtils.NodeAsDecimal(node, ".//cbc:MultiplierFactorNumeric", nsmgr), // BT-94
                                              XmlUtils.NodeAsString(node, ".//cbc:AllowanceChargeReason", nsmgr),
                                              XmlUtils.NodeAsCode<TaxTypes>(node, ".//cac:TaxCategory/cac:TaxScheme/cbc:ID", nsmgr),
                                              XmlUtils.NodeAsCode<TaxCategoryCodes>(node, ".//cac:TaxCategory/cbc:ID", nsmgr),
                                              XmlUtils.NodeAsDecimal(node, ".//cac:TaxCategory/cbc:Percent", nsmgr, 0).Value,
                                              XmlUtils.NodeAsCode<AllowanceReasonCodes>(node, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
            }

            // TODO: Find value //foreach (XmlNode node in doc.SelectNodes("//ram:SpecifiedLogisticsServiceCharge", nsmgr))
            //{
            //  retval.AddLogisticsServiceCharge(XmlUtils.NodeAsDecimal(node, ".//ram:AppliedAmount", nsmgr, 0).Value,
            //                                   XmlUtils.NodeAsString(node, ".//ram:Description", nsmgr),
            //                                   default(TaxTypes).FromString(XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:TypeCode", nsmgr)),
            //                                   default(TaxCategoryCodes).FromString(XmlUtils.NodeAsString(node, ".//ram:AppliedTradeTax/ram:CategoryCode", nsmgr)),
            //                                   XmlUtils.NodeAsDecimal(node, ".//ram:AppliedTradeTax/ram:RateApplicablePercent", nsmgr, 0).Value);
            //

            foreach (XmlNode invoiceReferencedDocumentNodes in doc.DocumentElement.SelectNodes("/*/cac:BillingReference/cac:InvoiceDocumentReference", nsmgr))
            {
                retval.AddInvoiceReferencedDocument(
                    XmlUtils.NodeAsString(invoiceReferencedDocumentNodes, "./cbc:ID", nsmgr),
                    XmlUtils.NodeAsDateTime(invoiceReferencedDocumentNodes, "./cbc:IssueDate", nsmgr)
                );
            }

            XmlNode despatchDocumentReferenceIdNode = baseNode.SelectSingleNode("./cac:DespatchDocumentReference/cbc:ID", nsmgr);
            if (despatchDocumentReferenceIdNode != null)
            {
                retval.SetDespatchAdviceReferencedDocument(despatchDocumentReferenceIdNode.InnerText);
            }

            XmlNode receiptDocumentReferenceIdNode = baseNode.SelectSingleNode("./cac:ReceiptDocumentReference/cbc:ID", nsmgr);
            if (receiptDocumentReferenceIdNode != null)
            {
                retval.SetReceivingAdviceReferencedDocument(receiptDocumentReferenceIdNode.InnerText);
            }

            string paymentTerms = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:PaymentTerms/cbc:Note", nsmgr);
            DateTime? dueDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, isInvoice ? "/*/cbc:DueDate" : "/*/cac:PaymentMeans/cbc:PaymentDueDate", nsmgr);
            if (_HasStructuredPaymentTerms(paymentTerms))
            {
                retval.PaymentTerms.AddRange(_ParseStructuredPaymentTerms(paymentTerms, dueDate));
            }
            else
            {
                retval.AddTradePaymentTerms(description: paymentTerms, dueDate: dueDate);
            }

            retval.LineTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:LineExtensionAmount", nsmgr);
            retval.ChargeTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:ChargeTotalAmount", nsmgr);
            retval.AllowanceTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount", nsmgr);
            retval.TaxBasisAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount", nsmgr);
            if (documentCurrency.HasValue)
            {
                retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement,
                    $"/*/cac:TaxTotal/cbc:TaxAmount[@currencyID='{documentCurrency.Value.EnumToString()}']", nsmgr);
            }
            if (!retval.TaxTotalAmount.HasValue)
            {
                // R053 kennzeichnet BT-110 durch die eine Kopfgruppe mit Steueraufschlüsselung.
                // Nur eindeutig zuordenbare Beträge tolerieren; nie das erste BT-111 oder Positionssteuern übernehmen.
                XmlNodeList taxTotalAmounts = doc.DocumentElement.SelectNodes("/*/cac:TaxTotal[cac:TaxSubtotal]/cbc:TaxAmount", nsmgr);
                if (taxTotalAmounts?.Count == 1)
                {
                    retval.TaxTotalAmount = XmlUtils.NodeAsDecimal(taxTotalAmounts[0], ".", nsmgr);
                }
            }
            if (retval.TaxCurrency.HasValue && (!documentCurrency.HasValue || retval.TaxCurrency.Value != documentCurrency.Value))
            {
                retval.TaxTotalAmountInAccountingCurrency = XmlUtils.NodeAsDecimal(doc.DocumentElement,
                    $"/*/cac:TaxTotal/cbc:TaxAmount[@currencyID='{retval.TaxCurrency.Value.EnumToString()}']", nsmgr);
            }
            retval.GrandTotalAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount", nsmgr);
            retval.RoundingAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:PayableRoundingAmount", nsmgr);
            retval.TotalPrepaidAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:PrepaidAmount", nsmgr);
            retval.DuePayableAmount = XmlUtils.NodeAsDecimal(doc.DocumentElement, "/*/cac:LegalMonetaryTotal/cbc:PayableAmount", nsmgr);

            foreach (XmlNode node in doc.SelectNodes("/*/cbc:AccountingCost", nsmgr))
            {
                string content = XmlUtils.NodeAsString(node, ".", nsmgr);
                if (string.IsNullOrWhiteSpace(content)) continue;
                retval.AddReceivableSpecifiedTradeAccountingAccount(content);
            }

            // TODO: Find value //retval.OrderDate = XmlUtils.NodeAsDateTime(doc.DocumentElement, "/*/cac:OrderReference/ram:BuyerOrderReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr);
            retval.OrderNo = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:OrderReference/cbc:ID", nsmgr);

            // Read SellerOrderReferencedDocument
            if (doc.SelectSingleNode("/*/cac:OrderReference/cbc:SalesOrderID", nsmgr) != null)
            {
                retval.SellerOrderReferencedDocument = new SellerOrderReferencedDocument()
                {
                    ID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:OrderReference/cbc:SalesOrderID", nsmgr),
                    // unclear how to map
                    //    IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:BuyerOrderReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr),
                    //    LineID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedSupplyChainTradeAgreement/ram:BuyerOrderReferencedDocument/ram:LineID", nsmgr),
                };
            }

            // Read ContractReferencedDocument
            if (doc.SelectSingleNode("/*/cac:ContractDocumentReference/cbc:ID", nsmgr) != null)
            {
                retval.ContractReferencedDocument = new ContractReferencedDocument
                {
                    ID = XmlUtils.NodeAsString(doc.DocumentElement, "/*/cac:ContractDocumentReference/cbc:ID", nsmgr),
                    // TODO: Find value //IssueDateTime = XmlUtils.NodeAsDateTime(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:ContractReferencedDocument/ram:FormattedIssueDateTime", nsmgr)
                };
            }

            // Read AdditionalReferencedDocument
            foreach (XmlNode node in doc.SelectNodes("/*/cac:AdditionalDocumentReference", nsmgr))
            {
                if (!isInvoice && (XmlUtils.NodeAsString(node, "./cbc:DocumentTypeCode", nsmgr) == "50"))
                {
                    continue; // project reference of a credit note, see below
                }

                AdditionalReferencedDocument document = new AdditionalReferencedDocument()
                {
                    ID = XmlUtils.NodeAsString(node, ".//cbc:ID", nsmgr),
                    ReferenceTypeCode = XmlUtils.NodeAsCode<ReferenceTypeCodes>(node, ".//cbc:ID/@schemeID", nsmgr),
                    // UBL has no type code for supporting documents (BG-24)
                    TypeCode = XmlUtils.NodeAsCode<AdditionalReferencedDocumentTypeCode>(node, "./cbc:DocumentTypeCode", nsmgr) ?? AdditionalReferencedDocumentTypeCode.ReferenceDocument,
                    Name = XmlUtils.NodeAsString(node, ".//cbc:DocumentDescription", nsmgr)
                };

                XmlNode binaryObjectNode = node.SelectSingleNode(".//cac:Attachment/cbc:EmbeddedDocumentBinaryObject", nsmgr);
                if (binaryObjectNode != null)
                {
                    document.Filename = binaryObjectNode.Attributes["filename"]?.InnerText;
                    document.AttachmentBinaryObject = XmlUtils.NodeAsBytes(binaryObjectNode, ".", nsmgr);
                    document._MimeType = binaryObjectNode.Attributes["mimeCode"]?.InnerText;
                }

                document.URIID = XmlUtils.NodeAsString(node, "./cac:Attachment/cac:ExternalReference/cbc:URI", nsmgr, null); // BT-124

                retval.AdditionalReferencedDocuments.Add(document);
            }

            // BT-17, CII has the tender as an additional document of type 50
            foreach (XmlNode node in doc.SelectNodes("/*/cac:OriginatorDocumentReference/cbc:ID", nsmgr))
            {
                retval.AdditionalReferencedDocuments.Add(new AdditionalReferencedDocument()
                {
                    ID = node.InnerText,
                    TypeCode = AdditionalReferencedDocumentTypeCode.PriceSalesCatalogueResponse
                });
            }

            retval.SpecifiedProcuringProject = new SpecifiedProcuringProject
            {
                // Credit notes have no ProjectReference in the schema and use a document of type 50; older files have it nevertheless.
                ID = XmlUtils.NodeAsString(doc.DocumentElement, isInvoice ? "/*/cac:ProjectReference/cbc:ID"
                    : "/*/cac:ProjectReference/cbc:ID | /*/cac:AdditionalDocumentReference[cbc:DocumentTypeCode='50']/cbc:ID", nsmgr),
                Name = String.Empty // TODO: Find value //Name = XmlUtils.NodeAsString(doc.DocumentElement, "//ram:ApplicableHeaderTradeAgreement/ram:SpecifiedProcuringProject/ram:Name", nsmgr)
            };

            foreach (XmlNode node in doc.SelectNodes(tradeLineItemSelector, nsmgr))
            {
                retval._AddTradeLineItems(_parseTradeLineItem(node, nsmgr));
            }

            return retval;
        } // !Load()


        public override bool IsReadableByThisReaderVersion(Stream stream)
        {
            List<string> validURIs = new List<string>()
                {
                  "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2",
                  "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2",
                  "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2",
                };

            return _IsReadableByThisReaderVersion(stream, validURIs);
        } // !IsReadableByThisReaderVersion()

        private new bool _IsReadableByThisReaderVersion(Stream stream, IList<string> validURIs)
        {
            long oldStreamPosition = stream.Position;
            stream.Position = 0;
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
            {
                string data = reader.ReadToEnd().Replace(" ", String.Empty).Replace('\'', '"').ToLowerInvariant();
                foreach (string validURI in validURIs)
                {
                    if (data.Contains(string.Format("=\"{0}\"", validURI.ToLowerInvariant())))
                    {
                        stream.Position = oldStreamPosition;
                        return true;
                    }
                }
            }

            stream.Position = oldStreamPosition;
            return false;
        }

        private static string _nullIfEmpty(string text)
        {
            return String.IsNullOrEmpty(text) ? null : text;
        } // !_nullIfEmpty()


        private static List<TradeLineItem> _parseTradeLineItem(XmlNode tradeLineItem, XmlNamespaceManager nsmgr = null, string parentLineId = null)
        {
            if (tradeLineItem == null)
            {
                return null;
            }

            List<TradeLineItem> resultList = new List<TradeLineItem>();

            string lineId = XmlUtils.NodeAsString(tradeLineItem, "./cbc:ID", nsmgr);
            bool isInvoice = tradeLineItem.LocalName.EndsWith("InvoiceLine", StringComparison.Ordinal);
            decimal? billedQuantity = isInvoice
                ? XmlUtils.NodeAsDecimal(tradeLineItem, "./cbc:InvoicedQuantity", nsmgr)
                : XmlUtils.NodeAsDecimal(tradeLineItem, "./cbc:CreditedQuantity", nsmgr);
            QuantityCodes? unitCode = isInvoice
                ? XmlUtils.NodeAsCode<QuantityCodes>(tradeLineItem, "./cbc:InvoicedQuantity/@unitCode", nsmgr)
                : XmlUtils.NodeAsCode<QuantityCodes>(tradeLineItem, "./cbc:CreditedQuantity/@unitCode", nsmgr);

            decimal netUnitPrice = XmlUtils.NodeAsDecimal(tradeLineItem, "./cac:Price/cbc:PriceAmount", nsmgr, 0).Value; // BT-146
            XmlNode priceAllowanceChargeNode = tradeLineItem.SelectSingleNode("./cac:Price/cac:AllowanceCharge", nsmgr);
            decimal? priceBasisAmount = XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:BaseAmount", nsmgr); // BT-148
            decimal? grossUnitPrice = priceBasisAmount;
            if ((grossUnitPrice == null) && (priceAllowanceChargeNode != null))
            {
                // BT-148 is optional, but the gross price is the net price plus the price discount (BT-147)
                grossUnitPrice = netUnitPrice + XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value;
            }

            TradeLineItem item = new TradeLineItem(lineId)
            {
                GlobalID = new GlobalID(XmlUtils.NodeAsCode<GlobalIDSchemeIdentifiers>(tradeLineItem, "./cac:Item/cac:StandardItemIdentification/cbc:ID/@schemeID", nsmgr),
                                        XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:StandardItemIdentification/cbc:ID", nsmgr)),
                SellerAssignedID = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:SellersItemIdentification/cbc:ID", nsmgr),
                BuyerAssignedID = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:BuyersItemIdentification/cbc:ID", nsmgr),
                Name = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cbc:Name", nsmgr),
                Description = XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cbc:Description", nsmgr),
                NetQuantity = XmlUtils.NodeAsDecimal(tradeLineItem, "./cac:Price/cbc:BaseQuantity", nsmgr),
                BilledQuantity = billedQuantity ?? 0,
                LineTotalAmount = XmlUtils.NodeAsDecimal(tradeLineItem, "./cbc:LineExtensionAmount", nsmgr, 0),
                TaxCategoryCode = XmlUtils.NodeAsCode<TaxCategoryCodes>(tradeLineItem, "./cac:Item/cac:ClassifiedTaxCategory/cbc:ID", nsmgr),
                TaxExemptionReasonCode = XmlUtils.NodeAsCode<TaxExemptionReasonCodes>(tradeLineItem, "./cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReasonCode", nsmgr),
                TaxExemptionReason = _nullIfEmpty(XmlUtils.NodeAsString(tradeLineItem, "./cac:Item/cac:ClassifiedTaxCategory/cbc:TaxExemptionReason", nsmgr)),
                TaxType = XmlUtils.NodeAsCode<TaxTypes>(tradeLineItem, "./cac:Item/cac:ClassifiedTaxCategory/cac:TaxScheme/cbc:ID", nsmgr),
                TaxPercent = XmlUtils.NodeAsDecimal(tradeLineItem, "./cac:Item/cac:ClassifiedTaxCategory/cbc:Percent", nsmgr, 0).Value,
                NetUnitPrice = netUnitPrice,
                GrossUnitPrice = grossUnitPrice,
                UnitCode = unitCode,
                BillingPeriodStart = XmlUtils.NodeAsDateTime(tradeLineItem, "./cac:InvoicePeriod/cbc:StartDate", nsmgr),
                BillingPeriodEnd = XmlUtils.NodeAsDateTime(tradeLineItem, "./cac:InvoicePeriod/cbc:EndDate", nsmgr),
                OriginTradeCountry = XmlUtils.NodeAsCode<CountryCodes>(tradeLineItem, "./cac:Item/cac:OriginCountry/cbc:IdentificationCode", nsmgr) // BT-159
            };

            if (!String.IsNullOrWhiteSpace(parentLineId))
            {
                item.SetParentLineId(parentLineId);
            }

            string accountingCost = XmlUtils.NodeAsString(tradeLineItem, "./cbc:AccountingCost", nsmgr);
            if (!String.IsNullOrWhiteSpace(accountingCost))
            {
                item.AddReceivableSpecifiedTradeAccountingAccount(accountingCost); // BT-133
            }

            // Read ApplicableProductCharacteristic
            if (tradeLineItem.SelectNodes("./cac:Item/cac:CommodityClassification", nsmgr) != null)
            {
                foreach (XmlNode commodityClassification in tradeLineItem.SelectNodes("./cac:Item/cac:CommodityClassification/cbc:ItemClassificationCode", nsmgr))
                {
                    DesignatedProductClassificationClassCodes? listID = XmlUtils.NodeAsCode<DesignatedProductClassificationClassCodes>(commodityClassification, "./@listID", nsmgr);
                    item._AddDesignatedProductClassification(
                        listID,
                        XmlUtils.NodeAsString(commodityClassification, "./@listVersionID", nsmgr),
                        commodityClassification.InnerText,
                        String.Empty // no name in Peppol Billing!
                        );
                }
            }

            // Read ApplicableProductCharacteristic
            if (tradeLineItem.SelectNodes("./cac:Item/cac:AdditionalItemProperty", nsmgr) != null)
            {
                foreach (XmlNode applicableProductCharacteristic in tradeLineItem.SelectNodes("./cac:Item/cac:AdditionalItemProperty", nsmgr))
                {
                    item.ApplicableProductCharacteristics.Add(new ApplicableProductCharacteristic()
                    {
                        Description = XmlUtils.NodeAsString(applicableProductCharacteristic, "./cbc:Name", nsmgr),
                        Value = XmlUtils.NodeAsString(applicableProductCharacteristic, "./cbc:Value", nsmgr),
                    });
                }
            }

            // Read BuyerOrderReferencedDocument
            if (tradeLineItem.SelectSingleNode("cac:OrderLineReference", nsmgr) != null)
            {
                item.BuyerOrderReferencedDocument = new BuyerOrderReferencedDocument()
                {
                    ID = XmlUtils.NodeAsString(tradeLineItem, "./cac:OrderLineReference/cac:OrderReference/cbc:ID", nsmgr),
                    LineID = XmlUtils.NodeAsString(tradeLineItem, "./cac:OrderLineReference/cbc:LineID", nsmgr), // BT-132
                };
            }

            // Read AdditionalReferencedDocument
            foreach (XmlNode node in tradeLineItem.SelectNodes("./cac:DocumentReference", nsmgr))
            {
                AdditionalReferencedDocument document = new AdditionalReferencedDocument()
                {
                    ID = XmlUtils.NodeAsString(node, "./cbc:ID", nsmgr),
                    ReferenceTypeCode = XmlUtils.NodeAsCode<ReferenceTypeCodes>(node, "./cbc:ID/@schemeID", nsmgr),
                    TypeCode = XmlUtils.NodeAsCode<AdditionalReferencedDocumentTypeCode>(node, "./cbc:DocumentTypeCode", nsmgr),
                    Name = XmlUtils.NodeAsString(node, "./cbc:DocumentDescription", nsmgr)
                };

                XmlNode binaryObjectNode = node.SelectSingleNode("./cac:Attachment/cbc:EmbeddedDocumentBinaryObject", nsmgr);
                if (binaryObjectNode != null)
                {
                    document.Filename = binaryObjectNode.Attributes["filename"]?.InnerText;
                    document.AttachmentBinaryObject = XmlUtils.NodeAsBytes(binaryObjectNode, ".", nsmgr);
                    document._MimeType = binaryObjectNode.Attributes["mimeCode"]?.InnerText;
                }

                item.AdditionalReferencedDocuments.Add(document);
            }

            //Read IncludedReferencedProducts
            //TODO:

            // TODO: Find value //if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument", nsmgr) != null)
            //{
            //  item.ContractReferencedDocument = new ContractReferencedDocument()
            //  {
            //    ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:IssuerAssignedID", nsmgr),
            //    IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr)
            //  };
            //}

            // TODO: Find value //if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeSettlement", nsmgr) != null)
            //{
            //  XmlNodeList LineTradeSettlementNodes = tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeSettlement", nsmgr).ChildNodes;
            //  foreach (XmlNode LineTradeSettlementNode in LineTradeSettlementNodes)
            //  {
            //    switch (LineTradeSettlementNode.Name)
            //    {
            //      case "ram:ApplicableTradeTax":
            //        //TODO
            //        break;
            //      case "ram:BillingSpecifiedPeriod":
            //        //TODO
            //        break;
            //      case "ram:SpecifiedTradeAllowanceCharge":
            //        //TODO
            //        break;
            //      case "ram:SpecifiedTradeSettlementLineMonetarySummation":
            //        //TODO
            //        break;
            //      case "ram:AdditionalReferencedDocument":
            //        //TODO
            //        break;
            //      case "ram:ReceivableSpecifiedTradeAccountingAccount":
            //        // TODO: Find value //item._ReceivableSpecifiedTradeAccountingAccounts.Add(new ReceivableSpecifiedTradeAccountingAccount()
            //        //{
            //        //  TradeAccountID = XmlUtils.NodeAsString(LineTradeSettlementNode, "./ram:ID", nsmgr),
            //        //  TradeAccountTypeCode = (AccountingAccountTypeCodes)_nodeAsInt(LineTradeSettlementNode, ".//ram:TypeCode", nsmgr)
            //        //});
            //        break;
            //    }
            //  }
            //}

            XmlNodeList noteNodes = tradeLineItem.SelectNodes("./cbc:Note", nsmgr);
            foreach (XmlNode noteNode in noteNodes)
            {
                item.AssociatedDocument.Notes.Add(new Note(
                            content: noteNode.InnerText
                ));
            }

            // BG-27 / BG-28, allowances and charges of the invoice line itself.
            // Only direct children, the allowance of the price (BT-147) is a different concept.
            XmlNodeList specifiedTradeAllowanceChargeNodes = tradeLineItem.SelectNodes("./cac:AllowanceCharge", nsmgr);
            foreach (XmlNode specifiedTradeAllowanceChargeNode in specifiedTradeAllowanceChargeNodes)
            {
                bool chargeIndicator = XmlUtils.NodeAsBool(specifiedTradeAllowanceChargeNode, "./cbc:ChargeIndicator", nsmgr);
                decimal? basisAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:BaseAmount", nsmgr); // BT-137 / BT-142
                string basisAmountCurrency = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr); // BaseAmount is optional
                decimal actualAmount = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value; // BT-136 / BT-141
                decimal? chargePercentage = XmlUtils.NodeAsDecimal(specifiedTradeAllowanceChargeNode, "./cbc:MultiplierFactorNumeric", nsmgr); // BT-138 / BT-143
                string reason = XmlUtils.NodeAsString(specifiedTradeAllowanceChargeNode, "./cbc:AllowanceChargeReason", nsmgr);

                if (chargeIndicator) // charge
                {
                    item.AddSpecifiedTradeCharge(XmlUtils.NodeAsCurrency(specifiedTradeAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr),
                                                 basisAmount,
                                                 actualAmount,
                                                 chargePercentage,
                                                 reason,
                                                 XmlUtils.NodeAsCode<ChargeReasonCodes>(specifiedTradeAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
                else // allowance
                {
                    item.AddSpecifiedTradeAllowance(XmlUtils.NodeAsCurrency(specifiedTradeAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr),
                                                    basisAmount,
                                                    actualAmount,
                                                    chargePercentage,
                                                    reason,
                                                    XmlUtils.NodeAsCode<AllowanceReasonCodes>(specifiedTradeAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
            }

            // BT-147 / BT-148, the discount of the item price. UBL allows one of them per line.
            if (priceAllowanceChargeNode != null)
            {
                bool chargeIndicator = XmlUtils.NodeAsBool(priceAllowanceChargeNode, "./cbc:ChargeIndicator", nsmgr);
                decimal actualAmount = XmlUtils.NodeAsDecimal(priceAllowanceChargeNode, "./cbc:Amount", nsmgr, 0).Value; // BT-147
                string reason = XmlUtils.NodeAsString(priceAllowanceChargeNode, "./cbc:AllowanceChargeReason", nsmgr);

                if (chargeIndicator) // charge
                {
                    item.AddTradeCharge(XmlUtils.NodeAsCurrency(priceAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr),
                                        priceBasisAmount,
                                        actualAmount,
                                        reason,
                                        XmlUtils.NodeAsCode<ChargeReasonCodes>(priceAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
                else // allowance
                {
                    item.AddTradeAllowance(XmlUtils.NodeAsCurrency(priceAllowanceChargeNode, "./cbc:Amount/@currencyID", nsmgr),
                                           priceBasisAmount,
                                           actualAmount,
                                           reason,
                                           XmlUtils.NodeAsCode<AllowanceReasonCodes>(priceAllowanceChargeNode, "./cbc:AllowanceChargeReasonCode", nsmgr));
                }
            }

            if (!item.UnitCode.HasValue)
            {
                // UnitCode alternativ aus InvoicedQuantity oder CreditedQuantity extrahieren
                item.UnitCode = XmlUtils.NodeAsCode<QuantityCodes>(tradeLineItem, "./cbc:InvoicedQuantity/@unitCode", nsmgr)
                    ?? XmlUtils.NodeAsCode<QuantityCodes>(tradeLineItem, "./cbc:CreditedQuantity/@unitCode", nsmgr);
            }

            // TODO: Find value //if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr) != null)
            //{
            //  item.DeliveryNoteReferencedDocument = new DeliveryNoteReferencedDocument()
            //  {
            //    ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:IssuerAssignedID", nsmgr),
            //    IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:DeliveryNoteReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr),
            //  };
            //}

            // TODO: Find value //if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime", nsmgr) != null)
            //{
            //  item.ActualDeliveryDate = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime/udt:DateTimeString", nsmgr);
            //}

            //if (tradeLineItem.SelectSingleNode(".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:IssuerAssignedID", nsmgr) != null)
            //{
            //    item.ContractReferencedDocument = new ContractReferencedDocument()
            //    {
            //        ID = XmlUtils.NodeAsString(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:IssuerAssignedID", nsmgr),
            //        IssueDateTime = XmlUtils.NodeAsDateTime(tradeLineItem, ".//ram:SpecifiedLineTradeAgreement/ram:ContractReferencedDocument/ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr),
            //    };
            //}

            //Get all referenced AND embedded documents
            // TODO: Find value //XmlNodeList referenceNodes = tradeLineItem.SelectNodes(".//ram:SpecifiedLineTradeAgreement/ram:AdditionalReferencedDocument", nsmgr);
            //foreach (XmlNode referenceNode in referenceNodes)
            //{
            //  item._AdditionalReferencedDocuments.Add(_readAdditionalReferencedDocument(referenceNode, nsmgr));
            //}

            //Add main item to result list
            resultList.Add(item);

            //Find sub invoice lines recursively - use direct children only (not .//)
            //to avoid capturing grandchildren which would cause duplicate entries with wrong ParentLineIDs
            string subSelector = isInvoice ? "cac:SubInvoiceLine" : "cac:SubCreditNoteLine";
            XmlNodeList subInvoiceLineNodes = tradeLineItem.SelectNodes(subSelector, nsmgr);
            foreach (XmlNode subInvoiceLineNode in subInvoiceLineNodes)
            {
                List<TradeLineItem> parseResultList = _parseTradeLineItem(subInvoiceLineNode, nsmgr, item.AssociatedDocument.LineID);
                resultList.AddRange(parseResultList);
            }

            return resultList;
        } // !_parseTradeLineItem()


        private static LegalOrganization _nodeAsLegalOrganization(XmlNode partyNode, string xpath, XmlNamespaceManager nsmgr = null)
        {
            if (partyNode == null)
            {
                return null;
            }

            XmlNode node = partyNode.SelectSingleNode(xpath, nsmgr);
            if (node == null)
            {
                return null;
            }

            var retval = new LegalOrganization()
            {
                ID = new GlobalID(XmlUtils.NodeAsCode<GlobalIDSchemeIdentifiers>(node, "cbc:CompanyID/@schemeID", nsmgr),
                                        XmlUtils.NodeAsString(node, "cbc:CompanyID", nsmgr)),
                TradingBusinessName = XmlUtils.NodeAsString(partyNode, "cac:PartyName/cbc:Name", nsmgr),
            };
            return retval;
        } // !_nodeAsLegalOrganization()


        private static Party _nodeAsParty(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
        {
            if (baseNode == null)
            {
                return null;
            }

            XmlNode node = baseNode.SelectSingleNode(xpath, nsmgr);
            if (node == null)
            {
                return null;
            }

            Party retval = _nodeAsAddressParty(node, $"{xpath}/cac:PostalAddress", nsmgr) ?? new Party();
            retval.ID = new GlobalID();
            retval.GlobalID = new GlobalID();
            // A seller can have several identifiers (BT-29), the class has room for two. SEPA is BT-90, not an identifier of the party.
            foreach (XmlNode idNode in node.SelectNodes("cac:PartyIdentification/cbc:ID[not(@schemeID='SEPA')]", nsmgr))
            {
                GlobalID id = new GlobalID(XmlUtils.NodeAsCode<GlobalIDSchemeIdentifiers>(idNode, "@schemeID", nsmgr), XmlUtils.NodeAsString(idNode, ".", nsmgr));
                bool isIdFree = String.IsNullOrWhiteSpace(retval.ID.ID);
                bool isGlobalIdFree = String.IsNullOrWhiteSpace(retval.GlobalID.ID);
                if (isGlobalIdFree && ((id.SchemeID == GlobalIDSchemeIdentifiers.GLN) || !isIdFree))
                {
                    retval.GlobalID = id;
                }
                else if (isIdFree)
                {
                    retval.ID = id;
                }
            }
            retval.Name = XmlUtils.NodeAsString(node, "cac:PartyLegalEntity/cbc:RegistrationName", nsmgr);
            retval.SpecifiedLegalOrganization = _nodeAsLegalOrganization(node, "cac:PartyLegalEntity", nsmgr);

            if (string.IsNullOrWhiteSpace(retval.Description))
            {
                retval.Description = XmlUtils.NodeAsString(node, "cac:PartyLegalEntity/cbc:CompanyLegalForm", nsmgr);
            }

            if (string.IsNullOrWhiteSpace(retval.ContactName))
            {
                retval.ContactName = null;
            }

            if (string.IsNullOrWhiteSpace(retval.AddressLine3))
            {
                retval.AddressLine3 = String.Empty;
            }

            if (string.IsNullOrWhiteSpace(retval.CountrySubdivisionName))
            {
                retval.CountrySubdivisionName = String.Empty;
            }

            if (string.IsNullOrWhiteSpace(retval.City))
            {
                retval.City = String.Empty;
            }

            if (string.IsNullOrWhiteSpace(retval.Postcode))
            {
                retval.Postcode = String.Empty;
            }

            if (string.IsNullOrWhiteSpace(retval.Street))
            {
                retval.Street = String.Empty;
            }

            return retval;
        } // !_nodeAsParty()


        private static Party _nodeAsAddressParty(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
        {
            if (baseNode == null)
            {
                return null;
            }

            XmlNode node = baseNode.SelectSingleNode(xpath, nsmgr);
            if (node == null)
            {
                return null;
            }

            Party retval = new Party()
            {
                Street = XmlUtils.NodeAsString(node, "cbc:StreetName", nsmgr),
                Street2 = XmlUtils.NodeAsString(node, "cbc:AdditionalStreetName", nsmgr),
                AddressLine3 = XmlUtils.NodeAsString(node, "cac:AddressLine/cbc:Line", nsmgr),
                City = XmlUtils.NodeAsString(node, "cbc:CityName", nsmgr),
                Postcode = XmlUtils.NodeAsString(node, "cbc:PostalZone", nsmgr),
                CountrySubdivisionName = XmlUtils.NodeAsString(node, "cbc:CountrySubentity", nsmgr),
                Country = XmlUtils.NodeAsCode<CountryCodes>(node, "cac:Country/cbc:IdentificationCode", nsmgr),
            };

            return retval;
        } // !_nodeAsAddressParty()


        private static BankAccount _nodeAsBankAccount(XmlNode baseNode, string xpath, XmlNamespaceManager nsmgr = null)
        {
            if (baseNode == null)
            {
                return null;
            }

            XmlNode node = baseNode.SelectSingleNode(xpath, nsmgr);
            if (node == null)
            {
                return null;
            }

            BankAccount retval = new BankAccount()
            {
                Name = XmlUtils.NodeAsString(node, "cbc:Name", nsmgr),
                IBAN = XmlUtils.NodeAsString(node, "cbc:ID", nsmgr),
                BIC = XmlUtils.NodeAsString(node, "cac:FinancialInstitutionBranch/cbc:ID", nsmgr, null),
                BankName = XmlUtils.NodeAsString(node, "cac:FinancialInstitutionBranch/cbc:Name", nsmgr, null),
                ID = String.Empty
            };

            return retval;
        } // !_nodeAsAddressParty()

        private static AdditionalReferencedDocument _getAdditionalReferencedDocument(XmlNode node, XmlNamespaceManager nsmgr)
        {
            return new AdditionalReferencedDocument
            {
                ID = XmlUtils.NodeAsString(node, "ram:IssuerAssignedID", nsmgr),
                TypeCode = XmlUtils.NodeAsCode<AdditionalReferencedDocumentTypeCode>(node, "ram:TypeCode", nsmgr),
                Name = XmlUtils.NodeAsString(node, "ram:Name", nsmgr),
                IssueDateTime = XmlUtils.NodeAsDateTime(node, "ram:FormattedIssueDateTime/qdt:DateTimeString", nsmgr),
                AttachmentBinaryObject = XmlUtils.NodeAsBytes(node, "ram:AttachmentBinaryObject", nsmgr),
                _MimeType = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject/@mimeCode", nsmgr),
                Filename = XmlUtils.NodeAsString(node, "ram:AttachmentBinaryObject/@filename", nsmgr),
                ReferenceTypeCode = XmlUtils.NodeAsCode<ReferenceTypeCodes>(node, "ram:ReferenceTypeCode", nsmgr)
            };
        }
    }
}
