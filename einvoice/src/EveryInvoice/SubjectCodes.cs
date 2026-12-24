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

namespace s2industries.ZUGFeRD
{

    /// <summary>
    /// UNTDID 4451 — Text subject qualifier
    /// Version 24A
    /// https://service.unece.org/trade/untdid/d23a/tred/tred4451.htm
    /// </summary>
    public enum SubjectCodes
    {
        /// <summary>
        /// Terms of payments
        /// </summary>
        /// [4276] Conditions of payment between the parties to a transaction(generic term).
        AAB,

        /// <summary>
        /// Dangerous goods additional information
        /// </summary>
        /// Additional information concerning dangerous goods.
        AAC,

        /// <summary>
        /// General information
        ///
        /// Generelle Informationen
        /// </summary>
        /// Generelle Informationen zu diesem Kauf
        AAI,

        /// <summary>
        /// Zusätzliche Konditionen zu diesem Kauf
        ///
        /// Angaben zum Eigentumsvorbehalt
        /// </summary>
        AAJ,

        /// <summary>
        /// Price conditions
        /// 
        /// Preiskonditionen
        ///
        /// Angaben zu Entgeltminderungen
        /// </summary>
        AAK,

        /// <summary>
        /// Government information
        /// </summary>
        /// Self explanatory.
        ABL,

        /// <summary>
        /// Accounting information
        ///
        /// Buchhaltungsinformationen
        /// </summary>
        /// Informationen für die Buchaltung zu diesem Kauf
        ABN,

        /// <summary>
        /// Factor assignment clause
        /// </summary>
        /// Assignment based on an agreement between seller and factor.
        ACC,

        /// <summary>
        /// Additional information
        ///
        /// Zusätzliche Angaben
        /// </summary>
        /// Zusaätzliche Angaben zu diesem Kauf
        ACB,

        /// <summary>
        /// Text subject is note.
        /// </summary>
        ADU,

        /// <summary>
        /// Instructions to the paying and/or accepting and/or negotiating bank
        /// </summary>
        AET,

        /// <summary>
        /// Consignment routing
        /// </summary>
        /// Information on routing of the consignment.
        AIN,

        /// <summary>
        /// Processing Instructions
        /// </summary>
        BAR,

        /// <summary>
        /// Waste information
        /// </summary>
        /// Text describing waste related information.
        BLU,

        /// <summary>
        /// Order information
        /// </summary>
        COI,

        /// <summary>
        /// Customs declaration information
        /// </summary>
        /// Note contains customs declaration information.
        CUS,

        /// <summary>
        /// Payment detail/remittance information
        /// </summary>
        /// The free text contains payment details.
        PMD,
        
        /// <summary>
        /// Delivery information
        /// </summary>
        DEL,
        
        /// <summary>
        /// Delivery instructions
        /// </summary>
        /// The free text contains delivery instructions.
        DIN,

        /// <summary>
        /// Payment information
        ///
        /// Zahlungsinformation
        ///
        /// Bekanntgabe der Abtretung der
        /// Forderung (Zession)
        /// </summary>
        PMT,

        /// <summary>
        /// Price calculation formula
        ///
        /// Preiskalkulationsschema
        ///
        /// Zum Beispiel Angabe Zählerstand,
        /// Zähler etc. oder andere Hinweise
        /// bezüglich Abrechnung.
        /// </summary>
        PRF,

        /// <summary>
        /// Regulatory information
        ///
        /// Regulatorische Informationen
        ///
        /// Angaben zum leistenden Unternehmen
        /// (Angabe Geschäftsführer, HR-Nummer
        /// etc.)
        /// </summary>
        REG,

        /// <summary>
        /// Supplier remarks
        /// Remarks from or for a supplier of goods or services.
        /// </summary>
        SUR,

        /// <summary>
        /// Tax declaration
        ///
        /// Grund der Steuerbefreiung
        /// </summary>
        TXD,

        /// <summary>
        /// Warehouse instruction/information
        ///
        /// Note contains warehouse information.
        /// </summary>
        WHI,

        /// <summary>
        /// Mutually defined
        ///
        /// Note contains information mutually defined by trading partners.
        /// </summary>
        ZZZ,

        /// <summary>
        /// Other service information
        /// OSI is a code from the UNTDID 4451 code list.
        /// </summary>
        OSI,

        /// <summary>
        /// Code AAA of UNTDID 4451
        /// </summary>
        AAA = 10000,

        /// <summary>
        /// Code AAD of UNTDID 4451
        /// </summary>
        AAD,

        /// <summary>
        /// Code AAE of UNTDID 4451
        /// </summary>
        AAE,

        /// <summary>
        /// Code AAF of UNTDID 4451
        /// </summary>
        AAF,

        /// <summary>
        /// Code AAG of UNTDID 4451
        /// </summary>
        AAG,

        /// <summary>
        /// Code AAL of UNTDID 4451
        /// </summary>
        AAL,

        /// <summary>
        /// Code AAM of UNTDID 4451
        /// </summary>
        AAM,

        /// <summary>
        /// Code AAN of UNTDID 4451
        /// </summary>
        AAN,

        /// <summary>
        /// Code AAO of UNTDID 4451
        /// </summary>
        AAO,

