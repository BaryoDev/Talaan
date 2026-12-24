# Differences from ZUGFeRD-csharp 18.0.1

EveryInvoice and EveryInvoice.Pdf have the same namespaces, types and signatures as ZUGFeRD-csharp and
ZUGFeRD.PDF-csharp 18.0.1. Output changes only where 18.0.1 wrote files that the published schemas or
rules reject, where it dropped or changed data of the invoice, or where its readers returned values that
are not in the file. This page lists every such change.

## Will my valid invoices change?

Only where 18.0.1 lost or changed data of your invoice. No file that was valid became invalid.

We wrote the same invoices with 18.0.1 and with EveryInvoice, and checked every pair that differs with the official
rules: KoSIT for XRechnung, schema and Schematron of ZUGFeRD and Factur-X for the rest. Most of the test invoices
use every property at once or miss mandatory ones, so most of the old files were invalid.

| Output | Files | Byte for byte the same | Different, old file invalid | Different, old file valid | Valid before, invalid now |
| --- | ---: | ---: | ---: | ---: | ---: |
| ZUGFeRD 1.0, all profiles | 6,539 | 297 | 6,223 | 19 | 0 |
| ZUGFeRD 2.0, all profiles | 10,027 | 837 | 9,177 | 13 | 0 |
| Factur-X / ZUGFeRD 2.3 Minimum | 1,830 | 3 | 1,827 | 0 | 0 |
| ... Basic WL | 1,830 | 316 | 1,498 | 16 | 0 |
| ... Basic | 1,830 | 296 | 1,520 | 14 | 0 |
| ... Comfort (EN 16931) | 1,830 | 66 | 1,763 | 1 | 0 |
| ... Extended | 2,678 | 2,482 | 190 | 6 | 0 |
| XRechnung 3.0, CII | 1,830 | 23 | 1,807 | 0 | 0 |
| XRechnung 3.0, UBL | 2,597 | 9 | 2,396 | 192 | 0 |
| **Total** | 30,991 | 4,329 | 26,401 | 261 | 0 |

The 261 valid files changed for these reasons, all of them lost or changed data. The numbers are explained below; one
file can have several.

| Files | Reason |
| ---: | --- |
| 190 | UBL: text of the payment means was lost (U24) |
| 82 | UBL: order line, standard item number or country of origin of a line was lost (U28) |
| 81 | UBL: subject code of a note was lost (U26) |
| 80 | UBL: due date of a credit note was lost (U5) |
| 29 | a code that was not in the loaded file had been invented (R1, R12) |
| 21 | tax number of the seller was lost in the small profiles (C13) |
| 21 | days and percentage of a cash discount were lost or changed (C18, U25, R9) |
| 21 | other data that was lost or changed (Z8, R14, U17, U18, U22, U2, R6, U13, R13, C14) |

The profiles XRechnung 1 and EReporting are not in the table, because there are no current official rules for them.
If you load a file and save it again, the changes under "Reading" apply too.

## How this list is checked

The numbers are used in `tests/Compat/Compat.Tests/KnownDifferences.cs`. That test writes the same
invoices with both packages and compares the bytes. Where they differ, it applies the rules below to the
old document. If anything else is left, the test fails.

For invoices that were loaded from a file, the test also looks into that file: a rule only counts if our
value is in it. `COMPAT_FILES=folder` compares all files of a folder, `COMPAT_REPORT=folder` writes what is
left. `TheRulesSeeMistakes` changes and removes every value of our output and checks that the rules do not
hide it.

`UndefinedCodes` sets every code of an invoice to numbers that are no member, `DamagedCodes` loads files in which one code
is unknown, empty, missing or written differently, and `CodeLookups` tries `Enum.TryParse`, `Enum.IsDefined`, `ToString` and
the attributes, all on both packages.

## Factur-X / ZUGFeRD 2.3 and XRechnung, CII

