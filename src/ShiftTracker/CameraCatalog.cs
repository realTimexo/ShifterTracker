using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text.RegularExpressions;
using OpenCvSharp;

namespace ShiftTracker;

internal readonly record struct CameraInfo(int Index, string Name);

/// <summary>
/// Lists cameras with their real Windows names (DirectShow friendly names, same order as OpenCV's DSHOW indices)
/// and hides virtual cameras such as the OBS Virtual Camera.
/// </summary>
internal static class CameraCatalog
{
    private static readonly Regex VirtualName = new(
        @"\b(OBS|Streamlabs|XSplit|ManyCam|vMix|NDI|Virtual)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Dictionary<int, string> known = new();

    public static string NameOf(int index)
    {
        lock (known) return known.TryGetValue(index, out var n) ? n : Loc.T("Kamera ") + index;
    }

    public static List<CameraInfo> Scan()
    {
        var found = new List<CameraInfo>();
        var names = DirectShowNames();
        int count = names is { Count: > 0 } ? names.Count : 8;   // fallback: probe the first 8 indices
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        lock (known) known.Clear();

        for (int i = 0; i < count; i++)
        {
            string? raw = names != null && i < names.Count ? names[i] : null;
            if (!string.IsNullOrWhiteSpace(raw) && VirtualName.IsMatch(raw)) continue;   // never even open virtual cameras

            try
            {
                using var c = new VideoCapture(i, VideoCaptureAPIs.DSHOW);
                if (!c.IsOpened()) continue;
                using var f = new Mat();
                if (!(c.Read(f) && !f.Empty())) continue;
            }
            catch { continue; }

            string name = string.IsNullOrWhiteSpace(raw) ? Loc.T("Kamera ") + i : raw.Trim();
            used.TryGetValue(name, out int n);
            used[name] = n + 1;
            if (n > 0) name += " (" + (n + 1) + ")";

            found.Add(new CameraInfo(i, name));
            lock (known) known[i] = name;
        }
        return found;
    }

    private static List<string>? DirectShowNames()
    {
        try
        {
            var devType = Type.GetTypeFromCLSID(new Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86"));   // CLSID_SystemDeviceEnum
            if (devType == null) return null;
            var devEnum = (ICreateDevEnum)Activator.CreateInstance(devType)!;
            var category = new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");                         // CLSID_VideoInputDeviceCategory
            var list = new List<string>();
            if (devEnum.CreateClassEnumerator(ref category, out var monikers, 0) != 0 || monikers == null)
            {
                Marshal.ReleaseComObject(devEnum);
                return list;
            }

            var one = new IMoniker[1];
            while (monikers.Next(1, one, IntPtr.Zero) == 0)
            {
                var mon = one[0];
                try
                {
                    var bagId = typeof(IPropertyBag).GUID;
                    mon.BindToStorage(null!, null!, ref bagId, out object bagObj);
                    var bag = (IPropertyBag)bagObj;
                    string name = "";
                    if (bag.Read("FriendlyName", out object v, IntPtr.Zero) == 0 && v is string s) name = s;
                    list.Add(name);
                    Marshal.ReleaseComObject(bag);
                }
                catch { }
                finally { Marshal.ReleaseComObject(mon); }
            }
            Marshal.ReleaseComObject(monikers);
            Marshal.ReleaseComObject(devEnum);
            return list;
        }
        catch { return null; }
    }

    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator(ref Guid type, out IEnumMoniker enumMoniker, int flags);
    }

    [ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyBag
    {
        [PreserveSig] int Read([MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.Struct)] out object value, IntPtr errorLog);
        [PreserveSig] int Write([MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.Struct)] ref object value);
    }
}
