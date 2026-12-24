# Fragen und Antworten

[English](../en/faq.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

## Ist eine Rechnung rechtlich richtig, wenn sie die Prüfung besteht?

Nicht unbedingt. Bestanden heißt, dass die genannten Regeln ausgeführt wurden und keine verletzt ist. Die Regeln betrachten
Form, Summen und Codes. Ob der Umsatzsteuersatz zur Ware passt oder ob die Lieferung stattgefunden hat, sehen sie nicht.

## Ist das der Nachfolger von ZUGFeRD-csharp?

Es ist eine unabhängige Fortführung des quelloffenen Codes. Der ursprüngliche Autor hat damit nichts zu tun. Er bietet einen
eigenen, kommerziellen Nachfolger an.

## Bleibt es kostenlos?

Der Code steht unter der Apache License 2.0, die enthaltenen Regeln unter den Lizenzen ihrer Herausgeber. Beides darf auch in
kommerziellen Programmen verwendet werden. Veröffentlichte Versionen bleiben unter ihrer Lizenz.

## Wirkt sich die EUPL der europäischen Regeln auf das eigene Programm aus?

`EveryInvoice.Rules.EN16931` enthält die amtlichen Dateien unverändert, unter der EUPL 1.2. Der eigene Code verwendet das Paket
nur. Wird das Paket weitergegeben, gehören Lizenztext und Hinweise dazu. So verstehen wir die Lizenz; eine Rechtsberatung
ist das nicht.

## Warum weicht das Ergebnis von einer anderen Online-Prüfung ab?

Meist verwendet die andere Prüfung andere Regeln oder eine andere Version. Ein Vergleich von `RulesChecked` mit den Angaben
des anderen Werkzeugs klärt das. Kommt der amtliche Validator der KoSIT mit derselben Konfiguration zu einem anderen
Ergebnis, ist das ein Fehler in EveryInvoice. Bitte melden.

## Warum gibt es „kein Ergebnis“?

Die Rechnung nennt ein Profil, das keiner der geladenen Regelsätze kennt. `ProfileId` zeigt das Profil. Häufige Fälle sind
ZUGFeRD-Profile wie BASIC oder EXTENDED, wenn nur die deutschen Regeln geladen sind (dann `FacturXRules.Current`
hinzufügen), Peppol-Rechnungen und XRechnung vor Version 3.0. Siehe
[Länder und Regeln](countries-and-rules.md).

## Was ist eine Leitweg-ID, und wohin gehört sie?

Sie ist die Adresse einer Behörde in Deutschland und wird von der Behörde selbst mitgeteilt. In der Rechnung ist sie die
Käuferreferenz (BT-10), im Code `InvoiceDescriptor.ReferenceOrderNo`. Fehlt sie, meldet die Prüfung `BR-DE-15`.

## Gibt es Meldungen auf Deutsch?

Die amtlichen Texte der XRechnung-Regeln sind deutsch, die der europäischen Regeln englisch. EveryInvoice übersetzt sie nicht. Zu
häufigen Regeln gibt es kurze Erläuterungen in beiden Sprachen (`Hint` und `HintGerman` oder `--german` auf der
Kommandozeile).

## Sind Java, Saxon oder ein Server nötig?

Nein. Die Regeln laufen im eigenen Prozess, und es wird nichts übertragen. Der einzige Befehl, der das Netz benutzt, ist
`everyinvoice rules fetch`.

## Funktionieren Trimming und Native AOT?

Die Prüfung, die europäischen und die deutschen Regeln werden mit eingeschalteten Analysen für Trimming und AOT gebaut. Nicht
jede Kombination wurde getestet. Für `EveryInvoice` und `EveryInvoice.Pdf` gibt es keine solche Zusage.

## Versendet EveryInvoice Rechnungen?

Nein. Es gibt keinen Peppol-Zugangspunkt, keine Verbindung zu KSeF und keinen E-Mail-Versand.
