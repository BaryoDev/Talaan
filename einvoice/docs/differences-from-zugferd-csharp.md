# Differences from ZUGFeRD-csharp 18.0.1

Resibo and Resibo.Pdf have the same namespaces, types and signatures as ZUGFeRD-csharp and
ZUGFeRD.PDF-csharp 18.0.1. Output changes only where 18.0.1 wrote files that the published schemas or
rules reject, or where its readers returned values that are not in the file. This page lists every such
change.

The numbers are used in `tests/Compat/Compat.Tests/KnownDifferences.cs`. That test writes the same
invoices with both packages and compares the bytes. Where they differ, it applies the rules below to the
old document. If anything else is left, the test fails.

ZUGFeRD 2.0 output (`Version20`) is unchanged.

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

Also in UBL:

- Lines are nested correctly at any depth. Before, a line in a parent line could be written more than
  once, and lines that contain each other ended the process with a stack overflow. Now more than 100
  levels give an `UnsupportedException`.
- The accounting cost of a line (BT-133) is written.

## ZUGFeRD 1.0

| No. | Before | Now | Reason |
| --- | --- | --- | --- |
| V1 | `PaymentReference` after `InvoiceCurrencyCode` | before it | order of the schema |
| V2 | `ReferenceTypeCode` before `ID` in additional documents | after it | order of the schema |
| V3 | `currencyID` on `CalculationPercent` | no attribute | not in the schema |
| V4 | delivery date of a line after the delivery note | before it | order of the schema |
| V5 | party `Description`, `DirectDebitMandateID` | not written | not in the schema |

## Reading

| No. | Before | Now |
| --- | --- | --- |
| R1 | a missing reason code became the first code of the list (41 or AA), which was written on the next save | `null` |
| R2 | a missing base amount in UBL became 0 | `null`, and the currency comes from the amount |
| R3 | the SEPA creditor identifier in UBL was read as seller ID | only as creditor identifier |
| R4 | supporting documents in UBL had type code 0 | `ReferenceDocument` (916) |
| R5 | name and VAT identifier of the tax representative in UBL were not read | read |
| R6 | the accounting cost of a UBL line was read as that of the invoice | belongs to the line |
| R7 | header values in UBL could come from any element with the same name | only from the header |
| R8 | a UBL line repeated values of its sub-lines and documents of other lines | only its own values |

Also:

- UBL credit notes are recognised with any namespace prefix. Before, only `ubl:`, `ns0:` or none worked.
- Files with a document type (DTD) are rejected with an `XmlException`. So are files with more than 256
  nested elements or larger than 512 MB. Entities are never expanded, nothing is loaded
  from disk or network.
- Files are closed after reading or writing, also after an error.
- Dates, codes and file types no longer depend on the culture of the thread. In Turkish, Arabic or Thai
  settings, 18.0.1 could write wrong dates or fail to recognise codes.

## Saving to a file

`Save(path, ZUGFeRDVersion.Version23, Profile.BasicWL)` works. Before, only the overload with a stream
accepted this profile.

## PDF

| Before | Now | Reason |
| --- | --- | --- |
| metadata claims PDF/A-3a with an empty structure tree | PDF/A-3b, no structure tree | level a needs a tagged document, and the tags of the source are not copied |
| ZUGFeRD 2.0: extension schema declares the namespace of version 1 | declares the namespace that is used | veraPDF 6.6.2.3.1-1 and -2 |
| files with a password claim PDF/A | no such claim | PDF/A forbids encryption |
| dates in UTC but with the local offset | UTC with offset 0 | wrong by the offset |
| creator and producer `S2 Industries` | `Resibo.Pdf` | our own name |
| missing Arial, Times New Roman or Courier New: font not embedded | Liberation Sans, Serif or Mono, if installed; they have the same character widths | all fonts must be embedded |
| bold and italic could be embedded with the regular font | the matching style, if installed | wrong widths |

The source PDF must still bring what PDF/A needs. Fonts that are neither embedded nor installed,
encryption or forbidden actions in the source are not repaired. `eng/verapdf/check.sh` checks files.

## Known problems that are still there

These are known and unchanged, because the inherited tests expect the old output, the invoice data
itself does not fit the profile, or the change needs more than a correction.

- Unit prices are rounded to 4 decimals. With more decimals, PEPPOL-EN16931-R120 can fail. Give the price
  for a larger base quantity instead.
- Extended writes both `PersonName` and `DepartmentName` of a contact. The Factur-X 1.08 Schematron
  rejects this. Set only one of them.
- Basic writes product characteristics, which its schema does not have.
- Basic and BasicWL have no rounding amount. An invoice with one fails BR-CO-16.
- Sub-lines are only valid in Extended. In the other profiles their amounts are counted twice (BR-CO-10).
- ZUGFeRD 2.0 output does not always follow its schema. The version is outdated, use 2.3.
- UBL output leaves out: payee, seller GlobalID, all but the first preceding invoice, seller order number
  without buyer order number, links to external documents, note subject codes, order line reference,
  standard item number, country of origin, tax point date and payment means text.
- UBL output leaves out payment terms that have no description, for example a cash discount given only
  by days and percentage. Set the description.
- Card numbers are written as given. BR-51 allows only the last 4 to 6 digits.
