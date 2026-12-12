<p align="center">
  <img src="assets/icon.png" alt="ShiftTracker Logo" width="160" height="160" style="border-radius: 28px;" />
</p>

<h1 align="center">ShiftTracker V3</h1>

<p align="center">
  <b>Camera-based H-pattern gear shifter position tracker for Windows—translating live shifter positions into Keyboard, vJoy, or virtual Xbox 360 controller inputs.</b>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Version-3.1.0-7C3AED?style=for-the-badge" alt="Version 3.1.0">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6?style=for-the-badge" alt="Windows 10/11 x64">
  <img src="https://img.shields.io/badge/.NET-8%20Self--Contained-512BD4?style=for-the-badge" alt=".NET 8 Self-Contained">
  <img src="https://img.shields.io/badge/License-MIT-green?style=for-the-badge" alt="License MIT">
</p>

---

> **✨ Version 3.1.0:** Windows 10/11 x64 · .NET 8 self-contained · English / German UI.

---

## 📽️ Preview

### Live Shifter Tracking

![ShiftTracker Live Shifter Tracking](assets/showcase.gif)

### BeamNG.drive In-Game Test

![ShiftTracker BeamNG.drive Test](assets/beamng.gif)

---

## ✨ What's New in 3.1

| Feature | Description |
| :--- | :--- |
| **🎨 Selectable Marker Color** | Choose **Auto**, **Red**, **Orange**, **Yellow**, **Green**, **Cyan**, **Blue**, **Violet**, or **Pink**, or pick a color directly from the live camera feed. Overexposed frames automatically trigger a second, more tolerant detection pass. |
| **📷 Smarter Camera Profiles** | Tests DirectShow/MSMF, MJPG/standard modes, and resolutions on connect, discarding black or overly slow profiles. |
| **🎮 Virtual Xbox 360 Output** | Added Xbox 360 controller emulation via **ViGEmBus** alongside keyboard and vJoy outputs. |

---

## 📦 Download & Release

Prebuilt binaries are published on the [GitHub Releases page](https://github.com/realTimexo/ShifterTracker/releases). Pushing a tag such as `v3.1.0`—or running **Actions → Windows release → Run workflow**—builds the Windows files, generates checksums, and attaches the EXE and ZIP automatically.

* **Self-contained EXE:** No separate .NET runtime installation required.
* **Xbox 360 output:** Requires **ViGEmBus** installed on Windows.
* **vJoy output:** Requires **vJoy** installed and configured separately.

---

## 🚀 Quick Start

1. Connect your camera and launch **ShiftTracker**.
2. Select your camera, and adjust rotation, mirroring, or **Region / Crop** (**Ausschnitt wählen**) if needed.
3. Choose a marker color in settings or use **Pick Color in Frame** (**Farbe im Bild wählen**) on the colored area around the dark square hole.
4. Click **Learn All** (**Alle einlernen**) and hold each prompted gear steady while the app collects roughly 50 samples per state.
5. Select **V1**, **V2**, or **V3** along with **Keyboard**, **vJoy**, or **Xbox 360**.
6. Configure bindings via **Map Keys / Buttons** (**Tasten belegen**) for keyboard or controller output.
7. Click **Start Output** (**Ausgabe starten**) and test your input in-game.

| Output Mode | Behavior |
| :--- | :--- |
| **V1** | Sends direct gear signals. |
| **V2** | Adds neutral lanes `N-L`, `N`, and `N-R`. |
| **V3** | Holds the detected gear input until another state is detected; neutral sends only a short pulse. |

---

## 🔍 Detection & Privacy

* **How It Works:** Searches the selected region for the dark square hole and the surrounding colored area, storing position, size, distortion, and rotation as numeric values. Uncertain intermediate positions do not trigger new output.
* **Privacy & Storage:** Camera frames are processed for live detection only—no reference images are saved. Settings and learned values are stored in `%APPDATA%\ShiftTracker\settings.v3.json`.
* **Realignment:** After a noticeable camera shift, put the shifter in neutral and run **Realign** (**Neu ausrichten**).

---

## 🛠️ Build from Source

Requires **Windows 10/11 x64**, **PowerShell**, and the **.NET 8 SDK**. Internet access is required on the first restore for `OpenCvSharp` and `ViGEm`.

```powershell
./scripts/build-windows.ps1
```

Creates a self-contained EXE, a ZIP archive, and SHA-256 checksums under `artifacts/`. The version value in `src/ShiftTracker/ShiftTracker.csproj` must match the release tag.

---

## 🔧 Troubleshooting

* **No camera visible:** Check camera permissions in Windows, close other apps using the camera, and restart ShiftTracker. Only profiles with a valid image and sufficient frame rate are kept.
* **Marker not detected:** Improve lighting, tighten the crop region, and choose a matching marker color. White or gray markers cannot be detected by color.
* **Detection jumps:** Mount the camera firmly, keep the crop region focused, and hold gears still during calibration.
* **Xbox output not working:** Install **ViGEmBus** and restart virtual controller output. For vJoy, set up the vJoy driver separately.
* **SmartScreen warning:** The release file is not code-signed. Compare the checksum against the published `.sha256` file and download from the official repository.

---

## 📁 Project Structure

* `src/ShiftTracker/` — WinForms app, detection, camera engine, and output modules.
* `scripts/build-windows.ps1` — Builds the release files, ZIP archive, and SHA-256 checksums.
* `.github/workflows/release.yml` — Supports tag releases and manual runs via GitHub Actions.

---

## 📜 License

ShiftTracker is licensed under the **MIT License**. `OpenCvSharp` and `Nefarius.ViGEm.Client` remain under their respective licenses. See [THIRD-PARTY.md](THIRD-PARTY.md) for details.

<p align="center">
  <a href="https://timexo.gumroad.com/coffee" target="_blank">
    <img src="https://cdn.buymeacoffee.com/buttons/default-orange.png" alt="Buy Me A Coffee" height="41" width="174">
  </a>
</p>
