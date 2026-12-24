# Questions and answers

[Deutsch](../de/faq.md) | [All guides](../../README.md#guides)

## Is my invoice legally correct if it passes?

Not necessarily. A pass means that the listed rules were run and none of them failed. The rules look at form,
sums and codes. They cannot see whether the VAT rate is right for the goods, or whether the delivery took place.

## Is this the successor of ZUGFeRD-csharp?

It is an independent continuation of the open source code. The original author has nothing to do with it. He
offers his own commercial successor.

## Will it stay free?

The code is under the Apache License 2.0 and the included rules under the licences of their publishers. You may
use both in commercial programs. Versions that have been published stay under their licence.

## Does the EUPL of the European rules affect my program?

`EveryInvoice.Rules.EN16931` contains the official files unchanged, under the EUPL 1.2. Your own code only uses the
package. If you pass the package on, its licence text and notices must go with it. This is our reading and not
legal advice.

## Why is the result different from another online checker?

Usually because the other one uses other rules or another version. Compare `RulesChecked` with what the other
tool names. If the official KoSIT validator with the same configuration gives a different verdict, that is an
error in EveryInvoice. Please report it.

## Why do I get "no verdict"?

The invoice declares a profile that none of the loaded rule sets knows. `ProfileId` shows the profile. Common
cases are ZUGFeRD profiles such as BASIC or EXTENDED when only the German rules are loaded (add
`FacturXRules.Current`), Peppol invoices, and XRechnung versions before 3.0. See
[Countries and rules](countries-and-rules.md).

## What is a Leitweg-ID, and where does it go?

It is the address of a public office in Germany, given by the office itself. In the invoice it is the buyer
reference (BT-10). In code that is `InvoiceDescriptor.ReferenceOrderNo`. If it is missing, the check reports
`BR-DE-15`.

## Are messages in German possible?

The official texts of the XRechnung rules are German, those of the European rules are English. EveryInvoice does not
translate them. For common rules there are short explanations in both languages (`Hint` and `HintGerman`, or
`--german` on the command line).

## Does it need Java, Saxon or a server?

No. The rules run in your process. Nothing is sent anywhere. The only command that uses the network is
`everyinvoice rules fetch`.

## Does it work with trimming and native AOT?

The checker, the European and the German rules are built with the trimming and AOT analysers switched on. We
have not tested every combination. `EveryInvoice` and `EveryInvoice.Pdf` make no such promise.

## Does it send invoices?

No. It has no Peppol access point, no connection to KSeF and no e-mail.
