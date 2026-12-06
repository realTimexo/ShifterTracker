# Third-party notices

ShiftTracker itself is licensed under the MIT License in `LICENSE`.

The application uses the following external components:

| Component | Purpose | Notice |
|---|---|---|
| .NET 8 Windows Desktop | WinForms runtime and Windows application framework | Microsoft license and third-party notices apply to the self-contained runtime. |
| OpenCvSharp4 4.10.0.20240616 | Camera capture and computer-vision processing | Apache-2.0; see the upstream project and NuGet package notices. |
| OpenCvSharp4.Extensions 4.10.0.20240616 | OpenCV/.NET image conversion helpers | Apache-2.0; see the upstream project and NuGet package notices. |
| OpenCvSharp4.runtime.win 4.10.0.20240616 | Windows OpenCV native runtime | Apache-2.0; see the upstream project and NuGet package notices. |
| vJoy | Optional virtual joystick output | vJoy must be installed separately by the user; ShiftTracker does not bundle or install the driver. |

The release ZIP includes this summary together with the project license. The exact NuGet package versions are pinned in `src/ShiftTracker/ShiftTracker.csproj`.