| No. | Profiles | Before | Now | Reason |
| --- | --- | --- | --- | --- |
| C1 | all but Extended | contact with `PersonName` and `DepartmentName` | `DepartmentName` only if there is no person name | BT-41 is one value, the Schematron allows one of the two |
| C2 | Minimum | addresses, IDs, tax breakdown, contract and more | only the elements of the Minimum schema | schema error |
| C3 | all | no `ApplicableHeaderTradeDelivery` without delivery data | empty element, if the invoice has a seller | the element is mandatory |
| C4 | all but Extended | date in `ContractReferencedDocument` | no date | rule CII-DT-027 |
| C5 | all but Extended | `SpecifiedLogisticsServiceCharge` | `SpecifiedTradeAllowanceCharge` with the same amount, text and tax; reason code FC if there is no text | schema error, and the sum of charges (BR-CO-12) was wrong without it |
| C6 | all | rate 0 on allowances and charges of VAT category O | no rate | BR-O-06, BR-O-07 |
| C7 | BasicWL, Basic | tax total in a second currency without `TaxCurrencyCode` | `TaxCurrencyCode` (BT-6) written | the second total is only allowed together with BT-6 |
| C8 | Basic | `CalculationPercent` on line allowances | not written | not in the Basic schema |
| C9 | Basic, Comfort | `ClassName`; contacts of parties other than seller and buyer | not written | not in EN 16931 |
| C10 | Basic, Comfort, Extended; category: all but Extended | comment lines without a name and with category O | name `TEXT`; category and rate of the first tax breakdown | BR-25; category O must not be mixed with others (BR-O-11 to BR-O-14) |
| C11 | all | quantities rounded to 4 decimals | all decimals, at least as many as before | the line total no longer matched the quantity |
| C12 | XRechnung | `#VERZUG#TAGE=30#PROZENT=5.00#` | `Verzugszinsen nach 30 Tagen: 5.00 %` | BR-DE-18 allows only `#SKONTO#` |
| C13 | Minimum, BasicWL, Basic | tax number of the seller (`FC`, BT-32) lost | written | lost data; the Factur-X 1.08 schema has it |
| C14 | Basic | gross price and price discount of a line lost | written, if there is one discount at most | lost data; the Basic schema has one discount |
| C15 | all but XRechnung | name and account number of the payer | only the IBAN | schema error |
| C16 | XRechnung | empty `IBANID`, and references without a number | left out | PEPPOL-EN16931-R008 |
| C17 | XRechnung | payment terms with a due date only have an empty `Description` | no `Description` | PEPPOL-EN16931-R008 |
| C18 | Basic WL, Basic, Comfort, XRechnung 1; also ZUGFeRD 1.0 and 2.0 | cash discount or late payment given by days and percentage without a description: not in the file | text of the payment terms, `#SKONTO#TAGE=14#PROZENT=2.00#`, in one group with the other terms and the first due date | lost data; the schema has one group and no element for days |
| C19 | all | attachment without a known file extension: `application/octet-stream` | the type that the loaded file had, e.g. `text/csv`; also in UBL and 2.0 | changed data |

## XRechnung, UBL

| No. | Before | Now | Reason |
| --- | --- | --- | --- |
| U1 | `AddressLine` before `CountrySubentity` | order of the schema | schema error |
| U2 | second and third address line of the delivery address missing or misplaced | `AdditionalStreetName` and `AddressLine` | BT-76, BT-165 |
| U3 | `DocumentTypeCode` and `schemeID` on every supporting document | only on the invoiced object (type 130) | UBL-SR-43 |
| U4 | card account without `NetworkID` | `NetworkID` with the value `NA` | mandatory in the schema |
| U5 | credit note with `ProjectReference`, due date lost | project as `AdditionalDocumentReference` of type 50, due date as `PaymentMeans/PaymentDueDate` | schema error; EN 16931 syntax binding |
| U6 | logistics service charges lost | document level charges, as in C5 | BR-CO-12 |
| U7 | several codes in one `CommodityClassification` | one group per code | schema error |
| U8 | rate on lines, allowances and charges of category O, none in the tax breakdown | the other way round | BR-O-05 to BR-O-07; BR-DE-14 |
| U9 | tax representative without name and VAT identifier | both written | BR-18, BR-56 |
| U10 | all documents of a line | only type 130 | the line can hold only BT-128 |
| U11 | percentage of a line allowance without base amount | no percentage | PEPPOL-EN16931-R041 |
| U12 | comment lines as in C10 | as in C10 | BR-25, BR-O-11 to BR-O-14 |
| U13 | quantities with 4, base quantity and price discount with 2 decimals | quantities with all decimals, price parts with up to 4 | a base quantity of 0.125 became 0.13 |
| U14 | empty elements such as `<cbc:CityName></cbc:CityName>` | left out | PEPPOL-EN16931-R008 |
| U15 | `NullReferenceException` for a debtor account without payment means, or a charge without tax | file is written | crash |

