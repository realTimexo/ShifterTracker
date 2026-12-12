# Third-party notices

ShiftTracker itself is released under the MIT license in `LICENSE`.

The application uses the following external components:

- **.NET 8 Windows Desktop:** WinForms runtime and Windows application framework.
- **OpenCvSharp4 4.10.0.20240616**, **OpenCvSharp4.Extensions 4.10.0.20240616** and **OpenCvSharp4.runtime.win 4.10.0.20240616:** camera access and image processing, Apache-2.0.
- **Nefarius.ViGEm.Client 1.21.256:** talks to an installed ViGEmBus driver for the virtual Xbox 360 output. The driver is not installed by ShiftTracker.
- **vJoy:** optional virtual joystick output. vJoy is installed and configured separately.

The exact package versions are pinned in `src/ShiftTracker/ShiftTracker.csproj`.