        /// <summary>
        /// Code AAP of UNTDID 4451
        /// </summary>
        AAP,

        /// <summary>
        /// Code AAQ of UNTDID 4451
        /// </summary>
        AAQ,

        /// <summary>
        /// Code AAR of UNTDID 4451
        /// </summary>
        AAR,

        /// <summary>
        /// Code AAS of UNTDID 4451
        /// </summary>
        AAS,

        /// <summary>
        /// Code AAT of UNTDID 4451
        /// </summary>
        AAT,

        /// <summary>
        /// Code AAU of UNTDID 4451
        /// </summary>
        AAU,

        /// <summary>
        /// Code AAV of UNTDID 4451
        /// </summary>
        AAV,

        /// <summary>
        /// Code AAW of UNTDID 4451
        /// </summary>
        AAW,

        /// <summary>
        /// Code AAX of UNTDID 4451
        /// </summary>
        AAX,

        /// <summary>
        /// Code AAY of UNTDID 4451
        /// </summary>
        AAY,

        /// <summary>
        /// Code AAZ of UNTDID 4451
        /// </summary>
        AAZ,

        /// <summary>
        /// Code ABA of UNTDID 4451
        /// </summary>
        ABA,

        /// <summary>
        /// Code ABB of UNTDID 4451
        /// </summary>
        ABB,

        /// <summary>
        /// Code ABC of UNTDID 4451
        /// </summary>
        ABC,

        /// <summary>
        /// Code ABD of UNTDID 4451
        /// </summary>
        ABD,

        /// <summary>
        /// Code ABE of UNTDID 4451
        /// </summary>
        ABE,

        /// <summary>
        /// Code ABF of UNTDID 4451
        /// </summary>
        ABF,

        /// <summary>
        /// Code ABG of UNTDID 4451
        /// </summary>
        ABG,

        /// <summary>
        /// Code ABH of UNTDID 4451
        /// </summary>
        ABH,

        /// <summary>
        /// Code ABI of UNTDID 4451
        /// </summary>
        ABI,

        /// <summary>
        /// Code ABJ of UNTDID 4451
        /// </summary>
        ABJ,

        /// <summary>
        /// Code ABK of UNTDID 4451
        /// </summary>
        ABK,

        /// <summary>
        /// Code ABM of UNTDID 4451
        /// </summary>
        ABM,

        /// <summary>
        /// Code ABO of UNTDID 4451
        /// </summary>
        ABO,

        /// <summary>
        /// Code ABP of UNTDID 4451
        /// </summary>
        ABP,

        /// <summary>
        /// Code ABQ of UNTDID 4451
        /// </summary>
        ABQ,

        /// <summary>
        /// Code ABR of UNTDID 4451
        /// </summary>
        ABR,

        /// <summary>
        /// Code ABS of UNTDID 4451
        /// </summary>
        ABS,

        /// <summary>
        /// Code ABT of UNTDID 4451
        /// </summary>
        ABT,

        /// <summary>
        /// Code ABU of UNTDID 4451
        /// </summary>
        ABU,

        /// <summary>
        /// Code ABV of UNTDID 4451
        /// </summary>
        ABV,

        /// <summary>
        /// Code ABW of UNTDID 4451
        /// </summary>
        ABW,

        /// <summary>
        /// Code ABX of UNTDID 4451
        /// </summary>
        ABX,

        /// <summary>
        /// Code ABZ of UNTDID 4451
        /// </summary>
        ABZ,

        /// <summary>
        /// Code ACA of UNTDID 4451
        /// </summary>
        ACA,

        /// <summary>
        /// Code ACD of UNTDID 4451
        /// </summary>
        ACD,

        /// <summary>
        /// Code ACE of UNTDID 4451
        /// </summary>
        ACE,

        /// <summary>
        /// Code ACF of UNTDID 4451
        /// </summary>
        ACF,

        /// <summary>
        /// Code ACG of UNTDID 4451
        /// </summary>
        ACG,

        /// <summary>
        /// Code ACH of UNTDID 4451
        /// </summary>
        ACH,

        /// <summary>
        /// Code ACI of UNTDID 4451
        /// </summary>
        ACI,

        /// <summary>
        /// Code ACJ of UNTDID 4451
        /// </summary>
        ACJ,

        /// <summary>
        /// Code ACK of UNTDID 4451
        /// </summary>
        ACK,

        /// <summary>
        /// Code ACL of UNTDID 4451
        /// </summary>
        ACL,

        /// <summary>
        /// Code ACM of UNTDID 4451
        /// </summary>
        ACM,

        /// <summary>
        /// Code ACN of UNTDID 4451
        /// </summary>
        ACN,

        /// <summary>
        /// Code ACO of UNTDID 4451
        /// </summary>
        ACO,

        /// <summary>
        /// Code ACP of UNTDID 4451
        /// </summary>
        ACP,

        /// <summary>
        /// Code ACQ of UNTDID 4451
        /// </summary>
        ACQ,

        /// <summary>
        /// Code ACR of UNTDID 4451
        /// </summary>
        ACR,

        /// <summary>
        /// Code ACS of UNTDID 4451
        /// </summary>
        ACS,

        /// <summary>
        /// Code ACT of UNTDID 4451
        /// </summary>
        ACT,