These values were dropped without a message, or came out changed. They are written now:

| No. | Data | Where |
| --- | --- | --- |
| U16 | `BusinessProcess` | `ProfileID`; the Peppol value stays the default |
| U17 | seller order number without a buyer order number | `SalesOrderID`; the mandatory `ID` is `NA` |
| U18 | second and further preceding invoices | one `BillingReference` each |
| U19 | tax point date and code of the tax breakdown | `TaxPointDate`, `InvoicePeriod/DescriptionCode` |
| U20 | tender or lot (document type 50) | `OriginatorDocumentReference` instead of a supporting document |
| U21 | link of a supporting document (`URIID`) | `Attachment/ExternalReference/URI` |
| U22 | payee | `PayeeParty`, unless it is the seller |
| U23 | scheme of the delivery location, and its `GlobalID` | `DeliveryLocation/ID` |
| U24 | payment means text, account number without IBAN, mandate without debtor account | `PaymentMeansCode/@name` in the first group only (UBL-SR-46), `ID`, `PaymentMandate` |
| U25 | cash discount and late payment terms given by days and percentage | text of the payment terms, `#SKONTO#TAGE=14#PROZENT=2.00#` |
| U26 | subject code of a note | `#AAI#` before the text |
| U27 | department of a contact without a person name | `Contact/Name` |
| U28 | order line, standard item number and country of origin of a line | `OrderLineReference`, `StandardItemIdentification`, `OriginCountry` |
| U29 | sub-lines or payments to third parties, which are only valid in the XRechnung extension | `CustomizationID` of the extension, `...xrechnung_3.0#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0` |
| U30 | credit notes: a loaded `CreditNote` with a type such as 380 or 326 became an `Invoice`; types without a mapping, such as 751, gave a `NotImplementedException` | a loaded document keeps its root element until `Type` changes. Otherwise 81, 83, 261, 262, 296, 308, 381, 396, 420, 458, 502, 503 and 532 are credit notes, all others invoices |
| U31 | a line whose `ParentLineID` is not in the invoice was missing | a line of its own |
| U32 | sub-lines that are only a sum got `InvoicedQuantity` 0 without a unit and a price of 0 | neither of them |
| U33 | payments to third parties of the XRechnung extension (BG-DEX-09), new property `ThirdPartyPayments` | `PrepaidPayment` |

Also in UBL:

- Lines are nested correctly at any depth. Before, a line in a parent line could be written more than
  once, and lines that contain each other ended the process with a stack overflow. Now more than 100
  levels give an `UnsupportedException`, and so does a `ParentLineID` that leads back to the line itself.
- The accounting cost of a line (BT-133) is written.

## ZUGFeRD 1.0

| No. | Before | Now | Reason |
| --- | --- | --- | --- |
| V1 | `PaymentReference` after `InvoiceCurrencyCode` | before it | order of the schema |
| V2 | `ReferenceTypeCode` before `ID` in additional documents | after it | order of the schema |
| V3 | `currencyID` on `CalculationPercent` | no attribute | not in the schema |
| V4 | delivery date of a line after the delivery note | before it | order of the schema |
| V5 | party `Description`, `DirectDebitMandateID` | not written | not in the schema |

## ZUGFeRD 2.0

This version is outdated. These changes make its files follow the 2.0.1 schema and Schematron.

