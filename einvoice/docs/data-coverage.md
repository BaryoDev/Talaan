# What each format can hold

`InvoiceDescriptor` has more properties than any single format. `Save` leaves out what the chosen format or
profile has no place for, without an exception, as in ZUGFeRD-csharp. This page lists those properties.

The list is measured: one invoice with every property, changed one property at a time, written in each
format and read back. To repeat it:

```
dotnet run --project tests/Compat/Compat.New -c Release -- coverage
```

The output has one line for each format and property: `kept` (the reader returns the value), `written` or
`elsewhere` (in the file, but the reader returns it rounded, in another form or in another property),
`lost` (not in the file).

If your data does not fit, choose the smallest format that keeps it: Extended keeps the most, but XRechnung
is what German public buyers accept.

## Left out by profile (ZUGFeRD 2.3 / Factur-X, CII)

Each profile also leaves out what the profiles below it in this table leave out.

| Profile | Left out |
| --- | --- |
| Extended | the general list at the end of this page |
| Comfort, XRechnung | invoicer, invoicee, ship-from; ship-to and ultimate ship-to of a line; delivery note; status, parent line and item details of a line (batch, brand, model, industry number, included products, package and free quantity); order number, contract, delivery note and seller order of a line (only the line number of the order is kept); advance payments; transport mode; terms of delivery; fax and department of contacts; address, contact and trading name of the payee; dates of order, contract, despatch and receiving advice; content codes of notes; document name and test flag; exemption reason of a line; text, percentage and base amount of a price discount |
| Comfort | bank name; the general list. Ultimate ship-to is kept only in XRechnung, for the readers of the old package |
| Basic | contacts; supporting documents; seller order number; receiving advice; project; payment means text, card, BIC, account holder; trading name of the buyer; `Description` of parties; rounding amount; seller and buyer item numbers, item description, classification, country of origin, order line and accounting account of a line; subject of line notes; base amount and percentage of line allowances; second tax registration of the seller other than the tax number |
| Basic WL | all lines |
| Minimum | everything except number, date, type, currency, seller and buyer name, seller country, legal organisations, tax registrations of the seller, buyer reference, order number, business process and the totals (without line total, allowances, charges and prepaid amount) |

## Left out by UBL (XRechnung)

Compared with XRechnung in CII:

| Property | What happens |
| --- | --- |
| `UltimateShipTo`, `ShipToContact`, `ShipTo.SpecifiedLegalOrganization` | left out, not in the XRechnung standard either |
| `SpecifiedProcuringProject.Name` | left out, only the ID is kept |
| `SubjectCode` of a line note | left out, the text is kept |
| `ClassName` of an item classification | left out |
| `Payee.Description`, `ShipTo.Description` | left out |
| ID, GlobalID and contact name of the seller tax representative | left out, name, address and VAT identifier are kept |
| `ID` of a bank account (not the IBAN) | written if there is no IBAN |
| `ShipTo.GlobalID` | written if there is no `ID` |
| `Seller.GlobalID` | written if there is no `ID`, or with `UseStrictProfiles()` |
| `ChargePercentage` without `BasisAmount` | left out, the rules want both |
| `GrossUnitPrice` without a price discount | left out, see below |
| more than one price discount on a line | only the first is written |
| service charges | written as document level charges |
| `GlobalID` of buyer or payee with another scheme than GLN | written, but read back as `ID` with that scheme |

## Left out by the older versions

| Version | Left out, compared with 2.3 Extended |
| --- | --- |
| ZUGFeRD 1.0 | third address line and region; billing period of the invoice; legal organisations; electronic addresses; contract; seller order number; despatch and receiving advice; project; tax representative; invoicer; attachments; card; rounding amount; tax point; second tax total; accounting accounts; preceding invoices; item characteristics, classification and origin; allowances of a line; advance payments |
| ZUGFeRD 2.0 | legal organisations; electronic addresses; contract; despatch advice; project; name and link of supporting documents; all but the first preceding invoice; accounting accounts; classification and origin; allowances of a line; advance payments; item details as in Comfort |

Use 2.3 for new invoices.

## Left out by every format

| Property | Instead |
| --- | --- |
| `SchemeID` of `Party.ID` in CII | use `GlobalID` |
| `ContactName` of seller, buyer and ship-to | use `SetSellerContact`, `SetBuyerContact` or `ShipToContact` |
| exemption reason with category S | only allowed for categories without tax |
| `BankName`, `Bankleitzahl` | only in ZUGFeRD 1.0 |
| name and account number of the payer | only in XRechnung; the IBAN is in all profiles with payment data |
| due date of the second and further payment terms | only in Extended. The other profiles have one due date |
| `SEPACreditorIdentifier`, `SEPAMandateReference` | the first is only written with a direct debit; UBL and XRechnung want both only there |
| `Tax` of a line allowance | the tax of the line applies |
| `LineID` of header documents | no element |
| base amount, exemption reason and tax point in `Tax` of allowances and advance payments | only type, category and rate exist there |

Two values are easy to lose without noticing:

- `GrossUnitPrice` is only written in Comfort, XRechnung, Basic and UBL if the line has a price discount
  (`AddTradeAllowance`). Without one it equals the net price and says nothing. `UseStrictProfiles()` writes it in
  CII.
- Unit prices are rounded to 4 decimals. `InvoiceOptionsBuilder.UseExactUnitPrices()` writes all of them.

## What loading and saving a file does not keep

Measured with `tests/Compat/official/RoundTrip`, which loads a file, saves it in the same format and compares all
elements. All 178 valid XRechnung files of the official test suite 3.0 that we have can be loaded and stay valid
after saving. These things change or get lost:

| Element | What happens |
| --- | --- |
| third and further identifiers of the seller (BT-29) | left out; CII keeps one `ID` and one `GlobalID` |
| exemption reason of a line | left out in XRechnung, the header has it |
| scheme of a document number (`IssuerAssignedID/@schemeID`) and of a buyer `ID` in CII | left out |
| tax number `FC` of the buyer in CII | left out |
| creditor identifier at the payee in UBL | written at the seller |
| tax scheme of BT-32 in UBL | becomes `ID` |
| network of a card | becomes `NA` |
| time zones and times of dates | left out |
| lines of the payment terms | text first, then `#SKONTO#` lines; spaces around lines are dropped |
| unit prices with more than 4 decimals | rounded, unless `UseExactUnitPrices()` is used |
| second attachment or name in one document reference | left out |
| tax amount of a line and names of tax categories in UBL | left out |
| billing reference, period code and tax point code of a line | left out |
| seller, manufacturer or serial number of an item | left out |
| payer, currency exchange, quotation (Factur-X Extended) | left out |
| `UBLVersionID` | left out |
| `CustomizationID` of a specification other than XRechnung | becomes that of XRechnung |

An attachment that is not base64, an unknown code, or a number or date that cannot be read is listed in
`InvoiceDescriptor.ReadProblems`.
