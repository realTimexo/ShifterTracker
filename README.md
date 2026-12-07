
# ShiftTracker

Camera-based shifter detection for a 3D-printed H-pattern gear shifter on Windows. ShiftTracker detects the shifter position from a live camera feed and converts it into keyboard or vJoy inputs for racing simulators and other games.

**Current version:** Release 3.0.0 · Windows 10/11 x64 · .NET 8 self-contained · German/English

## Download

The ready-to-use Windows version is available on the [GitHub Releases page](https://github.com/realTimexo/ShifterTracker/releases). `ShiftTracker-v3.0.0-win-x64.exe` is the standalone single-file executable. `ShiftTracker-v3.0.0-win-x64.zip` additionally includes the README, Quick Start guide, Changelog, and license files. Matching `.sha256` files are provided for integrity verification.

The application does not require a separately installed .NET Runtime. A camera and a compatible shifter are required.

## What's New in V3

ShiftTracker automatically detects the dark, square marker on the gear shifter. No reference images are required; only numerical measurements are stored. The camera view can be adjusted, rotated, or mirrored, and dark camera images are automatically brightened.

V1 outputs direct gear signals, optionally using a double pulse. V2 adds neutral gate positions `N-L`, `N`, and `N-R`, even when an intermediate position is skipped during shifting. V3 keeps the key of the detected gear pressed and releases it when the gear changes. Neutral sends only a short pulse. All three versions support both keyboard and vJoy output.

If the marker is temporarily covered by your hand, the last safe state remains active. Small shifts in camera positioning can be tracked automatically. After a larger camera displacement, the shifter is reset to neutral and **Recalibrate** must be performed.

## Quick Start

1. 3D Print [this Shifter](https://makerworld.com/models/1606142?appSharePlatform=copy)
2. Connect your camera and launch ShiftTracker.
3. Select your camera. If necessary, adjust rotation, mirroring, or use **Select Region**.
4. Click **Train All** and hold each displayed position still. The application collects approximately 50 measurements per state.
5. Under **Output**, select V1, V2, or V3 and choose Keyboard or vJoy.
6. For keyboard output, use **Configure Keys** to assign your preferred keys.
7. Enable **Start Output** and test the input in your game.

For reliable results, the camera should be securely mounted and keep the gear knob, guide, and marker visible at all times. If the camera position changes significantly, put the shifter in neutral and select **Recalibrate**. A complete retraining is normally not necessary.

## Technology & Privacy

The detection system searches the selected image region for the dark square opening and the surrounding colored area of the marker. Each measurement records position, size, distortion, and rotation as numerical values. Gear positions are classified using a noise-normalized distance to the trained positions. Uncertain intermediate positions do not trigger new outputs.

No camera images are permanently stored. Camera frames are processed exclusively for live detection. Only settings and trained numerical data are saved to disk, located at `%APPDATA%\ShiftTracker\settings.v3.json`.

## Building from Source

Requirements: Windows 10/11 x64, PowerShell, and the .NET 8 SDK. Internet access is required during the first restore to download the OpenCvSharp NuGet packages.

```powershell
./scripts/build-windows.ps1
```

The build results are saved in `artifacts/`: a standalone executable, a ZIP package, and SHA-256 checksums.

The direct publish command is:

```powershell
dotnet publish src/ShiftTracker/ShiftTracker.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o artifacts/publish
```

## Troubleshooting

**No camera detected:** Check the camera in Windows, close other applications using it, verify camera permissions, and restart ShiftTracker.

**Marker not detected:** Improve the lighting, narrow the selected region around the gear knob and guide, and use the marker color detection option in Settings.

**Detection keeps jumping:** Securely mount the camera, avoid unnecessarily large detection regions, and keep each gear position still during training.

**Incorrect position after moving the camera:** Put the shifter in neutral and select **Recalibrate**. If the viewing angle has changed significantly, retrain all positions.

**vJoy output not responding:** Check that vJoy is installed and configured correctly. Test keyboard output first to isolate the issue.

**SmartScreen warning:** The executable is not code-signed. Compare its checksum with the published `.sha256` file and only download it from the official repository.

## Project Structure

`src/ShiftTracker/` contains the WinForms application, detection system, engine, and output modules.

`scripts/build-windows.ps1` creates the reproducible Windows x64 release.

`.github/workflows/release.yml` automatically builds and publishes releases when a `v*` tag is pushed.

The version history is documented in `CHANGELOG.md`.

## License

ShiftTracker is licensed under the MIT License. See [LICENSE](LICENSE) for details.
