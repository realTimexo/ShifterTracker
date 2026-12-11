# Third-party notices

ShiftTracker selbst steht unter der MIT-Lizenz in `LICENSE`.

Die Anwendung verwendet folgende externe Komponenten:

- **.NET 8 Windows Desktop:** WinForms-Laufzeit und Windows-Anwendungsframework.
- **OpenCvSharp4 4.10.0.20240616**, **OpenCvSharp4.Extensions 4.10.0.20240616** und **OpenCvSharp4.runtime.win 4.10.0.20240616:** Kamera- und Bildverarbeitung unter Apache-2.0.
- **Nefarius.ViGEm.Client 1.21.256:** Kommunikation mit einem installierten ViGEmBus-Treiber für die virtuelle Xbox-360-Ausgabe. Der Treiber wird nicht mit ShiftTracker installiert.
- **vJoy:** optionale virtuelle Joystick-Ausgabe. vJoy wird separat installiert und eingerichtet.

Die exakten Paketversionen sind in `src/ShiftTracker/ShiftTracker.csproj` festgelegt.