        /// <summary>
        /// Code ACU of UNTDID 4451
        /// </summary>
        ACU,

        /// <summary>
        /// Code ACV of UNTDID 4451
        /// </summary>
        ACV,

        /// <summary>
        /// Code ACW of UNTDID 4451
        /// </summary>
        ACW,

        /// <summary>
        /// Code ACX of UNTDID 4451
        /// </summary>
        ACX,

        /// <summary>
        /// Code ACY of UNTDID 4451
        /// </summary>
        ACY,

        /// <summary>
        /// Code ACZ of UNTDID 4451
        /// </summary>
        ACZ,

        /// <summary>
        /// Code ADA of UNTDID 4451
        /// </summary>
        ADA,

        /// <summary>
        /// Code ADB of UNTDID 4451
        /// </summary>
        ADB,

        /// <summary>
        /// Code ADC of UNTDID 4451
        /// </summary>
        ADC,

        /// <summary>
        /// Code ADD of UNTDID 4451
        /// </summary>
        ADD,

        /// <summary>
        /// Code ADE of UNTDID 4451
        /// </summary>
        ADE,

        /// <summary>
        /// Code ADF of UNTDID 4451
        /// </summary>
        ADF,

        /// <summary>
        /// Code ADG of UNTDID 4451
        /// </summary>
        ADG,

        /// <summary>
        /// Code ADH of UNTDID 4451
        /// </summary>
        ADH,

        /// <summary>
        /// Code ADI of UNTDID 4451
        /// </summary>
        ADI,

        /// <summary>
        /// Code ADJ of UNTDID 4451
        /// </summary>
        ADJ,

        /// <summary>
        /// Code ADK of UNTDID 4451
        /// </summary>
        ADK,

        /// <summary>
        /// Code ADL of UNTDID 4451
        /// </summary>
        ADL,

        /// <summary>
        /// Code ADM of UNTDID 4451
        /// </summary>
        ADM,

        /// <summary>
        /// Code ADN of UNTDID 4451
        /// </summary>
        ADN,

        /// <summary>
        /// Code ADO of UNTDID 4451
        /// </summary>
        ADO,

        /// <summary>
        /// Code ADP of UNTDID 4451
        /// </summary>
        ADP,

        /// <summary>
        /// Code ADQ of UNTDID 4451
        /// </summary>
        ADQ,

        /// <summary>
        /// Code ADR of UNTDID 4451
        /// </summary>
        ADR,

        /// <summary>
        /// Code ADS of UNTDID 4451
        /// </summary>
        ADS,

        /// <summary>
        /// Code ADT of UNTDID 4451
        /// </summary>
        ADT,

        /// <summary>
        /// Code ADV of UNTDID 4451
        /// </summary>
        ADV,

        /// <summary>
        /// Code ADW of UNTDID 4451
        /// </summary>
        ADW,

        /// <summary>
        /// Code ADX of UNTDID 4451
        /// </summary>
        ADX,

        /// <summary>
        /// Code ADY of UNTDID 4451
        /// </summary>
        ADY,

        /// <summary>
        /// Code ADZ of UNTDID 4451
        /// </summary>
        ADZ,

        /// <summary>
        /// Code AEA of UNTDID 4451
        /// </summary>
        AEA,

        /// <summary>
        /// Code AEB of UNTDID 4451
        /// </summary>
        AEB,

        /// <summary>
        /// Code AEC of UNTDID 4451
        /// </summary>
        AEC,

        /// <summary>
        /// Code AED of UNTDID 4451
        /// </summary>
        AED,

        /// <summary>
        /// Code AEE of UNTDID 4451
        /// </summary>
        AEE,

        /// <summary>
        /// Code AEF of UNTDID 4451
        /// </summary>
        AEF,

        /// <summary>
        /// Code AEG of UNTDID 4451
        /// </summary>
        AEG,

        /// <summary>
        /// Code AEH of UNTDID 4451
        /// </summary>
        AEH,

        /// <summary>
        /// Code AEI of UNTDID 4451
        /// </summary>
        AEI,

        /// <summary>
        /// Code AEJ of UNTDID 4451
        /// </summary>
        AEJ,

        /// <summary>
        /// Code AEK of UNTDID 4451
        /// </summary>
        AEK,

        /// <summary>
        /// Code AEL of UNTDID 4451
        /// </summary>
        AEL,

        /// <summary>
        /// Code AEM of UNTDID 4451
        /// </summary>
        AEM,

        /// <summary>
        /// Code AEN of UNTDID 4451
        /// </summary>
        AEN,

        /// <summary>
        /// Code AEO of UNTDID 4451
        /// </summary>
        AEO,

        /// <summary>
        /// Code AEP of UNTDID 4451
        /// </summary>
        AEP,

        /// <summary>
        /// Code AEQ of UNTDID 4451
        /// </summary>
        AEQ,

        /// <summary>
        /// Code AER of UNTDID 4451
        /// </summary>
        AER,

        /// <summary>
        /// Code AES of UNTDID 4451
        /// </summary>
        AES,

        /// <summary>
        /// Code AEU of UNTDID 4451
        /// </summary>
        AEU,

        /// <summary>
        /// Code AEV of UNTDID 4451
        /// </summary>
        AEV,