| No. | Profiles | Before | Now |
| --- | --- | --- | --- |
| Z1 | Minimum, BasicWL | lines, contacts, supporting documents, payment text, account holder and BIC | not written |
| Z2 | all | comment lines had only the comment | complete line, name `TEXT`, tax as in C10 |
| Z3 | Basic, Comfort | documents of a line in the wrong place | only the invoiced object (type 130), in the settlement, in Comfort |
| Z4 | Extended | wrong order and date format in supporting documents and delivery notes | order of the schema |
| Z5 | all but Extended | elements that only Extended has: line status, included products, delivery notes, invoicer, dates of references, content codes, basis and reason of a price discount | not written |
| Z6 | all but Extended | service charges as `SpecifiedLogisticsServiceCharge` | charges, as in C5 |
| Z7 | all but Extended | discount and penalty elements in the payment terms | in the text of the terms; no text in Minimum and BasicWL |
| Z8 | BasicWL, Basic, Comfort | delivery address lost | written |
| Z9 | Minimum, BasicWL, Basic | second tax total | not written |
| Z10 | all | rate on lines, allowances and charges of category O | no rate |
| Z11 | all | `GermanBankleitzahlID`, account number of the payer | not written |
| Z12 | all | no delivery element without delivery data | empty element, if the invoice has a seller |

What is left: Minimum and BasicWL accept only the invoice type 751, which `Type` must say.
Exemption codes must be in lower case in 2.0, and `UseStrictProfiles()` writes them so.

## Reading

| No. | Before | Now |
| --- | --- | --- |
| R1 | a missing or unknown reason code became the first code of the list (41 or AA), which was written on the next save | `null` |
| R2 | a missing base amount in UBL became 0 | `null`, and the currency comes from the amount |
| R3 | the SEPA creditor identifier in UBL was read as ID of the seller or payee | only as creditor identifier |
| R4 | supporting documents in UBL had type code 0 | `ReferenceDocument` (916). A document of a line without a type has no type code |
| R5 | name and VAT identifier of the tax representative in UBL were not read | read |
| R6 | the accounting cost of a UBL line was read as that of the invoice | belongs to the line |
| R7 | header values in UBL could come from any element with the same name, for example the preceding invoice of a line | only from the header |
| R8 | a UBL line repeated values of its sub-lines (quantity, unit, prices, exemption) and documents of other lines. A line with a quantity but no unit got the unit of the first line | only its own values; a line without a quantity has 0, one without a unit has none |
| R9 | `#SKONTO#` and `#VERZUG#` lines of the payment terms in UBL were text; in CII, lines with a mistake such as `PROZENT=2,00` were read in part and written back changed or not at all | exact lines are read as `PaymentTerms` with days, percentage and base amount, in UBL too. The first one has the remaining text as `Description`. Lines with a mistake stay text. Spaces around lines are dropped |
| R10 | a UBL note was cut at a `#` in the text | cut only at a leading subject code such as `#AAI#` |
| R11 | the data of U5 and U16 to U28 was not read from UBL | read. A document of type 50 in a credit note is the project |
| R12 | a missing or unknown code became the first code of its list, which was written on the next save: currency AED, tax type AAA, tax category A, invoice type 71, note codes, accounting account type 0. A number that is no code became the code at that position in the list: unit `7` became `CEL`, `0` became `3B`. `0321` became `321`. In a tax of an advance payment, such a number was read as a tax type or category | `null`. `Currency`, `Type` and the scheme of a tax number cannot be `null`, they are `Unknown`, and `Save` throws an `UnsupportedException` until they are set. An identifier or address whose scheme is unknown is written without scheme, or not at all where the scheme is mandatory. An advance payment without a known tax type or category gives a `MissingDataException`, as before for unknown letters |
| R13 | 3,200 codes of the current lists were not known, for example the units `A9` and `MIK`, reference types, note subjects, ID schemes `0246` and `XR01`, item list `CVD`, invoice type 935. Every UBL tax scheme but `VAT` was `Unknown` | known. No number of an old enum member changed, the new members have numbers from 10000, see "Codes that are not known". UBL tax schemes other than `VAT` are `FC` (BT-32) |
| R14 | a CII tax number with the scheme `VAT` became `FC` | `VA` |
| R15 | the tax currency AED was read as missing, and with it the tax total in that currency | read |
| R16 | CII files with the identifier of the XRechnung extension had the profile `Unknown`, those of XRechnung CVD could not be loaded, and `Save` replaced both identifiers, in UBL too | `Profile.XRechnung`; `Save` with this profile keeps the identifier |
| R17 | a creditor identifier at the payee in UBL was not read | read; it is written at the seller |
| R18 | the seller ID was only read from the first `PartyIdentification` in UBL, a second identifier with a scheme was not read | from any; a second identifier with a scheme is the `ID` with that scheme |
| R19 | numbers with other characters were read wrong: `1,50` as 150, `(12)` as -12, `1e3` as 1000 | not read: `null`, or 0 where the property cannot be `null`. Only sign, digits, point and surrounding spaces are allowed |
| R20 | dates with a time zone such as `2026-01-31Z` or `2026-01-31-05:00` and impossible dates such as `2026-02-31` gave an exception in UBL | the time zone is dropped; an impossible date is `null` |
| R21 | the exemption reason and code of a UBL line were not read | read |
| R22 | a UBL sub-line with the same `ID` as another one was dropped | read |
| R23 | an attachment that is not base64 gave a `FormatException` | `null` |
| R24 | a numeric code with spaces or line breaks around it was read wrong: invoice type ` 380 ` as a number that is no type, scheme ` 0088 ` as `0090` | read without the spaces |

