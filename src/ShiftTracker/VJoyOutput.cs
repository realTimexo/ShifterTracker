using System.Runtime.InteropServices;

namespace ShiftTracker;

/// <summary>Optionaler DirectInput-Controller-Ausgang. Benötigt einen separat installierten vJoy-Treiber und dessen SDK-DLL.</summary>
internal sealed class VJoyOutput : IDisposable
{
    private const uint DeviceId = 1;
    private const int Own = 0, Free = 1;
    private IntPtr library;
    private bool acquired;
    private byte? activeButton;
    private readonly GetBool noArgEnabled;
    private readonly GetStatus getStatus;
    private readonly GetButtonCount getButtonCount;
    private readonly GetBoolUInt acquire;
    private readonly ReleaseUInt relinquish;
    private readonly SetButton setButton;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool GetBool();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetStatus(uint deviceId);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetButtonCount(uint deviceId);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool GetBoolUInt(uint deviceId);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ReleaseUInt(uint deviceId);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool SetButton([MarshalAs(UnmanagedType.Bool)] bool pressed, uint deviceId, byte button);

    public VJoyOutput(int minimumButtons)
    {
        library = LoadLibrary();
        noArgEnabled = Get<GetBool>("vJoyEnabled");
        getStatus = Get<GetStatus>("GetVJDStatus");
        getButtonCount = Get<GetButtonCount>("GetVJDButtonNumber");
        acquire = Get<GetBoolUInt>("AcquireVJD");
        relinquish = Get<ReleaseUInt>("RelinquishVJD");
        setButton = Get<SetButton>("SetBtn");

        if (!noArgEnabled()) { Dispose(); throw new InvalidOperationException(Loc.T("Der vJoy-Treiber ist nicht aktiviert. Installiere/aktiviere vJoy und starte Windows gegebenenfalls neu.")); }
        int status = getStatus(DeviceId);
        if (status == Free)
        {
            if (!acquire(DeviceId)) { Dispose(); throw new InvalidOperationException(Loc.T("vJoy-Gerät 1 konnte nicht übernommen werden. Prüfe, ob es von einem anderen Programm belegt ist.")); }
            acquired = true;
        }
        else if (status == Own) acquired = true;
        else if (status == 2) { Dispose(); throw new InvalidOperationException(Loc.T("vJoy-Gerät 1 wird bereits von einem anderen Programm verwendet.")); }
        else { Dispose(); throw new InvalidOperationException(Loc.T("vJoy-Gerät 1 fehlt oder der Treiber läuft nicht. Öffne vJoyConf und aktiviere Gerät 1.")); }

        int buttons = getButtonCount(DeviceId);
        if (buttons < minimumButtons)
        {
            Dispose();
            throw new InvalidOperationException(string.Format(Loc.T("vJoy-Gerät 1 hat nur {0} Buttons. Aktiviere in vJoyConf mindestens {1} Buttons."), buttons, minimumButtons));
        }
    }

    public void SetStateButton(byte button)
    {
        if (activeButton == button) return;
        if (activeButton is byte previous && !setButton(false, DeviceId, previous))
            throw new InvalidOperationException(string.Format(Loc.T("vJoy konnte Button {0} nicht freigeben."), previous));
        activeButton = null;
        if (!setButton(true, DeviceId, button)) throw new InvalidOperationException(string.Format(Loc.T("vJoy konnte Button {0} nicht drücken."), button));
        activeButton = button;
    }

    public void ReleaseActiveButton()
    {
        if (activeButton is byte previous)
        {
            setButton(false, DeviceId, previous);
            activeButton = null;
        }
    }

    private T Get<T>(string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

    private static IntPtr LoadLibrary()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "vJoyInterface.dll"),
            Path.Combine(programFiles, "vJoy", "x64", "vJoyInterface.dll"),
            Path.Combine(programFilesX86, "vJoy", "x64", "vJoyInterface.dll"),
            Path.Combine(programFiles, "vJoy", "vJoyInterface.dll"),
            Path.Combine(Environment.SystemDirectory, "vJoyInterface.dll")
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out var handle)) return handle;
        if (NativeLibrary.TryLoad("vJoyInterface.dll", out var loaded)) return loaded;
        throw new DllNotFoundException(Loc.T("vJoyInterface.dll wurde nicht gefunden. Für die virtuelle Joystick-Ausgabe muss vJoy separat installiert sein."));
    }

    public void Dispose()
    {
        ReleaseActiveButton();
        if (acquired) { relinquish(DeviceId); acquired = false; }
        if (library != IntPtr.Zero) { NativeLibrary.Free(library); library = IntPtr.Zero; }
    }
}