        /// <summary>
        /// Code AEW of UNTDID 4451
        /// </summary>
        AEW,

        /// <summary>
        /// Code AEX of UNTDID 4451
        /// </summary>
        AEX,

        /// <summary>
        /// Code AEY of UNTDID 4451
        /// </summary>
        AEY,

        /// <summary>
        /// Code AEZ of UNTDID 4451
        /// </summary>
        AEZ,

        /// <summary>
        /// Code AFA of UNTDID 4451
        /// </summary>
        AFA,

        /// <summary>
        /// Code AFB of UNTDID 4451
        /// </summary>
        AFB,

        /// <summary>
        /// Code AFC of UNTDID 4451
        /// </summary>
        AFC,

        /// <summary>
        /// Code AFD of UNTDID 4451
        /// </summary>
        AFD,

        /// <summary>
        /// Code AFE of UNTDID 4451
        /// </summary>
        AFE,

        /// <summary>
        /// Code AFF of UNTDID 4451
        /// </summary>
        AFF,

        /// <summary>
        /// Code AFG of UNTDID 4451
        /// </summary>
        AFG,

        /// <summary>
        /// Code AFH of UNTDID 4451
        /// </summary>
        AFH,

        /// <summary>
        /// Code AFI of UNTDID 4451
        /// </summary>
        AFI,

        /// <summary>
        /// Code AFJ of UNTDID 4451
        /// </summary>
        AFJ,

        /// <summary>
        /// Code AFK of UNTDID 4451
        /// </summary>
        AFK,

        /// <summary>
        /// Code AFL of UNTDID 4451
        /// </summary>
        AFL,

        /// <summary>
        /// Code AFM of UNTDID 4451
        /// </summary>
        AFM,

        /// <summary>
        /// Code AFN of UNTDID 4451
        /// </summary>
        AFN,

        /// <summary>
        /// Code AFO of UNTDID 4451
        /// </summary>
        AFO,

        /// <summary>
        /// Code AFP of UNTDID 4451
        /// </summary>
        AFP,

        /// <summary>
        /// Code AFQ of UNTDID 4451
        /// </summary>
        AFQ,

        /// <summary>
        /// Code AFR of UNTDID 4451
        /// </summary>
        AFR,

        /// <summary>
        /// Code AFS of UNTDID 4451
        /// </summary>
        AFS,

        /// <summary>
        /// Code AFT of UNTDID 4451
        /// </summary>
        AFT,

        /// <summary>
        /// Code AFU of UNTDID 4451
        /// </summary>
        AFU,

        /// <summary>
        /// Code AFV of UNTDID 4451
        /// </summary>
        AFV,

        /// <summary>
        /// Code AFW of UNTDID 4451
        /// </summary>
        AFW,

        /// <summary>
        /// Code AFX of UNTDID 4451
        /// </summary>
        AFX,

        /// <summary>
        /// Code AFY of UNTDID 4451
        /// </summary>
        AFY,

        /// <summary>
        /// Code AFZ of UNTDID 4451
        /// </summary>
        AFZ,

        /// <summary>
        /// Code AGA of UNTDID 4451
        /// </summary>
        AGA,

        /// <summary>
        /// Code AGB of UNTDID 4451
        /// </summary>
        AGB,

        /// <summary>
        /// Code AGC of UNTDID 4451
        /// </summary>
        AGC,

        /// <summary>
        /// Code AGD of UNTDID 4451
        /// </summary>
        AGD,

        /// <summary>
        /// Code AGE of UNTDID 4451
        /// </summary>
        AGE,

        /// <summary>
        /// Code AGF of UNTDID 4451
        /// </summary>
        AGF,

        /// <summary>
        /// Code AGG of UNTDID 4451
        /// </summary>
        AGG,

        /// <summary>
        /// Code AGH of UNTDID 4451
        /// </summary>
        AGH,

        /// <summary>
        /// Code AGI of UNTDID 4451
        /// </summary>
        AGI,

        /// <summary>
        /// Code AGJ of UNTDID 4451
        /// </summary>
        AGJ,

        /// <summary>
        /// Code AGK of UNTDID 4451
        /// </summary>
        AGK,

        /// <summary>
        /// Code AGL of UNTDID 4451
        /// </summary>
        AGL,

        /// <summary>
        /// Code AGM of UNTDID 4451
        /// </summary>
        AGM,

        /// <summary>
        /// Code AGN of UNTDID 4451
        /// </summary>
        AGN,

        /// <summary>
        /// Code AGO of UNTDID 4451
        /// </summary>
        AGO,

        /// <summary>
        /// Code AGP of UNTDID 4451
        /// </summary>
        AGP,

        /// <summary>
        /// Code AGQ of UNTDID 4451
        /// </summary>
        AGQ,

        /// <summary>
        /// Code AGR of UNTDID 4451
        /// </summary>
        AGR,

        /// <summary>
        /// Code AGS of UNTDID 4451
        /// </summary>
        AGS,

        /// <summary>
        /// Code AGT of UNTDID 4451
        /// </summary>
        AGT,

        /// <summary>
        /// Code AGU of UNTDID 4451
        /// </summary>
        AGU,

        /// <summary>
        /// Code AGV of UNTDID 4451
        /// </summary>
        AGV,

