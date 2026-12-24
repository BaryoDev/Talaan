# Umstieg von ZUGFeRD-csharp

[English](../en/switch-from-zugferd-csharp.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

`Resibo` ersetzt `ZUGFeRD-csharp` 18.0.1, und `Resibo.Pdf` ersetzt `ZUGFeRD.PDF-csharp` 18.0.1. Alle
öffentlichen Typen, Member, Standardwerte und Enum-Zahlen sind gleich. Ein Test vergleicht sie für jedes
Zielframework mit den veröffentlichten Paketen. In den meisten Projekten ändert sich eine Zeile.

## Den Paketverweis ändern

```xml
<!-- vorher -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- nachher -->
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
```

Danach neu bauen. Der Code bleibt, wie er ist, auch `using s2industries.ZUGFeRD;`. Wird die Änderung
zurückgenommen, ist der alte Stand wieder da.

Bei einer Version vor 18.0.1 empfiehlt sich zuerst die Aktualisierung auf 18.0.1. Wenn alle Meldungen des
Compilers behoben sind, folgt der Umstieg.

## PDF-Paket

```xml
<!-- vorher -->
<PackageReference Include="ZUGFeRD.PDF-csharp" Version="18.0.1" />
<!-- nachher -->
<PackageReference Include="Resibo.Pdf" Version="0.1.0-preview.1" />
```

`Resibo.Pdf` bringt `Resibo` mit. Nennt das Projekt beide alten Pakete, werden beide Zeilen geändert. Das alte
und das neue Paket zusammen lassen sich nicht übersetzen, weil sie dieselben Typnamen enthalten (Fehler CS0433
oder CS0121).

## Zentrale Paketverwaltung

Mit einer `Directory.Packages.props` steht die Version dort, und die Projektdatei enthält nur den Namen. Beides
wird geändert.

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="Resibo" Version="0.1.0-preview.1" />
```

```xml
<!-- die Projektdatei -->
<PackageReference Include="Resibo" />
```

## Ein anderes Paket braucht ZUGFeRD-csharp noch

Dieser Befehl zeigt, wer das alte Paket mitbringt:

```bash
dotnet nuget why YourProject.csproj ZUGFeRD-csharp
```

Ist es ein eigenes Projekt, wird auch dieses umgestellt. Ist es ein fremdes Paket, braucht dessen übersetzter
Code zur Laufzeit die alte Assembly. Beide können nebeneinander geladen sein, der eigene Code darf aber nur eine
davon sehen. Das alte Paket wird deshalb vor dem Compiler verborgen und bleibt zur Laufzeit erhalten:

```xml
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" ExcludeAssets="compile" />
```

Die beiden Klassen `InvoiceDescriptor` sind dann verschiedene Typen. Ein Objekt kann nicht an das fremde Paket
übergeben oder von dort übernommen werden. Stattdessen wird das XML übergeben.

## Starke Namen

Beide Bibliotheken sind signiert, aber nicht mit dem Schlüssel des Originals, den nur dessen Inhaber hat.

| Assembly | Token des öffentlichen Schlüssels |
| --- | --- |
| `s2industries.ZUGFeRD` (alt) | `eae19aa9fbd2251d` |
| `s2industries.ZUGFeRD.PDF` (alt) | `18b03107da61b096` |
| `Resibo`, `Resibo.Pdf` | `3ebf8c20c92a9a01` |

- Programme, die gegen die alte Assembly übersetzt wurden, müssen neu übersetzt werden. Eine Bindungsumleitung
  hilft nicht, weil sie den Namen einer Assembly nicht ändern kann.
- Bindungsumleitungen für `s2industries.ZUGFeRD` in `app.config` oder `web.config` sind zu entfernen.
- `Resibo.Validation` und die Regelpakete sind nicht signiert. Ein signiertes Programm unter .NET Framework
  kann sie nicht laden. Unter .NET 8 oder neuer spielt das keine Rolle.

## Assembly-Namen in Zeichenketten und Skripten

Der Namensraum ist gleich, die Datei heißt aber `Resibo.dll` statt `s2industries.ZUGFeRD.dll`. Namen in
Zeichenketten sieht der Compiler nicht. Eine Suche nach `s2industries.ZUGFeRD` lohnt sich hier:

- `Type.GetType("s2industries.ZUGFeRD.InvoiceDescriptor, s2industries.ZUGFeRD")` und `Assembly.Load`. Der Teil
  nach dem Komma wird zu `Resibo`.
- Einstellungen von Serialisierern und Dependency-Injection-Containern, die Typnamen speichern.
- Daten, die mit Typnamen gespeichert wurden, zum Beispiel JSON mit `$type`.
- PowerShell-Skripte mit `Add-Type -Path`, Installationsprogramme und Listen der auszuliefernden Dateien.
- `clr-namespace:s2industries.ZUGFeRD;assembly=s2industries.ZUGFeRD` in XAML.

## Projekte mit packages.config

Hier wird im NuGet-Fenster von Visual Studio das alte Paket deinstalliert und das neue installiert, damit sich
auch der Verweis in der Projektdatei ändert.

## Was an der Ausgabe anders ist

Resibo schreibt dasselbe XML wie 18.0.1. Ausnahmen gibt es dort, wo 18.0.1 Dateien schrieb, die die amtlichen
Schemata oder Regeln ablehnen, oder Werte las, die nicht in der Datei stehen. Jede Änderung ist mit ihrem Grund
unter [Differences from ZUGFeRD-csharp](../differences-from-zugferd-csharp.md) aufgeführt (englisch). Ein Test
schreibt viele Rechnungen mit beiden Paketen und schlägt bei jeder Abweichung fehl, die dort nicht steht.

Vor dem Einsatz im Betrieb empfiehlt es sich, einige eigene Rechnungen mit beiden Versionen zu speichern und die
Dateien zu vergleichen. Tests, die ganze XML-Dateien vergleichen, müssen vermutlich teilweise angepasst werden.

## Wenn etwas nicht funktioniert

Eine Abweichung, die nicht in der Liste steht, ist ein Fehler in Resibo. Bitte mit einem kurzen Codebeispiel
melden und vorher echte Namen, Bankverbindungen und Steuernummern entfernen.
