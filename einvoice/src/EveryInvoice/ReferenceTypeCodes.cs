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
// Changed for EveryInvoice: added the missing codes of the EN 16931 code list 1.3.17. New members start at 10000, so that a number that was undefined in ZUGFeRD-csharp 18.0.1 is not one of them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// Sources:
    /// https://service.unece.org/trade/untdid/d21a/tred/tred1153.htm
    /// and
    /// https://www.xrepository.de/details/urn:xoev-de:kosit:codeliste:untdid.1153_3#version
    /// </summary>
    public enum ReferenceTypeCodes
    {
        /// <summary>
        /// Auftragsbestätigungsnummer
        /// </summary>
        AAA,

        /// <summary>
        /// Proforma-Rechnung
        /// </summary>
        AAB,

        /// <summary>
        /// Angebotsnummer
        /// </summary>
        AAG,

        /// <summary>
        /// Lieferauftragsnummer
        /// </summary>
        AAJ,

        /// <summary>
        /// Zeichnungsnummer
        /// </summary>
        AAL,

        /// <summary>
        /// Frachtbriefnummer
        /// </summary>
        AAM,

        /// <summary>
        /// Transportdokumenten-Nummer
        ///
        /// Referenz zu einem Transportdokument, vergeben vom Frachtführer oder seinem Agenten. (z.B.
        /// Paketdienst-Zustell-Nr.)
        /// </summary>
        AAS,

        /// <summary>
        /// Declarant's Customs identity number
        /// 
        /// Reference to the party whose posted bond or security is
        /// being declared in order to accept responsibility for a
        /// goods declaration and the applicable duties and taxes.
        /// </summary>
        ABP,

        /// <summary>
        /// Zollerklärungsnummer
        /// </summary>
        ABT,

        /// <summary>
        /// Vehicle licence number
        ///
        /// Number of the licence issued for a vehicle by an agency of government.
        /// </summary>
        ABZ,

        /// <summary>
        /// Projektspezifikationsnummer
        /// </summary>
        AER,

        /// <summary>
        /// Reklamationsummer
        /// </summary>
        AGG,

        /// <summary>
        /// Vereinbarungs-Nummer
        /// </summary>
        AJS,

        /// <summary>
        /// Vehicle Identification Number (VIN)
        ///
        /// The identification number which uniquely distinguishes one vehicle from another through the lifespan of the vehicle.
        /// </summary>
        AKG,

        /// <summary>
        /// Nummer einer Rücksendungsanzeige
        ///
        /// Referenznummer für eine Rücksendungsanzeige. (z.B. Retourennummer)
        /// </summary>
        ALQ,

        /// <summary>
        /// Wareneingangsmeldung-Nummer
        /// </summary>
        ALO,

        /// <summary>
        /// Bestandsberichtnr. Bei Inventurdifferenzen in Berechnung
        /// </summary>
        API,

        /// <summary>
        /// Referenznummer zum Abliefernachweis
        /// </summary>
        ASI,

        /// <summary>
        /// Inkasso-Referenz
        /// </summary>
        AUD,

        /// <summary>
        /// Net area supplier reference
        /// A reference identifying a supplier within a net area.
        /// </summary>
        AUT,

        /// <summary>
        /// Ursprungsbelegnummer
        /// </summary>
        AWR,

        /// <summary>
        /// Aktueller Anfangszählerstand
        /// (z.B. Kilometerstand eines Fahrzeugs)
        /// </summary>
        BA,

        /// <summary>
        /// Rahmenauftragsnummer
        /// </summary>
        BO,

        /// <summary>
        /// Vertragsnummer (Käufer)
        ///
        /// Referenznummer vergeben vom Käufer für einen Vertrag (z.B. Abkommennummer)
        /// </summary>
        BC,

        /// <summary>
        /// Gutschrift
        /// </summary>
        CD,

        /// <summary>
        /// Belastunganzeige
        /// </summary>
        DL,

        /// <summary>
        /// Lieferscheinnummer
        ///
        ///  Delivery note number
        /// </summary>
        DQ,

        /// <summary>
        /// Invoice document identifier
        /// [1334]
        /// Reference number to identify an invoice.
        /// </summary>
        IV,

        /// <summary>
        /// Zählernummer
        ///
        /// z.B. Zählpunktbezeichnung
        /// </summary>
        MG,

        /// <summary>
        /// Vorherige Rechnungsnummer
        /// </summary>
        OI,

        /// <summary>
        /// Order document identifier, buyer assigned
        /// [1022] 
        /// Identifier assigned by the buyer to an order.
        /// </summary>
        ON,

        /// <summary>
        /// Preisliste
        /// </summary>
        PL,

        /// <summary>
        /// Packlistennummer
        /// </summary>
        PK,

        /// <summary>
        /// Bestellantwort
        /// </summary>
        POR,

        /// <summary>
        /// Bestelländerung
        /// </summary>
        PP,

        /// <summary>
        /// Seriennummer
        /// </summary>
        SE,

        /// <summary>
        /// Transportauftragsnummer
        /// </summary>
        TIN,

        /// <summary>
        /// Auftragsnummer (Lieferant)
        /// </summary>
        VN,

        /// <summary>
        /// Documentary credit identifier
        /// </summary>
        AAC = 10000,

        /// <summary>
        /// Contract document addendum identifier
        /// </summary>
        AAD,

        /// <summary>
        /// Goods declaration number
        /// </summary>
        AAE,

        /// <summary>
        /// Debit card number
        /// </summary>
        AAF,

        /// <summary>
        /// Bank's batch interbank transaction reference number
        /// </summary>
        AAH,

        /// <summary>
        /// Bank's individual interbank transaction reference number
        /// </summary>
        AAI,

        /// <summary>
        /// Despatch advice number
        /// </summary>
        AAK,

        /// <summary>
        /// Delivery schedule number
        /// </summary>
        AAN,

        /// <summary>
        /// Consignment identifier, consignee assigned
        /// </summary>
        AAO,

        /// <summary>
        /// Partial shipment identifier
        /// </summary>
        AAP,

        /// <summary>
        /// Transport equipment identifier
        /// </summary>
        AAQ,

        /// <summary>
        /// Municipality assigned business registry number
        /// </summary>
        AAR,

        /// <summary>
        /// Master label number
        /// </summary>
        AAT,

        /// <summary>
        /// Despatch note document identifier
        /// </summary>
        AAU,

        /// <summary>
        /// Enquiry number
        /// </summary>
        AAV,

        /// <summary>
        /// Docket number
        /// </summary>
        AAW,

        /// <summary>
        /// Civil action number
        /// </summary>
        AAX,

        /// <summary>
        /// Carrier's agent reference number
        /// </summary>
        AAY,

        /// <summary>
        /// Standard Carrier Alpha Code (SCAC) number
        /// </summary>
        AAZ,

        /// <summary>
        /// Customs valuation decision number
        /// </summary>
        ABA,

        /// <summary>
        /// End use authorization number
        /// </summary>
        ABB,

        /// <summary>
        /// Anti-dumping case number
        /// </summary>
        ABC,

        /// <summary>
        /// Customs tariff number
        /// </summary>
        ABD,

        /// <summary>
        /// Declarant's reference number
        /// </summary>
        ABE,

        /// <summary>
        /// Repair estimate number
        /// </summary>
        ABF,

        /// <summary>
        /// Customs decision request number
        /// </summary>
        ABG,

        /// <summary>
        /// Sub-house bill of lading number
        /// </summary>
        ABH,

        /// <summary>
        /// Tax payment identifier
        /// </summary>
        ABI,

        /// <summary>
        /// Quota number
        /// </summary>
        ABJ,

        /// <summary>
        /// Transit (onward carriage) guarantee (bond) number
        /// </summary>
        ABK,

        /// <summary>
        /// Customs guarantee number
        /// </summary>
        ABL,

        /// <summary>
        /// Replacing part number
        /// </summary>
        ABM,

        /// <summary>
        /// Seller's catalogue number
        /// </summary>
        ABN,

        /// <summary>
        /// Originator's reference
        /// </summary>
        ABO,

        /// <summary>
        /// Importer reference number
        /// </summary>
        ABQ,

        /// <summary>
        /// Export clearance instruction reference number
        /// </summary>
        ABR,

        /// <summary>
        /// Import clearance instruction reference number
        /// </summary>
        ABS,

        /// <summary>
        /// Article number
        /// </summary>
        ABU,

        /// <summary>
        /// Intra-plant routing
        /// </summary>
        ABV,

        /// <summary>
        /// Stock keeping unit number
        /// </summary>
        ABW,

        /// <summary>
        /// Text Element Identifier deletion reference
        /// </summary>
        ABX,

        /// <summary>
        /// Allotment identification (Air)
        /// </summary>
        ABY,

        /// <summary>
        /// Air cargo transfer manifest
        /// </summary>
        AC,

        /// <summary>
        /// Cargo acceptance order reference number
        /// </summary>
        ACA,

        /// <summary>
        /// US government agency number
        /// </summary>
        ACB,

        /// <summary>
        /// Shipping unit identification
        /// </summary>
        ACC,

        /// <summary>
        /// Additional reference number
        /// </summary>
        ACD,

        /// <summary>
        /// Related document number
        /// </summary>
        ACE,

        /// <summary>
        /// Addressee reference
        /// </summary>
        ACF,

        /// <summary>
        /// ATA carnet number
        /// </summary>
        ACG,

        /// <summary>
        /// Packaging unit identification
        /// </summary>
        ACH,

        /// <summary>
        /// Outerpackaging unit identification
        /// </summary>
        ACI,

        /// <summary>
        /// Customer material specification number
        /// </summary>
        ACJ,

        /// <summary>
        /// Bank reference
        /// </summary>
        ACK,

        /// <summary>
        /// Principal reference number
        /// </summary>
        ACL,

        /// <summary>
        /// Collection advice document identifier
        /// </summary>
        ACN,

        /// <summary>
        /// Iron charge number
        /// </summary>
        ACO,

        /// <summary>
        /// Hot roll number
        /// </summary>
        ACP,

        /// <summary>
        /// Cold roll number
        /// </summary>
        ACQ,

        /// <summary>
        /// Railway wagon number
        /// </summary>
        ACR,

        /// <summary>
        /// Unique claims reference number of the sender
        /// </summary>
        ACT,

        /// <summary>
        /// Loss/event number
        /// </summary>
        ACU,

        /// <summary>
        /// Estimate order reference number
        /// </summary>
        ACV,

        /// <summary>
        /// Reference number to previous message
        /// </summary>
        ACW,

        /// <summary>
        /// Banker's acceptance
        /// </summary>
        ACX,

        /// <summary>
        /// Duty memo number
        /// </summary>
        ACY,

        /// <summary>
        /// Equipment transport charge number
        /// </summary>
        ACZ,

        /// <summary>
        /// Buyer's item number
        /// </summary>
        ADA,

        /// <summary>
        /// Matured certificate of deposit
        /// </summary>
        ADB,

        /// <summary>
        /// Loan
        /// </summary>
        ADC,

        /// <summary>
        /// Analysis number/test number
        /// </summary>
        ADD,

        /// <summary>
        /// Account number
        /// </summary>
        ADE,

        /// <summary>
        /// Treaty number
        /// </summary>
        ADF,

        /// <summary>
        /// Catastrophe number
        /// </summary>
        ADG,

        /// <summary>
        /// Bureau signing (statement reference)
        /// </summary>
        ADI,

        /// <summary>
        /// Company / syndicate reference 1
        /// </summary>
        ADJ,

        /// <summary>
        /// Company / syndicate reference 2
        /// </summary>
        ADK,

        /// <summary>
        /// Ordering customer consignment reference number
        /// </summary>
        ADL,

        /// <summary>
        /// Shipowner's authorization number
        /// </summary>
        ADM,

        /// <summary>
        /// Inland transport order number
        /// </summary>
        ADN,

        /// <summary>
        /// Container work order reference number
        /// </summary>
        ADO,

        /// <summary>
        /// Statement number
        /// </summary>
        ADP,

        /// <summary>
        /// Unique market reference
        /// </summary>
        ADQ,

        /// <summary>
        /// Group accounting
        /// </summary>
        ADT,

        /// <summary>
        /// Broker reference 1
        /// </summary>
        ADU,

        /// <summary>
        /// Broker reference 2
        /// </summary>
        ADV,

        /// <summary>
        /// Lloyd's claims office reference
        /// </summary>
        ADW,

        /// <summary>
        /// Secure delivery terms and conditions agreement reference
        /// </summary>
        ADX,

        /// <summary>
        /// Report number
        /// </summary>
        ADY,

        /// <summary>
        /// Trader account number
        /// </summary>
        ADZ,

        /// <summary>
        /// Authorization for expense (AFE) number
        /// </summary>
        AE,

        /// <summary>
        /// Government agency reference number
        /// </summary>
        AEA,

        /// <summary>
        /// Assembly number
        /// </summary>
        AEB,

        /// <summary>
        /// Symbol number
        /// </summary>
        AEC,

        /// <summary>
        /// Commodity number
        /// </summary>
        AED,

        /// <summary>
        /// Eur 1 certificate number
        /// </summary>
        AEE,

        /// <summary>
        /// Customer process specification number
        /// </summary>
        AEF,

        /// <summary>
        /// Customer specification number
        /// </summary>
        AEG,

        /// <summary>
        /// Applicable instructions or standards
        /// </summary>
        AEH,

        /// <summary>
        /// Registration number of previous Customs declaration
        /// </summary>
        AEI,

        /// <summary>
        /// Post-entry reference
        /// </summary>
        AEJ,

        /// <summary>
        /// Payment order number
        /// </summary>
        AEK,

        /// <summary>
        /// Delivery number (transport)
        /// </summary>
        AEL,

        /// <summary>
        /// Transport route
        /// </summary>
        AEM,

        /// <summary>
        /// Customer's unit inventory number
        /// </summary>
        AEN,

        /// <summary>
        /// Product reservation number
        /// </summary>
        AEO,

        /// <summary>
        /// Project number
        /// </summary>
        AEP,

        /// <summary>
        /// Drawing list number
        /// </summary>
        AEQ,

        /// <summary>
        /// Primary reference
        /// </summary>
        AES,

        /// <summary>
        /// Request for cancellation number
        /// </summary>
        AET,

        /// <summary>
        /// Supplier's control number
        /// </summary>
        AEU,

        /// <summary>
        /// Shipping note number
        /// </summary>
        AEV,

        /// <summary>
        /// Empty container bill number
        /// </summary>
        AEW,

        /// <summary>
        /// Non-negotiable maritime transport document number
        /// </summary>
        AEX,

        /// <summary>
        /// Substitute air waybill number
        /// </summary>
        AEY,

        /// <summary>
        /// Despatch note (post parcels) number
        /// </summary>
        AEZ,

        /// <summary>
        /// Airlines flight identification number
        /// </summary>
        AF,

        /// <summary>
        /// Through bill of lading number
        /// </summary>
        AFA,

        /// <summary>
        /// Cargo manifest number
        /// </summary>
        AFB,

        /// <summary>
        /// Bordereau number
        /// </summary>
        AFC,

        /// <summary>
        /// Customs item number
        /// </summary>
        AFD,

        /// <summary>
        /// Export Control Commodity number (ECCN)
        /// </summary>
        AFE,

        /// <summary>
        /// Marking/label reference
        /// </summary>
        AFF,

        /// <summary>
        /// Tariff number
        /// </summary>
        AFG,

        /// <summary>
        /// Replenishment purchase order number
        /// </summary>
        AFH,

        /// <summary>
        /// Immediate transportation no. for in bond movement
        /// </summary>
        AFI,

        /// <summary>
        /// Transportation exportation no. for in bond movement
        /// </summary>
        AFJ,

        /// <summary>
        /// Immediate exportation no. for in bond movement
        /// </summary>
        AFK,

        /// <summary>
        /// Associated invoices
        /// </summary>
        AFL,

        /// <summary>
        /// Secondary Customs reference
        /// </summary>
        AFM,

        /// <summary>
        /// Account party's reference
        /// </summary>
        AFN,

        /// <summary>
        /// Beneficiary's reference
        /// </summary>
        AFO,

        /// <summary>
        /// Second beneficiary's reference
        /// </summary>
        AFP,

        /// <summary>
        /// Applicant's bank reference
        /// </summary>
        AFQ,

        /// <summary>
        /// Issuing bank's reference
        /// </summary>
        AFR,

        /// <summary>
        /// Beneficiary's bank reference
        /// </summary>
        AFS,

        /// <summary>
        /// Direct payment valuation number
        /// </summary>
        AFT,

        /// <summary>
        /// Direct payment valuation request number
        /// </summary>
        AFU,

        /// <summary>
        /// Quantity valuation number
        /// </summary>
        AFV,

        /// <summary>
        /// Quantity valuation request number
        /// </summary>
        AFW,

        /// <summary>
        /// Bill of quantities number
        /// </summary>
        AFX,

        /// <summary>
        /// Payment valuation number
        /// </summary>
        AFY,

        /// <summary>
        /// Situation number
        /// </summary>
        AFZ,

        /// <summary>
        /// Agreement to pay number
        /// </summary>
        AGA,

        /// <summary>
        /// Contract party reference number
        /// </summary>
        AGB,

        /// <summary>
        /// Account party's bank reference
        /// </summary>
        AGC,

        /// <summary>
        /// Agent's bank reference
        /// </summary>
        AGD,

        /// <summary>
        /// Agent's reference
        /// </summary>
        AGE,

        /// <summary>
        /// Applicant's reference
        /// </summary>
        AGF,

        /// <summary>
        /// Credit rating agency's reference number
        /// </summary>
        AGH,

        /// <summary>
        /// Request number
        /// </summary>
        AGI,

        /// <summary>
        /// Single transaction sequence number
        /// </summary>
        AGJ,

        /// <summary>
        /// Application reference number
        /// </summary>
        AGK,

        /// <summary>
        /// Delivery verification certificate
        /// </summary>
        AGL,

        /// <summary>
        /// Number of temporary importation document
        /// </summary>
        AGM,

        /// <summary>
        /// Reference number quoted on statement
        /// </summary>
        AGN,

        /// <summary>
        /// Sender's reference to the original message
        /// </summary>
        AGO,

        /// <summary>
        /// Company issued equipment ID
        /// </summary>
        AGP,

        /// <summary>
        /// Domestic flight number
        /// </summary>
        AGQ,

        /// <summary>
        /// International flight number
        /// </summary>
        AGR,

        /// <summary>
        /// Employer identification number of service bureau
        /// </summary>
        AGS,

        /// <summary>
        /// Service group identification number
        /// </summary>
        AGT,

        /// <summary>
        /// Member number
        /// </summary>
        AGU,

        /// <summary>
        /// Previous member number
        /// </summary>
        AGV,

        /// <summary>
        /// Scheme/plan number
        /// </summary>
        AGW,

        /// <summary>
        /// Previous scheme/plan number
        /// </summary>
        AGX,

        /// <summary>
        /// Receiving party's member identification
        /// </summary>
        AGY,

        /// <summary>
        /// Payroll number
        /// </summary>
        AGZ,

        /// <summary>
        /// Packaging specification number
        /// </summary>
        AHA,

        /// <summary>
        /// Authority issued equipment identification
        /// </summary>
        AHB,

        /// <summary>
        /// Training flight number
        /// </summary>
        AHC,

        /// <summary>
        /// Fund code number
        /// </summary>
        AHD,

        /// <summary>
        /// Signal code number
        /// </summary>
        AHE,

        /// <summary>
        /// Major force program number
        /// </summary>
        AHF,

        /// <summary>
        /// Nomination number
        /// </summary>
        AHG,

        /// <summary>
        /// Laboratory registration number
        /// </summary>
        AHH,

        /// <summary>
        /// Transport contract reference number
        /// </summary>
        AHI,

        /// <summary>
        /// Payee's reference number
        /// </summary>
        AHJ,

        /// <summary>
        /// Payer's reference number
        /// </summary>
        AHK,

        /// <summary>
        /// Creditor's reference number
        /// </summary>
        AHL,

        /// <summary>
        /// Debtor's reference number
        /// </summary>
        AHM,

        /// <summary>
        /// Joint venture reference number
        /// </summary>
        AHN,

        /// <summary>
        /// Chamber of Commerce registration number
        /// </summary>
        AHO,

        /// <summary>
        /// Tax registration number
        /// </summary>
        AHP,

        /// <summary>
        /// Wool identification number
        /// </summary>
        AHQ,

        /// <summary>
        /// Wool tax reference number
        /// </summary>
        AHR,

        /// <summary>
        /// Meat processing establishment registration number
        /// </summary>
        AHS,

        /// <summary>
        /// Quarantine/treatment status reference number
        /// </summary>
        AHT,

        /// <summary>
        /// Request for quote number
        /// </summary>
        AHU,

        /// <summary>
        /// Manual processing authority number
        /// </summary>
        AHV,

        /// <summary>
        /// Rate note number
        /// </summary>
        AHX,

        /// <summary>
        /// Freight Forwarder number
        /// </summary>
        AHY,

        /// <summary>
        /// Customs release code
        /// </summary>
        AHZ,

        /// <summary>
        /// Compliance code number
        /// </summary>
        AIA,

        /// <summary>
        /// Department of transportation bond number
        /// </summary>
        AIB,

        /// <summary>
        /// Export establishment number
        /// </summary>
        AIC,

        /// <summary>
        /// Certificate of conformity
        /// </summary>
        AID,

        /// <summary>
        /// Ministerial certificate of homologation
        /// </summary>
        AIE,

        /// <summary>
        /// Previous delivery instruction number
        /// </summary>
        AIF,

        /// <summary>
        /// Passport number
        /// </summary>
        AIG,

        /// <summary>
        /// Common transaction reference number
        /// </summary>
        AIH,

        /// <summary>
        /// Bank's common transaction reference number
        /// </summary>
        AII,

        /// <summary>
        /// Customer's individual transaction reference number
        /// </summary>
        AIJ,

        /// <summary>
        /// Bank's individual transaction reference number
        /// </summary>
        AIK,

        /// <summary>
        /// Customer's common transaction reference number
        /// </summary>
        AIL,

        /// <summary>
        /// Individual transaction reference number
        /// </summary>
        AIM,

        /// <summary>
        /// Product sourcing agreement number
        /// </summary>
        AIN,

        /// <summary>
        /// Customs transhipment number
        /// </summary>
        AIO,

        /// <summary>
        /// Customs preference inquiry number
        /// </summary>
        AIP,

        /// <summary>
        /// Packing plant number
        /// </summary>
        AIQ,

        /// <summary>
        /// Original certificate number
        /// </summary>
        AIR,

        /// <summary>
        /// Processing plant number
        /// </summary>
        AIS,

        /// <summary>
        /// Slaughter plant number
        /// </summary>
        AIT,

        /// <summary>
        /// Charge card account number
        /// </summary>
        AIU,

        /// <summary>
        /// Event reference number
        /// </summary>
        AIV,

        /// <summary>
        /// Transport section reference number
        /// </summary>
        AIW,

        /// <summary>
        /// Referred product for mechanical analysis
        /// </summary>
        AIX,

        /// <summary>
        /// Referred product for chemical analysis
        /// </summary>
        AIY,

        /// <summary>
        /// Consolidated invoice number
        /// </summary>
        AIZ,

        /// <summary>
        /// Part reference indicator in a drawing
        /// </summary>
        AJA,

        /// <summary>
        /// U.S. Code of Federal Regulations (CFR)
        /// </summary>
        AJB,

        /// <summary>
        /// Purchasing activity clause number
        /// </summary>
        AJC,

        /// <summary>
        /// U.S. Defense Federal Acquisition Regulation Supplement
        /// </summary>
        AJD,

        /// <summary>
        /// Agency clause number
        /// </summary>
        AJE,

        /// <summary>
        /// Circular publication number
        /// </summary>
        AJF,

        /// <summary>
        /// U.S. Federal Acquisition Regulation
        /// </summary>
        AJG,

        /// <summary>
        /// U.S. General Services Administration Regulation
        /// </summary>
        AJH,

        /// <summary>
        /// U.S. Federal Information Resources Management Regulation
        /// </summary>
        AJI,

        /// <summary>
        /// Paragraph
        /// </summary>
        AJJ,

        /// <summary>
        /// Special instructions number
        /// </summary>
        AJK,

        /// <summary>
        /// Site specific procedures, terms, and conditions number
        /// </summary>
        AJL,

        /// <summary>
        /// Master solicitation procedures, terms, and conditions
        /// </summary>
        AJM,

        /// <summary>
        /// U.S. Department of Veterans Affairs Acquisition Regulation
        /// </summary>
        AJN,

        /// <summary>
        /// Military Interdepartmental Purchase Request (MIPR) number
        /// </summary>
        AJO,

        /// <summary>
        /// Foreign military sales number
        /// </summary>
        AJP,

        /// <summary>
        /// Defense priorities allocation system priority rating
        /// </summary>
        AJQ,

        /// <summary>
        /// Wage determination number
        /// </summary>
        AJR,

        /// <summary>
        /// Standard Industry Classification (SIC) number
        /// </summary>
        AJT,

        /// <summary>
        /// End item number
        /// </summary>
        AJU,

        /// <summary>
        /// Federal supply schedule item number
        /// </summary>
        AJV,

        /// <summary>
        /// Technical document number
        /// </summary>
        AJW,

        /// <summary>
        /// Technical order number
        /// </summary>
        AJX,

        /// <summary>
        /// Suffix
        /// </summary>
        AJY,

        /// <summary>
        /// Transportation account number
        /// </summary>
        AJZ,

        /// <summary>
        /// Container disposition order reference number
        /// </summary>
        AKA,

        /// <summary>
        /// Container prefix
        /// </summary>
        AKB,

        /// <summary>
        /// Transport equipment return reference
        /// </summary>
        AKC,

        /// <summary>
        /// Transport equipment survey reference
        /// </summary>
        AKD,

        /// <summary>
        /// Transport equipment survey report number
        /// </summary>
        AKE,

        /// <summary>
        /// Transport equipment stuffing order
        /// </summary>
        AKF,

        /// <summary>
        /// Government bill of lading
        /// </summary>
        AKH,

        /// <summary>
        /// Ordering customer's second reference number
        /// </summary>
        AKI,

        /// <summary>
        /// Direct debit reference
        /// </summary>
        AKJ,

        /// <summary>
        /// Meter reading at the beginning of the delivery
        /// </summary>
        AKK,

        /// <summary>
        /// Meter reading at the end of delivery
        /// </summary>
        AKL,

        /// <summary>
        /// Replenishment purchase order range start number
        /// </summary>
        AKM,

        /// <summary>
        /// Third bank's reference
        /// </summary>
        AKN,

        /// <summary>
        /// Action authorization number
        /// </summary>
        AKO,

        /// <summary>
        /// Appropriation number
        /// </summary>
        AKP,

        /// <summary>
        /// Product change authority number
        /// </summary>
        AKQ,

        /// <summary>
        /// General cargo consignment reference number
        /// </summary>
        AKR,

        /// <summary>
        /// Catalogue sequence number
        /// </summary>
        AKS,

        /// <summary>
        /// Forwarding order number
        /// </summary>
        AKT,

        /// <summary>
        /// Transport equipment survey reference number
        /// </summary>
        AKU,

        /// <summary>
        /// Lease contract reference
        /// </summary>
        AKV,

        /// <summary>
        /// Transport costs reference number
        /// </summary>
        AKW,

        /// <summary>
        /// Transport equipment stripping order
        /// </summary>
        AKX,

        /// <summary>
        /// Prior policy number
        /// </summary>
        AKY,

        /// <summary>
        /// Policy number
        /// </summary>
        AKZ,

        /// <summary>
        /// Procurement budget number
        /// </summary>
        ALA,

        /// <summary>
        /// Domestic inventory management code
        /// </summary>
        ALB,

        /// <summary>
        /// Customer reference number assigned to previous balance of
        /// </summary>
        ALC,

        /// <summary>
        /// Previous credit advice reference number
        /// </summary>
        ALD,

        /// <summary>
        /// Reporting form number
        /// </summary>
        ALE,

        /// <summary>
        /// Authorization number for exception to dangerous goods
        /// </summary>
        ALF,

        /// <summary>
        /// Dangerous goods security number
        /// </summary>
        ALG,

        /// <summary>
        /// Dangerous goods transport licence number
        /// </summary>
        ALH,

        /// <summary>
        /// Previous rental agreement number
        /// </summary>
        ALI,

        /// <summary>
        /// Next rental agreement reason number
        /// </summary>
        ALJ,

        /// <summary>
        /// Consignee's invoice number
        /// </summary>
        ALK,

        /// <summary>
        /// Message batch number
        /// </summary>
        ALL,

        /// <summary>
        /// Previous delivery schedule number
        /// </summary>
        ALM,

        /// <summary>
        /// Physical inventory recount reference number
        /// </summary>
        ALN,

        /// <summary>
        /// Returnable container reference number
        /// </summary>
        ALP,

        /// <summary>
        /// Sales forecast number
        /// </summary>
        ALR,

        /// <summary>
        /// Sales report number
        /// </summary>
        ALS,

        /// <summary>
        /// Previous tax control number
        /// </summary>
        ALT,

        /// <summary>
        /// AGERD (Aerospace Ground Equipment Requirement Data) number
        /// </summary>
        ALU,

        /// <summary>
        /// Registered capital reference
        /// </summary>
        ALV,

        /// <summary>
        /// Standard number of inspection document
        /// </summary>
        ALW,

        /// <summary>
        /// Model
        /// </summary>
        ALX,

        /// <summary>
        /// Financial management reference
        /// </summary>
        ALY,

        /// <summary>
        /// NOTIfication for COLlection number (NOTICOL)
        /// </summary>
        ALZ,

        /// <summary>
        /// Previous request for metered reading reference number
        /// </summary>
        AMA,

        /// <summary>
        /// Next rental agreement number
        /// </summary>
        AMB,

        /// <summary>
        /// Reference number of a request for metered reading
        /// </summary>
        AMC,

        /// <summary>
        /// Hastening number
        /// </summary>
        AMD,

        /// <summary>
        /// Repair data request number
        /// </summary>
        AME,

        /// <summary>
        /// Consumption data request number
        /// </summary>
        AMF,

        /// <summary>
        /// Profile number
        /// </summary>
        AMG,

        /// <summary>
        /// Case number
        /// </summary>
        AMH,

        /// <summary>
        /// Government quality assurance and control level Number
        /// </summary>
        AMI,

        /// <summary>
        /// Payment plan reference
        /// </summary>
        AMJ,

        /// <summary>
        /// Replaced meter unit number
        /// </summary>
        AMK,

        /// <summary>
        /// Replenishment purchase order range end number
        /// </summary>
        AML,

        /// <summary>
        /// Insurer assigned reference number
        /// </summary>
        AMM,

        /// <summary>
        /// Canadian excise entry number
        /// </summary>
        AMN,

        /// <summary>
        /// Premium rate table
        /// </summary>
        AMO,

        /// <summary>
        /// Advise through bank's reference
        /// </summary>
        AMP,

        /// <summary>
        /// US, Department of Transportation bond surety code
        /// </summary>
        AMQ,

        /// <summary>
        /// US, Food and Drug Administration establishment indicator
        /// </summary>
        AMR,

        /// <summary>
        /// US, Federal Communications Commission (FCC) import
        /// </summary>
        AMS,

        /// <summary>
        /// Goods and Services Tax identification number
        /// </summary>
        AMT,

        /// <summary>
        /// Integrated logistic support cross reference number
        /// </summary>
        AMU,

        /// <summary>
        /// Department number
        /// </summary>
        AMV,

        /// <summary>
        /// Buyer's catalogue number
        /// </summary>
        AMW,

        /// <summary>
        /// Financial settlement party's reference number
        /// </summary>
        AMX,

        /// <summary>
        /// Standard's version number
        /// </summary>
        AMY,

        /// <summary>
        /// Pipeline number
        /// </summary>
        AMZ,

        /// <summary>
        /// Account servicing bank's reference number
        /// </summary>
        ANA,

        /// <summary>
        /// Completed units payment request reference
        /// </summary>
        ANB,

        /// <summary>
        /// Payment in advance request reference
        /// </summary>
        ANC,

        /// <summary>
        /// Parent file
        /// </summary>
        AND,

        /// <summary>
        /// Sub file
        /// </summary>
        ANE,

        /// <summary>
        /// CAD file layer convention
        /// </summary>
        ANF,

        /// <summary>
        /// Technical regulation
        /// </summary>
        ANG,

        /// <summary>
        /// Plot file
        /// </summary>
        ANH,

        /// <summary>
        /// File conversion journal
        /// </summary>
        ANI,

        /// <summary>
        /// Authorization number
        /// </summary>
        ANJ,

        /// <summary>
        /// Reference number assigned by third party
        /// </summary>
        ANK,

        /// <summary>
        /// Deposit reference number
        /// </summary>
        ANL,

        /// <summary>
        /// Named bank's reference
        /// </summary>
        ANM,

        /// <summary>
        /// Drawee's reference
        /// </summary>
        ANN,

        /// <summary>
        /// Case of need party's reference
        /// </summary>
        ANO,

        /// <summary>
        /// Collecting bank's reference
        /// </summary>
        ANP,

        /// <summary>
        /// Remitting bank's reference
        /// </summary>
        ANQ,

        /// <summary>
        /// Principal's bank reference
        /// </summary>
        ANR,

        /// <summary>
        /// Presenting bank's reference
        /// </summary>
        ANS,

        /// <summary>
        /// Consignee's reference
        /// </summary>
        ANT,

        /// <summary>
        /// Financial transaction reference number
        /// </summary>
        ANU,

        /// <summary>
        /// Credit reference number
        /// </summary>
        ANV,

        /// <summary>
        /// Receiving bank's authorization number
        /// </summary>
        ANW,

        /// <summary>
        /// Clearing reference
        /// </summary>
        ANX,

        /// <summary>
        /// Sending bank's reference number
        /// </summary>
        ANY,

        /// <summary>
        /// Documentary payment reference
        /// </summary>
        AOA,

        /// <summary>
        /// Accounting file reference
        /// </summary>
        AOD,

        /// <summary>
        /// Sender's file reference number
        /// </summary>
        AOE,

        /// <summary>
        /// Receiver's file reference number
        /// </summary>
        AOF,

        /// <summary>
        /// Source document internal reference
        /// </summary>
        AOG,

        /// <summary>
        /// Principal's reference
        /// </summary>
        AOH,

        /// <summary>
        /// Debit reference number
        /// </summary>
        AOI,

        /// <summary>
        /// Calendar
        /// </summary>
        AOJ,

        /// <summary>
        /// Work shift
        /// </summary>
        AOK,

        /// <summary>
        /// Work breakdown structure
        /// </summary>
        AOL,

        /// <summary>
        /// Organisation breakdown structure
        /// </summary>
        AOM,

        /// <summary>
        /// Work task charge number
        /// </summary>
        AON,

        /// <summary>
        /// Functional work group
        /// </summary>
        AOO,

        /// <summary>
        /// Work team
        /// </summary>
        AOP,

        /// <summary>
        /// Department
        /// </summary>
        AOQ,

        /// <summary>
        /// Statement of work
        /// </summary>
        AOR,

        /// <summary>
        /// Work package
        /// </summary>
        AOS,

        /// <summary>
        /// Planning package
        /// </summary>
        AOT,

        /// <summary>
        /// Cost account
        /// </summary>
        AOU,

        /// <summary>
        /// Work order
        /// </summary>
        AOV,

        /// <summary>
        /// Transportation Control Number (TCN)
        /// </summary>
        AOW,

        /// <summary>
        /// Constraint notation
        /// </summary>
        AOX,

        /// <summary>
        /// ETERMS reference
        /// </summary>
        AOY,

        /// <summary>
        /// Implementation version number
        /// </summary>
        AOZ,

        /// <summary>
        /// Accounts receivable number
        /// </summary>
        AP,

        /// <summary>
        /// Incorporated legal reference
        /// </summary>
        APA,

        /// <summary>
        /// Payment instalment reference number
        /// </summary>
        APB,

        /// <summary>
        /// Equipment owner reference number
        /// </summary>
        APC,

        /// <summary>
        /// Cedent's claim number
        /// </summary>
        APD,

        /// <summary>
        /// Reinsurer's claim number
        /// </summary>
        APE,

        /// <summary>
        /// Price/sales catalogue response reference number
        /// </summary>
        APF,

        /// <summary>
        /// General purpose message reference number
        /// </summary>
        APG,

        /// <summary>
        /// Invoicing data sheet reference number
        /// </summary>
        APH,

        /// <summary>
        /// Ceiling formula reference number
        /// </summary>
        APJ,

        /// <summary>
        /// Price variation formula reference number
        /// </summary>
        APK,

        /// <summary>
        /// Reference to account servicing bank's message
        /// </summary>
        APL,

        /// <summary>
        /// Party sequence number
        /// </summary>
        APM,

        /// <summary>
        /// Purchaser's request reference
        /// </summary>
        APN,

        /// <summary>
        /// Contractor request reference
        /// </summary>
        APO,

        /// <summary>
        /// Accident reference number
        /// </summary>
        APP,

        /// <summary>
        /// Commercial account summary reference number
        /// </summary>
        APQ,

        /// <summary>
        /// Contract breakdown reference
        /// </summary>
        APR,

        /// <summary>
        /// Contractor registration number
        /// </summary>
        APS,

        /// <summary>
        /// Applicable coefficient identification number
        /// </summary>
        APT,

        /// <summary>
        /// Special budget account number
        /// </summary>
        APU,

        /// <summary>
        /// Authorisation for repair reference
        /// </summary>
        APV,

        /// <summary>
        /// Manufacturer defined repair rates reference
        /// </summary>
        APW,

        /// <summary>
        /// Original submitter log number
        /// </summary>
        APX,

        /// <summary>
        /// Original submitter, parent Data Maintenance Request (DMR)
        /// </summary>
        APY,

        /// <summary>
        /// Original submitter, child Data Maintenance Request (DMR)
        /// </summary>
        APZ,

        /// <summary>
        /// Entry point assessment log number
        /// </summary>
        AQA,

        /// <summary>
        /// Entry point assessment log number, parent DMR
        /// </summary>
        AQB,

        /// <summary>
        /// Entry point assessment log number, child DMR
        /// </summary>
        AQC,

        /// <summary>
        /// Data structure tag
        /// </summary>
        AQD,

        /// <summary>
        /// Central secretariat log number
        /// </summary>
        AQE,

        /// <summary>
        /// Central secretariat log number, parent Data Maintenance
        /// </summary>
        AQF,

        /// <summary>
        /// Central secretariat log number, child Data Maintenance
        /// </summary>
        AQG,

        /// <summary>
        /// International assessment log number
        /// </summary>
        AQH,

        /// <summary>
        /// International assessment log number, parent Data
        /// </summary>
        AQI,

        /// <summary>
        /// International assessment log number, child Data Maintenance
        /// </summary>
        AQJ,

        /// <summary>
        /// Status report number
        /// </summary>
        AQK,

        /// <summary>
        /// Message design group number
        /// </summary>
        AQL,

        /// <summary>
        /// US Customs Service (USCS) entry code
        /// </summary>
        AQM,

        /// <summary>
        /// Beginning job sequence number
        /// </summary>
        AQN,

        /// <summary>
        /// Sender's clause number
        /// </summary>
        AQO,

        /// <summary>
        /// Dun and Bradstreet Canada's 8 digit Standard Industrial
        /// </summary>
        AQP,

        /// <summary>
        /// Activite Principale Exercee (APE) identifier
        /// </summary>
        AQQ,

        /// <summary>
        /// Dun and Bradstreet US 8 digit Standard Industrial
        /// </summary>
        AQR,

        /// <summary>
        /// Nomenclature Activity Classification Economy (NACE)
        /// </summary>
        AQS,

        /// <summary>
        /// Norme Activite Francaise (NAF) identifier
        /// </summary>
        AQT,

        /// <summary>
        /// Registered contractor activity type
        /// </summary>
        AQU,

        /// <summary>
        /// Statistic Bundes Amt (SBA) identifier
        /// </summary>
        AQV,

        /// <summary>
        /// State or province assigned entity identification
        /// </summary>
        AQW,

        /// <summary>
        /// Institute of Security and Future Market Development (ISFMD)
        /// </summary>
        AQX,

        /// <summary>
        /// File identification number
        /// </summary>
        AQY,

        /// <summary>
        /// Bankruptcy procedure number
        /// </summary>
        AQZ,

        /// <summary>
        /// National government business identification number
        /// </summary>
        ARA,

        /// <summary>
        /// Prior Data Universal Number System (DUNS) number
        /// </summary>
        ARB,

        /// <summary>
        /// Companies Registry Office (CRO) number
        /// </summary>
        ARC,

        /// <summary>
        /// Costa Rican judicial number
        /// </summary>
        ARD,

        /// <summary>
        /// Numero de Identificacion Tributaria (NIT)
        /// </summary>
        ARE,

        /// <summary>
        /// Patron number
        /// </summary>
        ARF,

        /// <summary>
        /// Registro Informacion Fiscal (RIF) number
        /// </summary>
        ARG,

        /// <summary>
        /// Registro Unico de Contribuyente (RUC) number
        /// </summary>
        ARH,

        /// <summary>
        /// Tokyo SHOKO Research (TSR) business identifier
        /// </summary>
        ARI,

        /// <summary>
        /// Personal identity card number
        /// </summary>
        ARJ,

        /// <summary>
        /// Systeme Informatique pour le Repertoire des ENtreprises
        /// </summary>
        ARK,

        /// <summary>
        /// Systeme Informatique pour le Repertoire des ETablissements
        /// </summary>
        ARL,

        /// <summary>
        /// Publication issue number
        /// </summary>
        ARM,

        /// <summary>
        /// Original filing number
        /// </summary>
        ARN,

        /// <summary>
        /// Document page identifier
        /// </summary>
        ARO,

        /// <summary>
        /// Public filing registration number
        /// </summary>
        ARP,

        /// <summary>
        /// Regiristo Federal de Contribuyentes
        /// </summary>
        ARQ,

        /// <summary>
        /// Social security number
        /// </summary>
        ARR,

        /// <summary>
        /// Document volume number
        /// </summary>
        ARS,

        /// <summary>
        /// Book number
        /// </summary>
        ART,

        /// <summary>
        /// Stock exchange company identifier
        /// </summary>
        ARU,

        /// <summary>
        /// Imputation account
        /// </summary>
        ARV,

        /// <summary>
        /// Financial phase reference
        /// </summary>
        ARW,

        /// <summary>
        /// Technical phase reference
        /// </summary>
        ARX,

        /// <summary>
        /// Prior contractor registration number
        /// </summary>
        ARY,

        /// <summary>
        /// Stock adjustment number
        /// </summary>
        ARZ,

        /// <summary>
        /// Dispensation reference
        /// </summary>
        ASA,

        /// <summary>
        /// Investment reference number
        /// </summary>
        ASB,

        /// <summary>
        /// Assuming company
        /// </summary>
        ASC,

        /// <summary>
        /// Budget chapter
        /// </summary>
        ASD,

        /// <summary>
        /// Duty free products security number
        /// </summary>
        ASE,

        /// <summary>
        /// Duty free products receipt authorisation number
        /// </summary>
        ASF,

        /// <summary>
        /// Party information message reference
        /// </summary>
        ASG,

        /// <summary>
        /// Formal statement reference
        /// </summary>
        ASH,

        /// <summary>
        /// Supplier's credit claim reference number
        /// </summary>
        ASJ,

        /// <summary>
        /// Picture of actual product
        /// </summary>
        ASK,

        /// <summary>
        /// Picture of a generic product
        /// </summary>
        ASL,

        /// <summary>
        /// Trading partner identification number
        /// </summary>
        ASM,

        /// <summary>
        /// Prior trading partner identification number
        /// </summary>
        ASN,

        /// <summary>
        /// Password
        /// </summary>
        ASO,

        /// <summary>
        /// Formal report number
        /// </summary>
        ASP,

        /// <summary>
        /// Fund account number
        /// </summary>
        ASQ,

        /// <summary>
        /// Safe custody number
        /// </summary>
        ASR,

        /// <summary>
        /// Master account number
        /// </summary>
        ASS,

        /// <summary>
        /// Group reference number
        /// </summary>
        AST,

        /// <summary>
        /// Accounting transmission number
        /// </summary>
        ASU,

        /// <summary>
        /// Product data file number
        /// </summary>
        ASV,

        /// <summary>
        /// Cadastro Geral do Contribuinte (CGC)
        /// </summary>
        ASW,

        /// <summary>
        /// Foreign resident identification number
        /// </summary>
        ASX,

        /// <summary>
        /// CD-ROM
        /// </summary>
        ASY,

        /// <summary>
        /// Physical medium
        /// </summary>
        ASZ,

        /// <summary>
        /// Financial cancellation reference number
        /// </summary>
        ATA,

        /// <summary>
        /// Purchase for export Customs agreement number
        /// </summary>
        ATB,

        /// <summary>
        /// Judgment number
        /// </summary>
        ATC,

        /// <summary>
        /// Secretariat number
        /// </summary>
        ATD,

        /// <summary>
        /// Previous banking status message reference
        /// </summary>
        ATE,

        /// <summary>
        /// Last received banking status message reference
        /// </summary>
        ATF,

        /// <summary>
        /// Bank's documentary procedure reference
        /// </summary>
        ATG,

        /// <summary>
        /// Customer's documentary procedure reference
        /// </summary>
        ATH,

        /// <summary>
        /// Safe deposit box number
        /// </summary>
        ATI,

        /// <summary>
        /// Receiving Bankgiro number
        /// </summary>
        ATJ,

        /// <summary>
        /// Sending Bankgiro number
        /// </summary>
        ATK,

        /// <summary>
        /// Bankgiro reference
        /// </summary>
        ATL,

        /// <summary>
        /// Guarantee number
        /// </summary>
        ATM,

        /// <summary>
        /// Collection instrument number
        /// </summary>
        ATN,

        /// <summary>
        /// Converted Postgiro number
        /// </summary>
        ATO,

        /// <summary>
        /// Cost centre alignment number
        /// </summary>
        ATP,

        /// <summary>
        /// Kamer Van Koophandel (KVK) number
        /// </summary>
        ATQ,

        /// <summary>
        /// Institut Belgo-Luxembourgeois de Codification (IBLC) number
        /// </summary>
        ATR,

        /// <summary>
        /// External object reference
        /// </summary>
        ATS,

        /// <summary>
        /// Exceptional transport authorisation number
        /// </summary>
        ATT,

        /// <summary>
        /// Clave Unica de Identificacion Tributaria (CUIT)
        /// </summary>
        ATU,

        /// <summary>
        /// Registro Unico Tributario (RUT)
        /// </summary>
        ATV,

        /// <summary>
        /// Flat rack container bundle identification number
        /// </summary>
        ATW,

        /// <summary>
        /// Transport equipment acceptance order reference
        /// </summary>
        ATX,

        /// <summary>
        /// Transport equipment release order reference
        /// </summary>
        ATY,

        /// <summary>
        /// Ship's stay reference number
        /// </summary>
        ATZ,

        /// <summary>
        /// Authorization to meet competition number
        /// </summary>
        AU,

        /// <summary>
        /// Place of positioning reference
        /// </summary>
        AUA,

        /// <summary>
        /// Party reference
        /// </summary>
        AUB,

        /// <summary>
        /// Issued prescription identification
        /// </summary>
        AUC,

        /// <summary>
        /// Travel service
        /// </summary>
        AUE,

        /// <summary>
        /// Consignment stock contract
        /// </summary>
        AUF,

        /// <summary>
        /// Importer's letter of credit reference
        /// </summary>
        AUG,

        /// <summary>
        /// Performed prescription identification
        /// </summary>
        AUH,

        /// <summary>
        /// Image reference
        /// </summary>
        AUI,

        /// <summary>
        /// Proposed purchase order reference number
        /// </summary>
        AUJ,

        /// <summary>
        /// Application for financial support reference number
        /// </summary>
        AUK,

        /// <summary>
        /// Manufacturing quality agreement number
        /// </summary>
        AUL,

        /// <summary>
        /// Software editor reference
        /// </summary>
        AUM,

        /// <summary>
        /// Software reference
        /// </summary>
        AUN,

        /// <summary>
        /// Software quality reference
        /// </summary>
        AUO,

        /// <summary>
        /// Consolidated orders' reference
        /// </summary>
        AUP,

        /// <summary>
        /// Customs binding ruling number
        /// </summary>
        AUQ,

        /// <summary>
        /// Customs non-binding ruling number
        /// </summary>
        AUR,

        /// <summary>
        /// Delivery route reference
        /// </summary>
        AUS,

        /// <summary>
        /// Time series reference
        /// </summary>
        AUU,

        /// <summary>
        /// Connecting point to central grid
        /// </summary>
        AUV,

        /// <summary>
        /// Marketing plan identification number (MPIN)
        /// </summary>
        AUW,

        /// <summary>
        /// Entity reference number, previous
        /// </summary>
        AUX,

        /// <summary>
        /// International Standard Industrial Classification (ISIC)
        /// </summary>
        AUY,

        /// <summary>
        /// Customs pre-approval ruling number
        /// </summary>
        AUZ,

        /// <summary>
        /// Account payable number
        /// </summary>
        AV,

        /// <summary>
        /// First financial institution's transaction reference
        /// </summary>
        AVA,

        /// <summary>
        /// Product characteristics directory
        /// </summary>
        AVB,

        /// <summary>
        /// Supplier's customer reference number
        /// </summary>
        AVC,

        /// <summary>
        /// Inventory report request number
        /// </summary>
        AVD,

        /// <summary>
        /// Metering point
        /// </summary>
        AVE,

        /// <summary>
        /// Passenger reservation number
        /// </summary>
        AVF,

        /// <summary>
        /// Slaughterhouse approval number
        /// </summary>
        AVG,

        /// <summary>
        /// Meat cutting plant approval number
        /// </summary>
        AVH,

        /// <summary>
        /// Customer travel service identifier
        /// </summary>
        AVI,

        /// <summary>
        /// Export control classification number
        /// </summary>
        AVJ,

        /// <summary>
        /// Broker reference 3
        /// </summary>
        AVK,

        /// <summary>
        /// Consignment information
        /// </summary>
        AVL,

        /// <summary>
        /// Goods item information
        /// </summary>
        AVM,

        /// <summary>
        /// Dangerous Goods information
        /// </summary>
        AVN,

        /// <summary>
        /// Pilotage services exemption number
        /// </summary>
        AVO,

        /// <summary>
        /// Person registration number
        /// </summary>
        AVP,

        /// <summary>
        /// Place of packing approval number
        /// </summary>
        AVQ,

        /// <summary>
        /// Original Mandate Reference
        /// </summary>
        AVR,

        /// <summary>
        /// Mandate Reference
        /// </summary>
        AVS,

        /// <summary>
        /// Reservation station indentifier
        /// </summary>
        AVT,

        /// <summary>
        /// Unique goods shipment identifier
        /// </summary>
        AVU,

        /// <summary>
        /// Framework Agreement Number
        /// </summary>
        AVV,

        /// <summary>
        /// Hash value
        /// </summary>
        AVW,

        /// <summary>
        /// Movement reference number
        /// </summary>
        AVX,

        /// <summary>
        /// Economic Operators Registration and Identification Number
        /// </summary>
        AVY,

        /// <summary>
        /// Local Reference Number
        /// </summary>
        AVZ,

        /// <summary>
        /// Rate code number
        /// </summary>
        AWA,

        /// <summary>
        /// Air waybill number
        /// </summary>
        AWB,

        /// <summary>
        /// Documentary credit amendment number
        /// </summary>
        AWC,

        /// <summary>
        /// Advising bank's reference
        /// </summary>
        AWD,

        /// <summary>
        /// Cost centre
        /// </summary>
        AWE,

        /// <summary>
        /// Work item quantity determination
        /// </summary>
        AWF,

        /// <summary>
        /// Internal data process number
        /// </summary>
        AWG,

        /// <summary>
        /// Category of work reference
        /// </summary>
        AWH,

        /// <summary>
        /// Policy form number
        /// </summary>
        AWI,

        /// <summary>
        /// Net area
        /// </summary>
        AWJ,

        /// <summary>
        /// Service provider
        /// </summary>
        AWK,

        /// <summary>
        /// Error position
        /// </summary>
        AWL,

        /// <summary>
        /// Service category reference
        /// </summary>
        AWM,

        /// <summary>
        /// Connected location
        /// </summary>
        AWN,

        /// <summary>
        /// Related party
        /// </summary>
        AWO,

        /// <summary>
        /// Latest accounting entry record reference
        /// </summary>
        AWP,

        /// <summary>
        /// Accounting entry
        /// </summary>
        AWQ,

        /// <summary>
        /// Hygienic Certificate number, national
        /// </summary>
        AWS,

        /// <summary>
        /// Administrative Reference Code
        /// </summary>
        AWT,

        /// <summary>
        /// Pick-up sheet number
        /// </summary>
        AWU,

        /// <summary>
        /// Phone number
        /// </summary>
        AWV,

        /// <summary>
        /// Buyer's fund number
        /// </summary>
        AWW,

        /// <summary>
        /// Company trading account number
        /// </summary>
        AWX,

        /// <summary>
        /// Reserved goods identifier
        /// </summary>
        AWY,

        /// <summary>
        /// Handling and movement reference number
        /// </summary>
        AWZ,

        /// <summary>
        /// Instruction to despatch reference number
        /// </summary>
        AXA,

        /// <summary>
        /// Instruction for returns number
        /// </summary>
        AXB,

        /// <summary>
        /// Metered services consumption report number
        /// </summary>
        AXC,

        /// <summary>
        /// Order status enquiry number
        /// </summary>
        AXD,

        /// <summary>
        /// Firm booking reference number
        /// </summary>
        AXE,

        /// <summary>
        /// Product inquiry number
        /// </summary>
        AXF,

        /// <summary>
        /// Split delivery number
        /// </summary>
        AXG,

        /// <summary>
        /// Service relation number
        /// </summary>
        AXH,

        /// <summary>
        /// Serial shipping container code
        /// </summary>
        AXI,

        /// <summary>
        /// Test specification number
        /// </summary>
        AXJ,

        /// <summary>
        /// Transport status report number
        /// </summary>
        AXK,

        /// <summary>
        /// Tooling contract number
        /// </summary>
        AXL,

        /// <summary>
        /// Formula reference number
        /// </summary>
        AXM,

        /// <summary>
        /// Pre-agreement number
        /// </summary>
        AXN,

        /// <summary>
        /// Product certification number
        /// </summary>
        AXO,

        /// <summary>
        /// Consignment contract number
        /// </summary>
        AXP,

        /// <summary>
        /// Product specification reference number
        /// </summary>
        AXQ,

        /// <summary>
        /// Payroll deduction advice reference
        /// </summary>
        AXR,

        /// <summary>
        /// TRACES party identification
        /// </summary>
        AXS,

        /// <summary>
        /// Block Stowage Reference
        /// </summary>
        AXU,

        /// <summary>
        /// Bid number
        /// </summary>
        BD,

        /// <summary>
        /// Beginning meter reading estimated
        /// </summary>
        BE,

        /// <summary>
        /// House bill of lading number
        /// </summary>
        BH,

        /// <summary>
        /// Bill of lading number
        /// </summary>
        BM,

        /// <summary>
        /// Consignment identifier, carrier assigned
        /// </summary>
        BN,

        /// <summary>
        /// Broker or sales office number
        /// </summary>
        BR,

        /// <summary>
        /// Batch number/lot number
        /// </summary>
        BT,

        /// <summary>
        /// Battery and accumulator producer registration number
        /// </summary>
        BTP,

        /// <summary>
        /// Blended with number
        /// </summary>
        BW,

        /// <summary>
        /// IATA Cargo Agent CASS Address number
        /// </summary>
        CAS,

        /// <summary>
        /// Matching of entries, balanced
        /// </summary>
        CAT,

        /// <summary>
        /// Entry flagging
        /// </summary>
        CAU,

        /// <summary>
        /// Matching of entries, unbalanced
        /// </summary>
        CAV,

        /// <summary>
        /// Document reference, internal
        /// </summary>
        CAW,

        /// <summary>
        /// European Value Added Tax identification
        /// </summary>
        CAX,

        /// <summary>
        /// Cost accounting document
        /// </summary>
        CAY,

        /// <summary>
        /// Grid operator's customer reference number
        /// </summary>
        CAZ,

        /// <summary>
        /// Ticket control number
        /// </summary>
        CBA,

        /// <summary>
        /// Order shipment grouping reference
        /// </summary>
        CBB,

        /// <summary>
        /// Ceding company
        /// </summary>
        CEC,

        /// <summary>
        /// Debit letter number
        /// </summary>
        CED,

        /// <summary>
        /// Consignee's further order
        /// </summary>
        CFE,

        /// <summary>
        /// Animal farm licence number
        /// </summary>
        CFF,

        /// <summary>
        /// Consignor's further order
        /// </summary>
        CFO,

        /// <summary>
        /// Consignee's order number
        /// </summary>
        CG,

        /// <summary>
        /// Customer catalogue number
        /// </summary>
        CH,

        /// <summary>
        /// Cheque number
        /// </summary>
        CK,

        /// <summary>
        /// Checking number
        /// </summary>
        CKN,

        /// <summary>
        /// Credit memo number
        /// </summary>
        CM,

        /// <summary>
        /// Road consignment note number
        /// </summary>
        CMR,

        /// <summary>
        /// Carrier's reference number
        /// </summary>
        CN,

        /// <summary>
        /// Charges note document attachment indicator
        /// </summary>
        CNO,

        /// <summary>
        /// Call off order number
        /// </summary>
        COF,

        /// <summary>
        /// Condition of purchase document number
        /// </summary>
        CP,

        /// <summary>
        /// Customer reference number
        /// </summary>
        CR,

        /// <summary>
        /// Transport means journey identifier
        /// </summary>
        CRN,

        /// <summary>
        /// Condition of sale document number
        /// </summary>
        CS,

        /// <summary>
        /// Team assignment number
        /// </summary>
        CST,

        /// <summary>
        /// Contract number
        /// </summary>
        CT,

        /// <summary>
        /// Consignment identifier, consignor assigned
        /// </summary>
        CU,

        /// <summary>
        /// Container operators reference number
        /// </summary>
        CV,

        /// <summary>
        /// Package number
        /// </summary>
        CW,

        /// <summary>
        /// Cooperation contract number
        /// </summary>
        CZ,

        /// <summary>
        /// Deferment approval number
        /// </summary>
        DA,

        /// <summary>
        /// Debit account number
        /// </summary>
        DAN,

        /// <summary>
        /// Buyer's debtor number
        /// </summary>
        DB,

        /// <summary>
        /// Distributor invoice number
        /// </summary>
        DI,

        /// <summary>
        /// Document identifier
        /// </summary>
        DM,

        /// <summary>
        /// Dock receipt number
        /// </summary>
        DR,

        /// <summary>
        /// Ending meter reading actual
        /// </summary>
        EA,

        /// <summary>
        /// Embargo permit number
        /// </summary>
        EB,

        /// <summary>
        /// Export declaration
        /// </summary>
        ED,

        /// <summary>
        /// Ending meter reading estimated
        /// </summary>
        EE,

        /// <summary>
        /// Electrical and electronic equipment producer registration
        /// </summary>
        EEP,

        /// <summary>
        /// Employer's identification number
        /// </summary>
        EI,

        /// <summary>
        /// Embargo number
        /// </summary>
        EN,

        /// <summary>
        /// Equipment number
        /// </summary>
        EQ,

        /// <summary>
        /// Container/equipment receipt number
        /// </summary>
        ER,

        /// <summary>
        /// Exporter's reference number
        /// </summary>
        ERN,

        /// <summary>
        /// Excess transportation number
        /// </summary>
        ET,

        /// <summary>
        /// Export permit identifier
        /// </summary>
        EX,

        /// <summary>
        /// Fiscal number
        /// </summary>
        FC,

        /// <summary>
        /// Consignment identifier, freight forwarder assigned
        /// </summary>
        FF,

        /// <summary>
        /// File line identifier
        /// </summary>
        FI,

        /// <summary>
        /// Flow reference number
        /// </summary>
        FLW,

        /// <summary>
        /// Freight bill number
        /// </summary>
        FN,

        /// <summary>
        /// Foreign exchange
        /// </summary>
        FO,

        /// <summary>
        /// Final sequence number
        /// </summary>
        FS,

        /// <summary>
        /// Free zone identifier
        /// </summary>
        FT,

        /// <summary>
        /// File version number
        /// </summary>
        FV,

        /// <summary>
        /// Foreign exchange contract number
        /// </summary>
        FX,

        /// <summary>
        /// Standard's number
        /// </summary>
        GA,

        /// <summary>
        /// Government contract number
        /// </summary>
        GC,

        /// <summary>
        /// Standard's code number
        /// </summary>
        GD,

        /// <summary>
        /// General declaration number
        /// </summary>
        GDN,

        /// <summary>
        /// Government reference number
        /// </summary>
        GN,

        /// <summary>
        /// Harmonised system number
        /// </summary>
        HS,

        /// <summary>
        /// House waybill number
        /// </summary>
        HWB,

        /// <summary>
        /// Internal vendor number
        /// </summary>
        IA,

        /// <summary>
        /// In bond number
        /// </summary>
        IB,

        /// <summary>
        /// IATA cargo agent code number
        /// </summary>
        ICA,

        /// <summary>
        /// Insurance certificate reference number
        /// </summary>
        ICE,

        /// <summary>
        /// Insurance contract reference number
        /// </summary>
        ICO,

        /// <summary>
        /// Initial sample inspection report number
        /// </summary>
        II,

        /// <summary>
        /// Internal order number
        /// </summary>
        IL,

        /// <summary>
        /// Intermediary broker
        /// </summary>
        INB,

        /// <summary>
        /// Interchange number new
        /// </summary>
        INN,

        /// <summary>
        /// Interchange number old
        /// </summary>
        INO,

        /// <summary>
        /// Import permit identifier
        /// </summary>
        IP,

        /// <summary>
        /// Invoice number suffix
        /// </summary>
        IS,

        /// <summary>
        /// Internal customer number
        /// </summary>
        IT,

        /// <summary>
        /// Job number
        /// </summary>
        JB,

        /// <summary>
        /// Ending job sequence number
        /// </summary>
        JE,

        /// <summary>
        /// Shipping label serial number
        /// </summary>
        LA,

        /// <summary>
        /// Loading authorisation identifier
        /// </summary>
        LAN,

        /// <summary>
        /// Lower number in range
        /// </summary>
        LAR,

        /// <summary>
        /// Lockbox
        /// </summary>
        LB,

        /// <summary>
        /// Letter of credit number
        /// </summary>
        LC,

        /// <summary>
        /// Document line identifier
        /// </summary>
        LI,

        /// <summary>
        /// Load planning number
        /// </summary>
        LO,

        /// <summary>
        /// Reservation office identifier
        /// </summary>
        LRC,

        /// <summary>
        /// Bar coded label serial number
        /// </summary>
        LS,

        /// <summary>
        /// Ship notice/manifest number
        /// </summary>
        MA,

        /// <summary>
        /// Master bill of lading number
        /// </summary>
        MB,

        /// <summary>
        /// Manufacturer's part number
        /// </summary>
        MF,

        /// <summary>
        /// Manufacturing order number
        /// </summary>
        MH,

        /// <summary>
        /// Message recipient
        /// </summary>
        MR,

        /// <summary>
        /// Mailing reference number
        /// </summary>
        MRN,

        /// <summary>
        /// Message sender
        /// </summary>
        MS,

        /// <summary>
        /// Manufacturer's material safety data sheet number
        /// </summary>
        MSS,

        /// <summary>
        /// Master air waybill number
        /// </summary>
        MWB,

        /// <summary>
        /// North American hazardous goods classification number
        /// </summary>
        NA,

        /// <summary>
        /// Nota Fiscal
        /// </summary>
        NF,

        /// <summary>
        /// Current invoice number
        /// </summary>
        OH,

        /// <summary>
        /// Original purchase order
        /// </summary>
        OP,

        /// <summary>
        /// General order number
        /// </summary>
        OR,

        /// <summary>
        /// Payer's financial institution account number
        /// </summary>
        PB,

        /// <summary>
        /// Production code
        /// </summary>
        PC,

        /// <summary>
        /// Promotion deal number
        /// </summary>
        PD,

        /// <summary>
        /// Plant number
        /// </summary>
        PE,

        /// <summary>
        /// Prime contractor contract number
        /// </summary>
        PF,

        /// <summary>
        /// Price list version number
        /// </summary>
        PI,

        /// <summary>
        /// Payment reference
        /// </summary>
        PQ,

        /// <summary>
        /// Price quote number
        /// </summary>
        PR,

        /// <summary>
        /// Purchase order number suffix
        /// </summary>
        PS,

        /// <summary>
        /// Prior purchase order number
        /// </summary>
        PW,

        /// <summary>
        /// Payee's financial institution account number
        /// </summary>
        PY,

        /// <summary>
        /// Remittance advice number
        /// </summary>
        RA,

        /// <summary>
        /// Rail/road routing code
        /// </summary>
        RC,

        /// <summary>
        /// Railway consignment note number
        /// </summary>
        RCN,

        /// <summary>
        /// Release number
        /// </summary>
        RE,

        /// <summary>
        /// Consignment receipt identifier
        /// </summary>
        REN,

        /// <summary>
        /// Export reference number
        /// </summary>
        RF,

        /// <summary>
        /// Payer's financial institution transit routing No.(ACH transfers)
        /// </summary>
        RR,

        /// <summary>
        /// Payee's financial institution transit routing No.
        /// </summary>
        RT,

        /// <summary>
        /// Sales person number
        /// </summary>
        SA,

        /// <summary>
        /// Sales region number
        /// </summary>
        SB,

        /// <summary>
        /// Sales department number
        /// </summary>
        SD,

        /// <summary>
        /// Allocated seat
        /// </summary>
        SEA,

        /// <summary>
        /// Ship from
        /// </summary>
        SF,

        /// <summary>
        /// Previous highest schedule number
        /// </summary>
        SH,

        /// <summary>
        /// SID (Shipper's identifying number for shipment)
        /// </summary>
        SI,

        /// <summary>
        /// Sales office number
        /// </summary>
        SM,

        /// <summary>
        /// Transport equipment seal identifier
        /// </summary>
        SN,

        /// <summary>
        /// Scan line
        /// </summary>
        SP,

        /// <summary>
        /// Equipment sequence number
        /// </summary>
        SQ,

        /// <summary>
        /// Shipment reference number
        /// </summary>
        SRN,

        /// <summary>
        /// Sellers reference number
        /// </summary>
        SS,

        /// <summary>
        /// Station reference number
        /// </summary>
        STA,

        /// <summary>
        /// Swap order number
        /// </summary>
        SW,

        /// <summary>
        /// Specification number
        /// </summary>
        SZ,

        /// <summary>
        /// Trucker's bill of lading
        /// </summary>
        TB,

        /// <summary>
        /// Terminal operator's consignment reference
        /// </summary>
        TCR,

        /// <summary>
        /// Telex message number
        /// </summary>
        TE,

        /// <summary>
        /// Transfer number
        /// </summary>
        TF,

        /// <summary>
        /// TIR carnet number
        /// </summary>
        TI,

        /// <summary>
        /// Tax exemption licence number
        /// </summary>
        TL,

        /// <summary>
        /// Transaction reference number
        /// </summary>
        TN,

        /// <summary>
        /// Test report number
        /// </summary>
        TP,

        /// <summary>
        /// Upper number of range
        /// </summary>
        UAR,

        /// <summary>
        /// Ultimate customer's reference number
        /// </summary>
        UC,

        /// <summary>
        /// Unique consignment reference number
        /// </summary>
        UCN,

        /// <summary>
        /// United Nations Dangerous Goods identifier
        /// </summary>
        UN,

        /// <summary>
        /// Ultimate customer's order number
        /// </summary>
        UO,

        /// <summary>
        /// Uniform Resource Identifier
        /// </summary>
        URI,

        /// <summary>
        /// VAT registration number
        /// </summary>
        VA,

        /// <summary>
        /// Vendor contract number
        /// </summary>
        VC,

        /// <summary>
        /// Transport equipment gross mass verification reference
        /// </summary>
        VGR,

        /// <summary>
        /// Vessel identifier
        /// </summary>
        VM,

        /// <summary>
        /// Voyage number
        /// </summary>
        VON,

        /// <summary>
        /// Transport equipment gross mass verification order reference
        /// </summary>
        VOR,

        /// <summary>
        /// Vendor product number
        /// </summary>
        VP,

        /// <summary>
        /// Vendor ID number
        /// </summary>
        VR,

        /// <summary>
        /// Vendor order number suffix
        /// </summary>
        VS,

        /// <summary>
        /// Motor vehicle identification number
        /// </summary>
        VT,

        /// <summary>
        /// Voucher number
        /// </summary>
        VV,

        /// <summary>
        /// Warehouse entry number
        /// </summary>
        WE,

        /// <summary>
        /// Weight agreement number
        /// </summary>
        WM,

        /// <summary>
        /// Well number
        /// </summary>
        WN,

        /// <summary>
        /// Warehouse receipt number
        /// </summary>
        WR,

        /// <summary>
        /// Warehouse storage location number
        /// </summary>
        WS,

        /// <summary>
        /// Rail waybill number
        /// </summary>
        WY,

        /// <summary>
        /// Company/place registration number
        /// </summary>
        XA,

        /// <summary>
        /// Cargo control number
        /// </summary>
        XC,

        /// <summary>
        /// Previous cargo control number
        /// </summary>
        XP,

        /// <summary>
        /// Mutually defined reference number
        /// </summary>
        ZZZ
    }
}