        /// <summary>
        /// Code AGW of UNTDID 4451
        /// </summary>
        AGW,

        /// <summary>
        /// Code AGX of UNTDID 4451
        /// </summary>
        AGX,

        /// <summary>
        /// Code AGY of UNTDID 4451
        /// </summary>
        AGY,

        /// <summary>
        /// Code AGZ of UNTDID 4451
        /// </summary>
        AGZ,

        /// <summary>
        /// Code AHA of UNTDID 4451
        /// </summary>
        AHA,

        /// <summary>
        /// Code AHB of UNTDID 4451
        /// </summary>
        AHB,

        /// <summary>
        /// Code AHC of UNTDID 4451
        /// </summary>
        AHC,

        /// <summary>
        /// Code AHD of UNTDID 4451
        /// </summary>
        AHD,

        /// <summary>
        /// Code AHE of UNTDID 4451
        /// </summary>
        AHE,

        /// <summary>
        /// Code AHF of UNTDID 4451
        /// </summary>
        AHF,

        /// <summary>
        /// Code AHG of UNTDID 4451
        /// </summary>
        AHG,

        /// <summary>
        /// Code AHH of UNTDID 4451
        /// </summary>
        AHH,

        /// <summary>
        /// Code AHI of UNTDID 4451
        /// </summary>
        AHI,

        /// <summary>
        /// Code AHJ of UNTDID 4451
        /// </summary>
        AHJ,

        /// <summary>
        /// Code AHK of UNTDID 4451
        /// </summary>
        AHK,

        /// <summary>
        /// Code AHL of UNTDID 4451
        /// </summary>
        AHL,

        /// <summary>
        /// Code AHM of UNTDID 4451
        /// </summary>
        AHM,

        /// <summary>
        /// Code AHN of UNTDID 4451
        /// </summary>
        AHN,

        /// <summary>
        /// Code AHO of UNTDID 4451
        /// </summary>
        AHO,

        /// <summary>
        /// Code AHP of UNTDID 4451
        /// </summary>
        AHP,

        /// <summary>
        /// Code AHQ of UNTDID 4451
        /// </summary>
        AHQ,

        /// <summary>
        /// Code AHR of UNTDID 4451
        /// </summary>
        AHR,

        /// <summary>
        /// Code AHS of UNTDID 4451
        /// </summary>
        AHS,

        /// <summary>
        /// Code AHT of UNTDID 4451
        /// </summary>
        AHT,

        /// <summary>
        /// Code AHU of UNTDID 4451
        /// </summary>
        AHU,

        /// <summary>
        /// Code AHV of UNTDID 4451
        /// </summary>
        AHV,

        /// <summary>
        /// Code AHW of UNTDID 4451
        /// </summary>
        AHW,

        /// <summary>
        /// Code AHX of UNTDID 4451
        /// </summary>
        AHX,

        /// <summary>
        /// Code AHY of UNTDID 4451
        /// </summary>
        AHY,

        /// <summary>
        /// Code AHZ of UNTDID 4451
        /// </summary>
        AHZ,

        /// <summary>
        /// Code AIA of UNTDID 4451
        /// </summary>
        AIA,

        /// <summary>
        /// Code AIB of UNTDID 4451
        /// </summary>
        AIB,

        /// <summary>
        /// Code AIC of UNTDID 4451
        /// </summary>
        AIC,

        /// <summary>
        /// Code AID of UNTDID 4451
        /// </summary>
        AID,

        /// <summary>
        /// Code AIE of UNTDID 4451
        /// </summary>
        AIE,

        /// <summary>
        /// Code AIF of UNTDID 4451
        /// </summary>
        AIF,

        /// <summary>
        /// Code AIG of UNTDID 4451
        /// </summary>
        AIG,

        /// <summary>
        /// Code AIH of UNTDID 4451
        /// </summary>
        AIH,

        /// <summary>
        /// Code AII of UNTDID 4451
        /// </summary>
        AII,

        /// <summary>
        /// Code AIJ of UNTDID 4451
        /// </summary>
        AIJ,

        /// <summary>
        /// Code AIK of UNTDID 4451
        /// </summary>
        AIK,

        /// <summary>
        /// Code AIL of UNTDID 4451
        /// </summary>
        AIL,

        /// <summary>
        /// Code AIM of UNTDID 4451
        /// </summary>
        AIM,

        /// <summary>
        /// Code AIO of UNTDID 4451
        /// </summary>
        AIO,

        /// <summary>
        /// Code AIP of UNTDID 4451
        /// </summary>
        AIP,

        /// <summary>
        /// Code AIQ of UNTDID 4451
        /// </summary>
        AIQ,

        /// <summary>
        /// Code AIR of UNTDID 4451
        /// </summary>
        AIR,

        /// <summary>
        /// Code AIS of UNTDID 4451
        /// </summary>
        AIS,

        /// <summary>
        /// Code AIT of UNTDID 4451
        /// </summary>
        AIT,

        /// <summary>
        /// Code AIU of UNTDID 4451
        /// </summary>
        AIU,

        /// <summary>
        /// Code AIV of UNTDID 4451
        /// </summary>
        AIV,

        /// <summary>
        /// Code AIW of UNTDID 4451
        /// </summary>
        AIW,

        /// <summary>
        /// Code AIX of UNTDID 4451
        /// </summary>
        AIX,

