# ShiftTracker V3

ShiftTracker erkennt die Position eines 3D-gedruckten H-Schalthebels per Kamera unter Windows und sendet daraus Tastatur-, vJoy- oder virtuellen Xbox-360-Controller-Input.

**Entwicklungsstand:** 3.1.0 · Windows 10/11 x64 · .NET 8 self-contained · Deutsch/Englisch

## Was neu in 3.1 ist

Die neue Version ergänzt eine auswählbare Markerfarbe. Neben Automatik können Rot, Orange, Gelb, Grün, Cyan, Blau, Violett, Pink oder eine Farbe direkt im Livebild gewählt werden. Bei überbelichteten Bildern folgt automatisch ein zweiter, toleranterer Erkennungslauf.

Beim Verbinden testet ShiftTracker mehrere Kamera-Profile mit DirectShow/MSMF, MJPG/Standard und verschiedenen Auflösungen. Schwarze oder zu langsame Profile werden verworfen. Zusätzlich gibt es eine virtuelle Xbox-360-Ausgabe über ViGEmBus neben Tastatur und vJoy.

## Download und Release

Die fertigen Dateien werden auf der [GitHub-Releases-Seite](https://github.com/realTimexo/ShifterTracker/releases) veröffentlicht. Für eine neue Version reicht ein passender Tag wie `v3.1.0`; der Release-Workflow baut die Windows-Dateien, erstellt Prüfsummen und hängt EXE und ZIP automatisch an. Alternativ kann der Workflow in GitHub unter **Actions → Windows release → Run workflow** manuell gestartet werden.

Die EXE ist self-contained und benötigt keine separat installierte .NET-Runtime. Für Xbox-360-Ausgabe muss ViGEmBus auf Windows installiert sein. Für vJoy-Ausgabe muss vJoy separat installiert und eingerichtet sein.

## Schnellstart

1. Kamera verbinden und ShiftTracker starten.
2. Kamera auswählen. Drehung, Spiegelung oder **Ausschnitt wählen** bei Bedarf anpassen.
3. Unter Einstellungen eine Markerfarbe auswählen oder **Farbe im Bild wählen** benutzen. Die Auswahl erfolgt auf der farbigen Fläche rund um das dunkle Loch.
4. **Alle einlernen** wählen und jede angezeigte Position ruhig halten. Die App sammelt ungefähr 50 Messungen je Zustand.
5. V1, V2 oder V3 sowie Tastatur, vJoy oder Xbox 360 auswählen.
6. Bei Tastatur- oder Controllerausgabe über **Tasten belegen** die gewünschten Belegungen setzen.
7. **Ausgabe starten** aktivieren und die Eingabe im Spiel testen.

V1 gibt direkte Gangsignale aus, V2 ergänzt die Neutralgassen `N-L`, `N` und `N-R`, und V3 hält die Taste des erkannten Gangs gedrückt, bis ein anderer Zustand erkannt wird. Neutral sendet in V3 nur einen kurzen Impuls.

## Erkennung und Datenschutz

Die Erkennung sucht im ausgewählten Bildbereich nach dem dunklen quadratischen Loch und der farbigen Fläche darum. Gespeichert werden Lage, Größe, Verzerrung und Drehung als Zahlen. Referenzbilder werden nicht angelegt. Unsichere Zwischenpositionen lösen keine neue Ausgabe aus.

Kamerabilder werden nur zur Live-Erkennung verarbeitet. Einstellungen und gelernte Zahlenwerte liegen unter `%APPDATA%\ShiftTracker\settings.v3.json`. Nach einer größeren Kameraverschiebung den Hebel in Neutral stellen und **Neu ausrichten** ausführen.

## Build aus dem Quellcode

Voraussetzungen sind Windows 10/11 x64, PowerShell und das .NET-8-SDK. Beim ersten Restore wird Internetzugang für OpenCvSharp und ViGEm benötigt.

```powershell
./scripts/build-windows.ps1
```

Das Skript erstellt unter `artifacts/` eine self-contained EXE, ein ZIP-Paket und SHA-256-Dateien. Der Versionswert in `src/ShiftTracker/ShiftTracker.csproj` muss mit dem Release-Tag übereinstimmen.

## Fehlerbehebung

**Keine Kamera sichtbar:** Kamera in Windows prüfen, andere Programme schließen und ShiftTracker neu starten. Beim Verbinden werden nur Profile mit Bild und ausreichender Bildrate übernommen.

**Marker wird nicht erkannt:** Licht verbessern, den Ausschnitt enger setzen und eine passende Markerfarbe wählen. Bei weißen oder grauen Markern ist keine Farberkennung möglich.

**Erkennung springt:** Kamera fest montieren, den Ausschnitt nicht unnötig groß wählen und die Gänge während des Einlernens ruhig halten.

**Xbox-Ausgabe funktioniert nicht:** ViGEmBus installieren und die virtuelle Controller-Ausgabe danach erneut starten. Für vJoy muss der vJoy-Treiber separat eingerichtet sein.

**SmartScreen warnt:** Die Release-Datei ist nicht code-signiert. Prüfsumme mit der veröffentlichten `.sha256`-Datei vergleichen und die Datei aus dem offiziellen Repository laden.

## Projektstruktur

`src/ShiftTracker/` enthält WinForms-App, Erkennung, Kamera-Engine und Ausgabemodule. `scripts/build-windows.ps1` baut die Release-Dateien. `.github/workflows/release.yml` unterstützt Tag-Releases und einen manuellen Start über GitHub Actions.

## Lizenz

ShiftTracker steht unter der MIT-Lizenz. OpenCvSharp und Nefarius.ViGEm.Client bleiben unter ihren jeweiligen Lizenzen. Hinweise stehen in [THIRD-PARTY.md](THIRD-PARTY.md).
