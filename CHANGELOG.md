# Changelog

## 3.0.0 — 2026-12-06 — Stable

- Rebase des Repositorys auf die neue ShiftTracker-V3-Erkennungsengine.
- Markerbasierte Erkennung ohne Referenzbilder; gespeichert werden nur numerische Merkmale.
- V3-Halteausgabe: Ein Gang bleibt aktiv, bis ein anderer sicher erkannt wird; Neutral sendet einen kurzen Impuls.
- V1- und V2-Ausgabe bleiben verfügbar, einschließlich neutraler Zwischenpositionen in V2.
- Bildausschnitt, Drehung, Spiegelung, automatische Aufhellung und Neu-Ausrichtung überarbeitet bzw. enthalten.
- Dialogbuttons repariert: `FlatButton` implementiert jetzt `IButtonControl` und unterstützt `DialogResult` korrekt.
- Release-Skripte und GitHub Actions auf den tatsächlichen .NET-8-Windows-x64-Build angepasst.
- README, Schnellstart und Fehlerbehebung vollständig neu strukturiert.

## 1.1.0 und älter

Die vorherige Repository-Historie ist weiterhin über Git erreichbar. Release 3.0.0 ersetzt die alte HIDMaestro-basierte Produktlinie durch den V3-Quellstand aus dem bereitgestellten Projektarchiv.