        /// <summary>
        /// Code AIY of UNTDID 4451
        /// </summary>
        AIY,

        /// <summary>
        /// Code AIZ of UNTDID 4451
        /// </summary>
        AIZ,

        /// <summary>
        /// Code AJA of UNTDID 4451
        /// </summary>
        AJA,

        /// <summary>
        /// Code AJB of UNTDID 4451
        /// </summary>
        AJB,

        /// <summary>
        /// Code ALC of UNTDID 4451
        /// </summary>
        ALC,

        /// <summary>
        /// Code ALD of UNTDID 4451
        /// </summary>
        ALD,

        /// <summary>
        /// Code ALE of UNTDID 4451
        /// </summary>
        ALE,

        /// <summary>
        /// Code ALF of UNTDID 4451
        /// </summary>
        ALF,

        /// <summary>
        /// Code ALG of UNTDID 4451
        /// </summary>
        ALG,

        /// <summary>
        /// Code ALH of UNTDID 4451
        /// </summary>
        ALH,

        /// <summary>
        /// Code ALI of UNTDID 4451
        /// </summary>
        ALI,

        /// <summary>
        /// Code ALJ of UNTDID 4451
        /// </summary>
        ALJ,

        /// <summary>
        /// Code ALK of UNTDID 4451
        /// </summary>
        ALK,

        /// <summary>
        /// Code ALL of UNTDID 4451
        /// </summary>
        ALL,

        /// <summary>
        /// Code ALM of UNTDID 4451
        /// </summary>
        ALM,

        /// <summary>
        /// Code ALN of UNTDID 4451
        /// </summary>
        ALN,

        /// <summary>
        /// Code ALO of UNTDID 4451
        /// </summary>
        ALO,

        /// <summary>
        /// Code ALP of UNTDID 4451
        /// </summary>
        ALP,

        /// <summary>
        /// Code ALQ of UNTDID 4451
        /// </summary>
        ALQ,

        /// <summary>
        /// Code ARR of UNTDID 4451
        /// </summary>
        ARR,

        /// <summary>
        /// Code ARS of UNTDID 4451
        /// </summary>
        ARS,

        /// <summary>
        /// Code AUT of UNTDID 4451
        /// </summary>
        AUT,

        /// <summary>
        /// Code AUU of UNTDID 4451
        /// </summary>
        AUU,

        /// <summary>
        /// Code AUV of UNTDID 4451
        /// </summary>
        AUV,

        /// <summary>
        /// Code AUW of UNTDID 4451
        /// </summary>
        AUW,

        /// <summary>
        /// Code AUX of UNTDID 4451
        /// </summary>
        AUX,

        /// <summary>
        /// Code AUY of UNTDID 4451
        /// </summary>
        AUY,

        /// <summary>
        /// Code AUZ of UNTDID 4451
        /// </summary>
        AUZ,

        /// <summary>
        /// Code AVA of UNTDID 4451
        /// </summary>
        AVA,

        /// <summary>
        /// Code AVB of UNTDID 4451
        /// </summary>
        AVB,

        /// <summary>
        /// Code AVC of UNTDID 4451
        /// </summary>
        AVC,

        /// <summary>
        /// Code AVD of UNTDID 4451
        /// </summary>
        AVD,

        /// <summary>
        /// Code AVE of UNTDID 4451
        /// </summary>
        AVE,

        /// <summary>
        /// Code AVF of UNTDID 4451
        /// </summary>
        AVF,

        /// <summary>
        /// Code BAG of UNTDID 4451
        /// </summary>
        BAG,

        /// <summary>
        /// Code BAH of UNTDID 4451
        /// </summary>
        BAH,

        /// <summary>
        /// Code BAI of UNTDID 4451
        /// </summary>
        BAI,

        /// <summary>
        /// Code BAJ of UNTDID 4451
        /// </summary>
        BAJ,

        /// <summary>
        /// Code BAK of UNTDID 4451
        /// </summary>
        BAK,

        /// <summary>
        /// Code BAL of UNTDID 4451
        /// </summary>
        BAL,

        /// <summary>
        /// Code BAM of UNTDID 4451
        /// </summary>
        BAM,

        /// <summary>
        /// Code BAN of UNTDID 4451
        /// </summary>
        BAN,

        /// <summary>
        /// Code BAO of UNTDID 4451
        /// </summary>
        BAO,

        /// <summary>
        /// Code BAP of UNTDID 4451
        /// </summary>
        BAP,

        /// <summary>
        /// Code BAQ of UNTDID 4451
        /// </summary>
        BAQ,

        /// <summary>
        /// Code BAS of UNTDID 4451
        /// </summary>
        BAS,

        /// <summary>
        /// Code BAT of UNTDID 4451
        /// </summary>
        BAT,

        /// <summary>
        /// Code BAU of UNTDID 4451
        /// </summary>
        BAU,

        /// <summary>
        /// Code BAV of UNTDID 4451
        /// </summary>
        BAV,

        /// <summary>
        /// Code BAW of UNTDID 4451
        /// </summary>
        BAW,

        /// <summary>
        /// Code BAX of UNTDID 4451
        /// </summary>
        BAX,

        /// <summary>
        /// Code BAY of UNTDID 4451
        /// </summary>
        BAY,

