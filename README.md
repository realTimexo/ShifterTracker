# ShiftTracker V3

Kamera-basierte Schalterkennung für einen 3D-gedruckten H-Schalthebel unter Windows. ShiftTracker erkennt die Position des Schalthebels aus dem Livebild und gibt daraus Tastatur- oder vJoy-Eingaben für Rennsimulationen und andere Spiele aus.

**Aktueller Stand:** Release 3.0.0 · Windows 10/11 x64 · .NET 8 self-contained · Deutsch/Englisch

## Download

Die fertige Windows-Version steht auf der [GitHub-Releases-Seite](https://github.com/realTimexo/ShifterTracker/releases) bereit. `ShiftTracker-v3.0.0-win-x64.exe` ist die eigenständige Einzeldatei; `ShiftTracker-v3.0.0-win-x64.zip` enthält zusätzlich README, Schnellstart, Changelog und Lizenzdateien. Die passenden `.sha256`-Dateien ermöglichen eine Integritätsprüfung.

Die Anwendung benötigt keine separat installierte .NET-Runtime. Eine Kamera sowie ein kompatibler Shifter werden vorausgesetzt.

## Was V3 kann

ShiftTracker erkennt automatisch den dunklen, quadratischen Marker am Schalthebel. Referenzbilder werden nicht benötigt; gespeichert werden nur numerische Messwerte. Der Bildausschnitt lässt sich anpassen, das Livebild kann gedreht oder gespiegelt werden und dunkle Kamerabilder werden automatisch aufgehellt.

V1 gibt direkte Gangsignale aus, optional mit Doppelimpuls. V2 ergänzt die Neutralgassen `N-L`, `N` und `N-R`, auch wenn beim Schalten eine Zwischenposition übersprungen wird. V3 hält die Taste des erkannten Gangs gedrückt und löst sie beim Wechsel; Neutral sendet nur einen kurzen Impuls. Alle drei Varianten funktionieren mit Tastatur oder vJoy.

Bei einer kurzzeitigen Verdeckung durch die Hand bleibt der letzte sichere Zustand aktiv. Kleine Verschiebungen können automatisch nachgeführt werden. Nach einem größeren Kamera-Versatz wird der Hebel in Neutral gestellt und **Neu ausrichten** ausgeführt.

## Schnellstart

1. Kamera verbinden und ShiftTracker starten.
2. Kamera auswählen. Falls erforderlich, Drehung, Spiegelung oder **Ausschnitt wählen** anpassen.
3. **Alle einlernen** wählen und jede angezeigte Position ruhig halten. Die App sammelt ungefähr 50 Messungen je Zustand.
4. Unter **Ausgabe** V1, V2 oder V3 sowie Tastatur oder vJoy auswählen.
5. Bei Tastaturausgabe über **Tasten belegen** die gewünschten Tasten setzen.
6. **Ausgabe starten** aktivieren und die Eingabe im Spiel testen.

Für zuverlässige Ergebnisse sollte die Kamera fest montiert sein und Knauf, Führung und Marker dauerhaft im Bild behalten. Bei einer größeren Änderung der Kameraposition den Hebel in Neutral stellen und **Neu ausrichten** ausführen; ein vollständiges Neueinlernen ist dann normalerweise nicht nötig.

## Technik und Datenschutz

Die Erkennung sucht im ausgewählten Bildbereich nach dem dunklen quadratischen Loch und der umlaufenden farbigen Fläche des Markers. Pro Messung werden Lage, Größe, Verzerrung und Drehung als Zahlen erfasst. Die Gangposition wird über einen rauschnormalisierten Abstand zu den eingelernten Positionen klassifiziert. Unsichere Zwischenpositionen lösen keine neue Ausgabe aus.

Es werden keine Kamerabilder dauerhaft gespeichert. Kamerabilder werden nur zur Live-Erkennung verarbeitet; auf der Festplatte liegen ausschließlich Einstellungen und gelernte numerische Daten. Diese liegen unter `%APPDATA%\ShiftTracker\settings.v3.json`.

## Bauen aus dem Quellcode

Voraussetzungen sind Windows 10/11 x64, PowerShell und das .NET-8-SDK. Beim ersten Restore wird Internetzugang für die OpenCvSharp-NuGet-Pakete benötigt.

```powershell
./scripts/build-windows.ps1
```

Die Ergebnisse liegen in `artifacts/`: eine selbstständige Einzeldatei, ein ZIP-Paket und SHA-256-Prüfsummen. Der direkte Publish-Befehl lautet:

```powershell
dotnet publish src/ShiftTracker/ShiftTracker.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o artifacts/publish
```

## Fehlerbehebung

**Keine Kamera sichtbar:** Kamera in Windows prüfen, andere Programme schließen, Berechtigungen kontrollieren und ShiftTracker neu starten.

**Marker wird nicht erkannt:** Licht verbessern, den Ausschnitt enger um Knauf und Führung setzen und unter Einstellungen die Markerfarbe neu erkennen lassen.

**Erkennung springt:** Kamera stabil befestigen, den Ausschnitt nicht unnötig groß wählen und die Gänge während des Einlernens ruhig halten.

**Nach Kamerabewegung falsche Position:** Hebel in Neutral stellen und **Neu ausrichten** wählen. Bei einem stark veränderten Blickwinkel erneut einlernen.

**vJoy-Ausgabe reagiert nicht:** vJoy und die gewünschte Belegung prüfen. Zum Eingrenzen zuerst Tastaturausgabe testen.

**SmartScreen warnt:** Die Einzeldatei ist nicht code-signiert. Prüfsumme mit der veröffentlichten `.sha256`-Datei vergleichen und die Datei nur aus dem offiziellen Repository laden.

## Projektstruktur

`src/ShiftTracker/` enthält WinForms-Anwendung, Erkennung, Engine und Ausgabemodule. `scripts/build-windows.ps1` erzeugt den reproduzierbaren Windows-x64-Release. `.github/workflows/release.yml` baut und veröffentlicht automatisch bei einem `v*`-Tag. Die Versionshistorie steht in `CHANGELOG.md`.

## Lizenz

ShiftTracker steht unter der MIT-Lizenz. Details stehen in [LICENSE](LICENSE).