Everything of R12, R19, R20 and R23 that could not be read is listed in `InvoiceDescriptor.ReadProblems`, with
path, text and reason. `Load` does not throw for it, so that a switch does not stop your import. Use
`InvoiceDescriptor.Load(file, strict: true)` to get an `InvoiceReadException` instead.

Also:

- UBL credit notes are recognised with any namespace prefix. Before, only `ubl:`, `ns0:` or none worked.
- A file that has an invoice only inside of another element is rejected with an `UnsupportedException`.
  Before, it gave a `NullReferenceException` or `XPathException`.
- Files with a document type (DTD) are rejected with an `XmlException`. So are files with more than 256
  nested elements or larger than 512 MB. Entities are never expanded, nothing is loaded
  from disk or network.
- Files are closed after reading or writing, also after an error.
- Dates, codes and file types no longer depend on the culture of the thread. In Turkish, Arabic or Thai
  settings, 18.0.1 could write wrong dates or fail to recognise codes.

## Codes that are not known

What code for 18.0.1 can rely on, and what is different:

- **A numeric code that is in no list** is kept as in 18.0.1, for example unit `999` or invoice type `9123`. The
  property has this number, `Enum.IsDefined` is false, `ToString()` gives the digits, and `Save` writes it back.
  It is also in `ReadProblems`. This is not the case for `0`, for numbers with a leading zero, and for numbers that
  belong to another member (R12).
- **Any other unknown code, or none,** is `null` or `Unknown` (R12). In 18.0.1 it was the first member. Code that
  compares with that member, for example `invoice.Currency == CurrencyCodes.AED` or
  `invoice.Type == InvoiceType.RequestForPayment`, to find a missing value must compare with `Unknown` or `null`.
- **Numbers that were no member in 18.0.1 are still none.** `(QuantityCodes)999` is written as `999`. The new members
  have numbers from 10000.
- `CurrencyCodes.Unknown` and `InvoiceType.Unknown` are new. A `switch` or a table over all members sees them. They have
  an `EnumStringValue` attribute like the others, so a table that is built from the attributes still works.
- **The lists are longer.** `Enum.TryParse` accepts names now that it refused before, for example `ZZZ` for
  `ReferenceTypeCodes`, and a list in a user interface that is filled from an enum has more entries:

| Enum | Members in 18.0.1 | Now |
| --- | ---: | ---: |
| `CurrencyCodes` | 178 | 181 |
| `DesignatedProductClassificationClassCodes` | 185 | 186 |
| `ElectronicAddressSchemeIdentifiers` | 97 | 106 |
| `GlobalIDSchemeIdentifiers` | 235 | 249 |
| `InvoiceType` | 61 | 63 |
| `QuantityCodes` | 167 | 2,162 |
| `ReferenceTypeCodes` | 38 | 818 |
| `SubjectCodes` | 27 | 401 |
| `TaxExemptionReasonCodes` | 87 | 106 |

## Members of older versions

