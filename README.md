<p align="center">
  <img src="assets/icon_full.png" alt="ShiftTracker" width="420">
</p>

<p align="center">
  <b>Turn a 3D-printed H-shifter into a real game controller — using only a webcam.</b>
</p>

<p align="center">
  <a href="https://github.com/realTimexo/ShifterTracker/releases"><img alt="Release" src="https://img.shields.io/github/v/release/realTimexo/ShifterTracker?style=for-the-badge&color=3ddc97"></a>
  <img alt="Platform" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=for-the-badge&logo=windows&logoColor=white">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/badge/License-MIT-yellow?style=for-the-badge"></a>
</p>

<p align="center">
  <img src="assets/demo.gif" alt="ShiftTracker demo" width="720">
</p>

---

## ✨ Highlights

| | |
|---|---|
| 📷 **No reference images** | The knob is found automatically and only numbers are stored. |
| 🎨 **Any marker colour** | Auto-detect, presets, or click the colour in the live image. |
| 🕹️ **3 outputs** | Keyboard · vJoy · virtual Xbox 360 controller |
| 🔌 **Real camera names** | Your webcam is listed by name. Virtual cameras like OBS are hidden. |
| ⚙️ **3 shifter modes** | V1 direct · V2 with neutral lanes · V3 hold-to-engage |
| 🌍 **English & German** | Switch under *Settings → Language*. |

## 🧠 How it works

```mermaid
flowchart LR
    A[📷 Webcam] --> B[🔍 Find marker<br/>dark hole + coloured ring]
    B --> C[📐 Position features]
    C --> D[🧩 Match learned gear]
    D --> E[⌨️ Keyboard]
    D --> F[🎮 vJoy]
    D --> G[🟩 Xbox 360]
```

## 🚀 Quick start

1. **Download** the latest `.exe` from [Releases](https://github.com/realTimexo/ShifterTracker/releases) and start it.
2. **Pick your camera** and click *Connect*. Adjust rotation, mirroring or the crop if needed.
3. **Choose the marker colour** in *Settings* — or click *Pick colour in image* on the coloured area around the dark hole.
4. Click **Learn all** and hold every requested position still (about 50 samples each).
5. Pick a **mode** and an **output**, set your keys, then hit **START OUTPUT**.

> 💡 Output always starts paused. Test while standing still first.

## 🔧 Shifter modes

| Mode | What it does |
|---|---|
| **V1** | Direct gear signals, optional double press on gear-to-gear shifts. |
| **V2** | Adds the neutral lanes `N·L`, `N`, `N·R`. |
| **V3** | Holds the gear's key until another gear is detected. Neutral is a short tap. |

## 🎮 Outputs

| Output | Needs |
|---|---|
| ⌨️ Keyboard | Nothing — defaults to `F13`–`F21`, so it never clashes with other keys. |
| 🕹️ vJoy | [vJoy](https://github.com/jshafer817/vJoy) installed separately, device 1 with enough buttons. |
| 🟩 Xbox 360 | [ViGEmBus](https://github.com/nefarius/ViGEmBus) driver installed. |

## 🔒 Privacy

Camera images are only used for live detection and never saved. Settings and learned numbers live in `%APPDATA%\ShiftTracker\settings.v3.json`.

## 🛠️ Troubleshooting

<details>
<summary><b>My camera is missing</b></summary>

Close other programs that use it and click *Search*. Virtual cameras (OBS, Streamlabs, XSplit, ManyCam, vMix, NDI …) are hidden on purpose.
</details>

<details>
<summary><b>Marker is not detected</b></summary>

Improve the lighting, narrow the crop, and choose a matching marker colour. White or grey markers cannot be detected by colour.
</details>

<details>
<summary><b>Detection jumps around</b></summary>

Mount the camera firmly, keep the crop tight, and hold the lever still while learning. After a camera bump: shift to Neutral and click *Realign*.
</details>

<details>
<summary><b>Xbox / vJoy output does nothing</b></summary>

Install ViGEmBus (Xbox) or set up vJoy (device 1) and restart the output.
</details>

<details>
<summary><b>Windows SmartScreen warning</b></summary>

The release is not code-signed. Compare the SHA-256 with the published `.sha256` file and only download from this repository.
</details>

## 🏗️ Build from source

Requires Windows 10/11 x64, PowerShell and the .NET 8 SDK.

```powershell
./scripts/build-windows.ps1
```

The script builds the icon from `assets/icon.png` and writes a self-contained EXE, a ZIP and SHA-256 files to `artifacts/`. The `<Version>` in `src/ShiftTracker/ShiftTracker.csproj` must match the release tag (for example `v3.1.0`). Releases can also be started from **Actions → Windows release**.

```
assets/                 icon and README media
scripts/                build + icon scripts
src/ShiftTracker/       WinForms app, detector, camera engine, outputs
.github/workflows/      release workflow
```

## 📄 License

MIT — see [LICENSE](LICENSE). Third-party components are listed in [THIRD-PARTY.md](THIRD-PARTY.md).