        /// <summary>
        /// Code BAZ of UNTDID 4451
        /// </summary>
        BAZ,

        /// <summary>
        /// Code BBA of UNTDID 4451
        /// </summary>
        BBA,

        /// <summary>
        /// Code BBB of UNTDID 4451
        /// </summary>
        BBB,

        /// <summary>
        /// Code BLC of UNTDID 4451
        /// </summary>
        BLC,

        /// <summary>
        /// Code BLD of UNTDID 4451
        /// </summary>
        BLD,

        /// <summary>
        /// Code BLE of UNTDID 4451
        /// </summary>
        BLE,

        /// <summary>
        /// Code BLF of UNTDID 4451
        /// </summary>
        BLF,

        /// <summary>
        /// Code BLG of UNTDID 4451
        /// </summary>
        BLG,

        /// <summary>
        /// Code BLH of UNTDID 4451
        /// </summary>
        BLH,

        /// <summary>
        /// Code BLI of UNTDID 4451
        /// </summary>
        BLI,

        /// <summary>
        /// Code BLJ of UNTDID 4451
        /// </summary>
        BLJ,

        /// <summary>
        /// Code BLK of UNTDID 4451
        /// </summary>
        BLK,

        /// <summary>
        /// Code BLL of UNTDID 4451
        /// </summary>
        BLL,

        /// <summary>
        /// Code BLM of UNTDID 4451
        /// </summary>
        BLM,

        /// <summary>
        /// Code BLN of UNTDID 4451
        /// </summary>
        BLN,

        /// <summary>
        /// Code BLO of UNTDID 4451
        /// </summary>
        BLO,

        /// <summary>
        /// Code BLP of UNTDID 4451
        /// </summary>
        BLP,

        /// <summary>
        /// Code BLQ of UNTDID 4451
        /// </summary>
        BLQ,

        /// <summary>
        /// Code BLR of UNTDID 4451
        /// </summary>
        BLR,

        /// <summary>
        /// Code BLS of UNTDID 4451
        /// </summary>
        BLS,

        /// <summary>
        /// Code BLT of UNTDID 4451
        /// </summary>
        BLT,

        /// <summary>
        /// Code BLV of UNTDID 4451
        /// </summary>
        BLV,

        /// <summary>
        /// Code BLW of UNTDID 4451
        /// </summary>
        BLW,

        /// <summary>
        /// Code BLX of UNTDID 4451
        /// </summary>
        BLX,

        /// <summary>
        /// Code BLY of UNTDID 4451
        /// </summary>
        BLY,

        /// <summary>
        /// Code BLZ of UNTDID 4451
        /// </summary>
        BLZ,

        /// <summary>
        /// Code BMA of UNTDID 4451
        /// </summary>
        BMA,

        /// <summary>
        /// Code BMB of UNTDID 4451
        /// </summary>
        BMB,

        /// <summary>
        /// Code BMC of UNTDID 4451
        /// </summary>
        BMC,

        /// <summary>
        /// Code BMD of UNTDID 4451
        /// </summary>
        BMD,

        /// <summary>
        /// Code BME of UNTDID 4451
        /// </summary>
        BME,

        /// <summary>
        /// Code BMF of UNTDID 4451
        /// </summary>
        BMF,

        /// <summary>
        /// Code BMG of UNTDID 4451
        /// </summary>
        BMG,

        /// <summary>
        /// Code BMH of UNTDID 4451
        /// </summary>
        BMH,

        /// <summary>
        /// Code CCI of UNTDID 4451
        /// </summary>
        CCI,

        /// <summary>
        /// Code CCJ of UNTDID 4451
        /// </summary>
        CCJ,

        /// <summary>
        /// Code CCK of UNTDID 4451
        /// </summary>
        CCK,

        /// <summary>
        /// Code CCL of UNTDID 4451
        /// </summary>
        CCL,

        /// <summary>
        /// Code CCM of UNTDID 4451
        /// </summary>
        CCM,

        /// <summary>
        /// Code CCN of UNTDID 4451
        /// </summary>
        CCN,

        /// <summary>
        /// Code CCO of UNTDID 4451
        /// </summary>
        CCO,

        /// <summary>
        /// Code CEX of UNTDID 4451
        /// </summary>
        CEX,

        /// <summary>
        /// Code CHG of UNTDID 4451
        /// </summary>
        CHG,

        /// <summary>
        /// Code CIP of UNTDID 4451
        /// </summary>
        CIP,

        /// <summary>
        /// Code CLP of UNTDID 4451
        /// </summary>
        CLP,

        /// <summary>
        /// Code CLR of UNTDID 4451
        /// </summary>
        CLR,

        /// <summary>
        /// Code CUR of UNTDID 4451
        /// </summary>
        CUR,

        /// <summary>
        /// Code DAR of UNTDID 4451
        /// </summary>
        DAR,

        /// <summary>
        /// Code DCL of UNTDID 4451
        /// </summary>
        DCL,

        /// <summary>
        /// Code DOC of UNTDID 4451
        /// </summary>
        DOC,

        /// <summary>
        /// Code DUT of UNTDID 4451
        /// </summary>
        DUT,

        /// <summary>
        /// Code EUR of UNTDID 4451
        /// </summary>
        EUR,

