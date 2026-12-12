# Changelog

## 3.2.0 — 2026-12-12

- Camera list now shows the real device names instead of "Camera 0, 1, 2 …".
- Virtual cameras (OBS Virtual Camera, Streamlabs, XSplit, ManyCam, vMix, NDI …) are no longer listed or opened.
- Fixed remaining untranslated texts (marker colours "Orange" / "Pink", camera profile log).
- Added the app icon (window, taskbar, exe, header) and a logo banner in the README.
- README, quick-start, changelog and third-party notices are now English and more visual.

## 3.1.0 — 2026-12-09

- Marker colour can be automatic, a preset, or picked directly in the live image.
- A second, more tolerant detection pass runs on over-exposed images.
- Several camera profiles are tested on connect; black and slow profiles are discarded.
- Added Xbox 360 output via Nefarius.ViGEm.Client.
- Fixed dialog buttons for `DialogResult` and `AcceptButton`.
- Release workflow prepared for tag releases and manual runs from GitHub Actions.
- Updated documentation for camera, marker colour, ViGEmBus, vJoy and the release process.

## 3.0.0 — 2026-12-06

- Marker-based V3 detection without reference images.
- V1, V2 and V3 output plus keyboard and vJoy.
- Self-contained Windows x64 release with automatic GitHub workflow.