18.0.1 has no `AddTradeAllowanceCharge`, `UnitQuantity` and other members of 16.x and 17.x. EveryInvoice has the ones that
cannot change the meaning of code for 18.0.1. They are marked as obsolete. The
[guide for the switch](en/switch-from-zugferd-csharp.md#from-version-16-or-17) lists them. A tool that lists or stores all
properties by reflection, such as a JSON serializer, sees `UnitQuantity` next to `NetQuantity`, with the same value. The
lists `Notes`, `SellerTaxRegistration`, `BuyerTaxRegistration`, `CreditorBankAccounts`, `DebitorBankAccounts` and
`ApplicableProductCharacteristics` have a public setter again.

## Saving to a file

`Save(path, ZUGFeRDVersion.Version23, Profile.BasicWL)` works. Before, only the overload with a stream
accepted this profile.

The file is only touched when the invoice is complete. Before, an exception while saving left an existing file
empty or cut off.

## PDF

| Before | Now | Reason |
| --- | --- | --- |
| metadata claims PDF/A-3a with an empty structure tree | PDF/A-3b, no structure tree | level a needs a tagged document, and the tags of the source are not copied |
| ZUGFeRD 2.0: extension schema declares the namespace of version 1 | declares the namespace that is used | veraPDF 6.6.2.3.1-1 and -2 |
| files with a password claim PDF/A | no such claim | PDF/A forbids encryption |
| dates in UTC but with the local offset | UTC with offset 0 | wrong by the offset |
| creator and producer `S2 Industries` | `EveryInvoice.Pdf` | our own name |
| missing Arial, Times New Roman or Courier New: font not embedded | Liberation Sans, Serif or Mono, if installed; they have the same character widths | all fonts must be embedded |
| bold and italic could be embedded with the regular font | the matching style, if installed | wrong widths |

`InvoicePdfProcessor.LoadFromPdf` also finds an invoice that is only in the list of embedded files, and a file
entry with only a `UF` name or stream.

If a PDF holds several different XML files that could be the invoice, 18.0.1 took the first one it found. Now:

- If number, issue date, name of the seller, currency and total with VAT are the same in all of them, it is one
  invoice in several formats, for example ZUGFeRD 1.0 beside ZUGFeRD 2. A file with invoice lines is taken before one
  without, then the newest format. File name and `AFRelationship` decide between equals.
- If one of these values differs or cannot be read, an `UnsupportedException` names the files.

`EveryInvoice.Validation` uses the same rule, so the invoice that was checked is the one that is read. It also tells which
file was used, `LoadFromPdf` does not.

The source PDF must still bring what PDF/A needs. Fonts that are neither embedded nor installed,
encryption or forbidden actions in the source are not repaired. `eng/verapdf/check.sh` checks files.

## Known problems that are still there

These are known and unchanged, because the inherited tests expect the old output, the invoice data
itself does not fit the profile, or the change needs more than a correction.

- Unit prices are rounded to 4 decimals. With more decimals, PEPPOL-EN16931-R120 can fail, and a
  tiny price such as 0.00004 becomes 0. Use the option `UseExactUnitPrices()` for such prices, see below.
- Extended writes both `PersonName` and `DepartmentName` of a contact. The Factur-X 1.08 Schematron
  rejects this. Set only one of them, or use the option below.
- Basic writes product characteristics, which its schema does not have. The same option leaves them out.
- UBL has no `GlobalID` of the seller if there is also an `ID`. The same option writes both. An invoice that was
  loaded from UBL keeps both without it.
- Basic and BasicWL have no rounding amount. Their schemas have no element for it, so an invoice with one
  fails BR-CO-16. Use Comfort.
- Sub-lines are only valid in Extended. In the other profiles their amounts are counted twice (BR-CO-10).
- Gross prices are only written together with a price discount, except in Extended. Without one, the gross price
  equals the net price. `UseStrictProfiles()` writes it.
- The creditor identifier (BT-90) is only written with a direct debit. `UseStrictProfiles()` writes it with other
  payment means too, except in XRechnung.
- Several payment terms that all have a text give several groups in Basic and Comfort. Their schemas have one.
- UBL files of another country, such as Peppol BIS, are saved with the identifier of XRechnung, because
  `Profile` has no value for them.
- CII files with the French profile EXTENDED-CTC-FR cannot be loaded.
- Card numbers are written as given. BR-51 allows only the last 4 to 6 digits.
- What a format has no place for is left out without a message. `docs/data-coverage.md` lists it.

## New options

They are off by default, so a switch does not change your files.

```csharp
var options = InvoiceOptionsBuilder.Create()
    .UseExactUnitPrices()   // all decimals of unit prices
    .UseStrictProfiles()    // follow the profile where the default keeps the output of 18.0.1
    .Build();
invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII, options);
```
