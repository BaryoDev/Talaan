# Erste Schritte

[English](../en/getting-started.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Diese Seite zeigt, wie eine Rechnung erstellt, gespeichert, wieder eingelesen und geprüft wird.

## Installieren

```xml
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
<PackageReference Include="Resibo.Rules.Germany" Version="0.1.0-preview.1" />
```

`Resibo` liest und schreibt Rechnungen. `Resibo.Rules.Germany` prüft sie und bringt `Resibo.Validation`
mit. Wird nur eines von beiden gebraucht, genügt das jeweilige Paket.

`Resibo` läuft unter .NET 8 oder neuer, .NET Framework 4.6.1 oder neuer und überall, wo .NET Standard 2.0
unterstützt wird. `Resibo.Pdf` braucht auf der älteren Plattform .NET Framework 4.6.2. Die Prüfung läuft
unter .NET 8 oder neuer und überall, wo .NET Standard 2.0 unterstützt wird.

Die Pakete liegen noch nicht auf nuget.org. Sie lassen sich im Ordner `einvoice` bauen; danach wird
`artifacts/packages` als Paketquelle eingetragen:

```bash
for project in src/*/*.csproj; do dotnet pack "$project" -c Release; done
dotnet nuget add source "$PWD/artifacts/packages" --name resibo
```

## Eine Rechnung erstellen

Der Namensraum ist `s2industries.ZUGFeRD`, wie in ZUGFeRD-csharp.

<!-- snippet: create -->
```csharp
.
```

Die Summen und die Aufschlüsselung der Umsatzsteuer berechnet das eigene Programm. Die Bibliothek schreibt,
was ihr übergeben wird. Summen, die nicht aufgehen, findet die Prüfung weiter unten.

## Speichern

Eine Rechnung kann in mehreren Formaten gespeichert werden.

<!-- snippet: save -->
```csharp
.
```

UBL und CII sind die beiden XML-Sprachen, die EN 16931 zulässt. XRechnung erlaubt beide. ZUGFeRD und
Factur-X verwenden CII.

Das Profil sollte immer angegeben werden. Ohne Angabe schreibt `Save` das ZUGFeRD-Profil Basic, wie es auch
ZUGFeRD-csharp tut.

## Eine Rechnung lesen

`Load` erkennt selbst, welches Format und welche Version eine Datei hat.

<!-- snippet: load -->
```csharp
.
```

## Vor dem Versand prüfen

<!-- snippet: check-descriptor -->
```csharp
.
```

`result.IsValid` sagt, ob die Prüfung bestanden ist, und `result.Findings` nennt die Befunde. Mehr dazu unter
[Rechnungen prüfen](checking-invoices.md).

## Gutschrift und Rechnungskorrektur

Das Wort *Gutschrift* hat zwei Bedeutungen. Im Umsatzsteuerrecht ist eine Gutschrift eine Rechnung, die der
Leistungsempfänger ausstellt. Im kaufmännischen Alltag ist damit oft eine Erstattung gemeint. Maßgeblich ist,
was das Dokument bewirkt, nicht wie es im Alltag heißt.

| Dokument | `InvoiceType` | Code |
| --- | --- | --- |
| Rechnung | `Invoice` | 380 |
| Kaufmännische Gutschrift (*credit note*) | `CreditNote` | 381 |
| Rechnungskorrektur | `Correction` | 384 |
| Gutschrift im Sinne des Umsatzsteuerrechts (*self-billed invoice*) | `SelfBilledInvoice` | 389 |

Eine Rechnungskorrektur nennt die Rechnung, die sie berichtigt:

<!-- snippet: correct -->
```csharp
.
```

## Auf der Kommandozeile

`Resibo.Cli` ist ein .NET-Werkzeug.

```bash
dotnet tool install --global Resibo.Cli --version 0.1.0-preview.1
```

<!-- snippet: cli/validate -->
```console
.
```