        /// <summary>
        /// Code FBC of UNTDID 4451
        /// </summary>
        FBC,

        /// <summary>
        /// Code GBL of UNTDID 4451
        /// </summary>
        GBL,

        /// <summary>
        /// Code GEN of UNTDID 4451
        /// </summary>
        GEN,

        /// <summary>
        /// Code GS7 of UNTDID 4451
        /// </summary>
        GS7,

        /// <summary>
        /// Code HAN of UNTDID 4451
        /// </summary>
        HAN,

        /// <summary>
        /// Code HAZ of UNTDID 4451
        /// </summary>
        HAZ,

        /// <summary>
        /// Code ICN of UNTDID 4451
        /// </summary>
        ICN,

        /// <summary>
        /// Code IIN of UNTDID 4451
        /// </summary>
        IIN,

        /// <summary>
        /// Code IMI of UNTDID 4451
        /// </summary>
        IMI,

        /// <summary>
        /// Code IND of UNTDID 4451
        /// </summary>
        IND,

        /// <summary>
        /// Code INS of UNTDID 4451
        /// </summary>
        INS,

        /// <summary>
        /// Code INV of UNTDID 4451
        /// </summary>
        INV,

        /// <summary>
        /// Code IRP of UNTDID 4451
        /// </summary>
        IRP,

        /// <summary>
        /// Code ITR of UNTDID 4451
        /// </summary>
        ITR,

        /// <summary>
        /// Code ITS of UNTDID 4451
        /// </summary>
        ITS,

        /// <summary>
        /// Code LAN of UNTDID 4451
        /// </summary>
        LAN,

        /// <summary>
        /// Code LIN of UNTDID 4451
        /// </summary>
        LIN,

        /// <summary>
        /// Code LOI of UNTDID 4451
        /// </summary>
        LOI,

        /// <summary>
        /// Code MCO of UNTDID 4451
        /// </summary>
        MCO,

        /// <summary>
        /// Code MDH of UNTDID 4451
        /// </summary>
        MDH,

        /// <summary>
        /// Code MKS of UNTDID 4451
        /// </summary>
        MKS,

        /// <summary>
        /// Code ORI of UNTDID 4451
        /// </summary>
        ORI,

        /// <summary>
        /// Code PAC of UNTDID 4451
        /// </summary>
        PAC,

        /// <summary>
        /// Code PAI of UNTDID 4451
        /// </summary>
        PAI,

        /// <summary>
        /// Code PAY of UNTDID 4451
        /// </summary>
        PAY,

        /// <summary>
        /// Code PKG of UNTDID 4451
        /// </summary>
        PKG,

        /// <summary>
        /// Code PKT of UNTDID 4451
        /// </summary>
        PKT,

        /// <summary>
        /// Code PRD of UNTDID 4451
        /// </summary>
        PRD,

        /// <summary>
        /// Code PRI of UNTDID 4451
        /// </summary>
        PRI,

        /// <summary>
        /// Code PUR of UNTDID 4451
        /// </summary>
        PUR,

        /// <summary>
        /// Code QIN of UNTDID 4451
        /// </summary>
        QIN,

        /// <summary>
        /// Code QQD of UNTDID 4451
        /// </summary>
        QQD,

        /// <summary>
        /// Code QUT of UNTDID 4451
        /// </summary>
        QUT,

        /// <summary>
        /// Code RAH of UNTDID 4451
        /// </summary>
        RAH,

        /// <summary>
        /// Code RET of UNTDID 4451
        /// </summary>
        RET,

        /// <summary>
        /// Code REV of UNTDID 4451
        /// </summary>
        REV,

        /// <summary>
        /// Code RQR of UNTDID 4451
        /// </summary>
        RQR,

        /// <summary>
        /// Code SAF of UNTDID 4451
        /// </summary>
        SAF,

        /// <summary>
        /// Code SIC of UNTDID 4451
        /// </summary>
        SIC,

        /// <summary>
        /// Code SIN of UNTDID 4451
        /// </summary>
        SIN,

        /// <summary>
        /// Code SLR of UNTDID 4451
        /// </summary>
        SLR,

        /// <summary>
        /// Code SPA of UNTDID 4451
        /// </summary>
        SPA,

        /// <summary>
        /// Code SPG of UNTDID 4451
        /// </summary>
        SPG,

        /// <summary>
        /// Code SPH of UNTDID 4451
        /// </summary>
        SPH,

        /// <summary>
        /// Code SPP of UNTDID 4451
        /// </summary>
        SPP,

        /// <summary>
        /// Code SPT of UNTDID 4451
        /// </summary>
        SPT,

        /// <summary>
        /// Code SRN of UNTDID 4451
        /// </summary>
        SRN,

        /// <summary>
        /// Code SSR of UNTDID 4451
        /// </summary>
        SSR,

        /// <summary>
        /// Code TCA of UNTDID 4451
        /// </summary>
        TCA,

        /// <summary>
        /// Code TDT of UNTDID 4451
        /// </summary>
        TDT,

        /// <summary>
        /// Code TRA of UNTDID 4451
        /// </summary>
        TRA,

        /// <summary>
        /// Code TRR of UNTDID 4451
        /// </summary>
        TRR
    }
}
