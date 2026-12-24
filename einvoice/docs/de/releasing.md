# Veröffentlichen

[English](../en/releasing.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Diese Seite richtet sich an die Person, der das Repository gehört. Sie legt auf GitHub ein Release an. GitHub testet dann
die Pakete und schickt sie an nuget.org. Auf GitHub ist dafür kein Kennwort und kein Schlüssel gespeichert.

## Einmalig einrichten

### Auf nuget.org

1. Auf [nuget.org](https://www.nuget.org) mit dem Konto anmelden, dem die Pakete gehören sollen.
2. Auf den Benutzernamen klicken, dann auf **Trusted Publishing**.
3. Eine Richtlinie (policy) mit diesen Werten anlegen:

| Feld | Wert |
| --- | --- |
| Policy name | ein beliebiger Name, zum Beispiel `GitHub release` |
| Package owner | das eigene Konto oder die eigene Organisation auf nuget.org |
| Repository Owner | der Teil der GitHub-Adresse vor dem Schrägstrich |
| Repository | der Teil der GitHub-Adresse nach dem Schrägstrich |
| Workflow File | `build.yml`, ohne Ordner |
| Environment | leer lassen |

4. Fragt die Seite nach dem Umfang (scope), neue Pakete und neue Versionen erlauben.
5. Meldet die Seite, dass die Richtlinie nur 7 Tage aktiv ist, das erste Release in dieser Zeit anlegen. Danach bleibt sie
   aktiv. Die 7 Tage lassen sich auf derselben Seite neu starten.

### Auf GitHub

1. Das Repository öffnen und auf **Settings** klicken.
2. Zu **Actions**, **General**, **Workflow permissions** gehen.
3. **Allow GitHub Actions to create and approve pull requests** ankreuzen und speichern. Die wöchentliche Aufgabe braucht das für
   neue Regeln. Sie führt nie selbst zusammen.
4. Die Einstellung **Private vulnerability reporting** suchen und einschalten. `SECURITY.md` verweist darauf.
5. Zu **Secrets and variables**, **Actions** gehen und den Reiter **Variables** öffnen.
6. Die Variable `NUGET_USER` anlegen. Der Wert ist der Profilname auf nuget.org, nicht die E-Mail-Adresse.
7. Die Variable `PUBLISH_TO_NUGET` mit dem Wert `true` anlegen. Das ist der Schalter. Ohne ihn wird ein Release getestet, aber
   nicht veröffentlicht.

## Bei jedem Release

1. Die Version wählen. `0.2.0` ist eine normale Version. `0.2.0-preview.1` ist eine Vorschau.
2. Die Version in allen Dateien ändern. Das macht dieser Befehl:

```bash
eng/set-version.sh 0.2.0
```

3. Die Änderung committen und in den Hauptzweig übernehmen.
4. Den Reiter **Actions** öffnen und warten, bis der Lauf **Build** für den Hauptzweig grün ist.
5. **Releases** öffnen und auf **Draft a new release** klicken.
6. Das Tag eintippen: ein `v` und die Version, zum Beispiel `v0.2.0`. **Create new tag on publish** wählen.
7. Beschreiben, was neu ist. Neue Regelversionen nennen, denn sie können Ergebnisse ändern.
8. Bei einer Vorschau **Set as a pre-release** ankreuzen. Bei einer normalen Version leer lassen.
9. Auf **Publish release** klicken.
10. **Actions** öffnen und den Lauf **Build** verfolgen. Er testet alles noch einmal und veröffentlicht dann.
11. Die Pakete auf nuget.org ansehen. Eine neue Version erscheint manchmal erst nach einigen Minuten.

Eine Version auf nuget.org lässt sich nicht ersetzen oder löschen, nur verbergen. Ist etwas falsch, hilft eine neue Version.

Nach dem ersten Release den Hinweis entfernen, dass die Pakete noch nicht auf nuget.org liegen. Er steht in `README.md`,
`README.de.md`, `docs/en/getting-started.md` und `docs/de/getting-started.md`.

## Wenn etwas nicht klappt

| Was zu sehen ist | Was zu tun ist |
| --- | --- |
| Das Tag muss anders heißen | Release und Tag löschen. Das Release mit dem Tag aus der Meldung neu anlegen. |
| Die Markierung als Vorschau passt nicht | Release und Tag löschen. Das Release mit der richtigen Markierung neu anlegen. |
| Der Lauf ist grün, aber der Schritt **Publish to NuGet** wurde übersprungen | Die Variable `PUBLISH_TO_NUGET` prüfen. Dann den Lauf öffnen und **Re-run all jobs** wählen. |
| Es kam kein API-Schlüssel zurück | Die Richtlinie auf nuget.org mit der Tabelle oben vergleichen und `NUGET_USER` prüfen. Dann **Re-run all jobs** wählen. |
| Ein Test ist fehlgeschlagen | Es wurde nichts veröffentlicht. Release und Tag löschen, den Fehler beheben und neu beginnen. |

Bricht das Hochladen mittendrin ab, **Re-run all jobs** wählen. Pakete, die schon angekommen sind, werden ausgelassen.

## Die wöchentliche Aufgabe für Regeln

Sie ist unter [Regeln aktualisieren](updating-rules.md#für-die-pflege-des-projekts) beschrieben. GitHub schaltet geplante Aufgaben
ab, wenn in einem Repository 60 Tage lang nichts geschieht. Dann unter **Actions**, **Rule updates** wieder einschalten.
