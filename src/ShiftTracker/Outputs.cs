using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace ShiftTracker;

/// <summary>Tastatur-Ausgabe über SendInput (Standard: F13–F21, kollidiert mit nichts).</summary>
internal static class KeyOutput
{
    public static ushort? VirtualKey(string name)
    {
        name = name.Trim().ToUpperInvariant();
        if (name.Length >= 2 && name[0] == 'F' && ushort.TryParse(name.AsSpan(1), out ushort f) && f is >= 1 and <= 24)
            return (ushort)(0x70 + f - 1);
        if (name.Length == 1 && char.IsLetterOrDigit(name[0])) return (ushort)char.ToUpperInvariant(name[0]);
        switch (name)
        {
            case "SPACE": return 0x20;
            case "ENTER": return 0x0D;
            case "TAB": return 0x09;
            case "ESC": return 0x1B;
            case "BACKSPACE": return 0x08;
            case "DELETE": return 0x2E;
            case "UP": return 0x26;
            case "DOWN": return 0x28;
            case "LEFT": return 0x25;
            case "RIGHT": return 0x27;
            case "INSERT": return 0x2D;
            case "HOME": return 0x24;
            case "END": return 0x23;
            case "PAGEUP": return 0x21;
            case "PAGEDOWN": return 0x22;
            default: return null;
        }
    }

    public static string? KeyName(Keys key)
    {
        if (key >= Keys.A && key <= Keys.Z) return key.ToString();
        if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - (int)Keys.D0).ToString();
        if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return ((int)key - (int)Keys.NumPad0).ToString();
        if (key >= Keys.F1 && key <= Keys.F24) return key.ToString();
        switch (key)
        {
            case Keys.Space: return "SPACE";
            case Keys.Enter: return "ENTER";
            case Keys.Tab: return "TAB";
            case Keys.Escape: return "ESC";
            case Keys.Back: return "BACKSPACE";
            case Keys.Delete: return "DELETE";
            case Keys.Up: return "UP";
            case Keys.Down: return "DOWN";
            case Keys.Left: return "LEFT";
            case Keys.Right: return "RIGHT";
            case Keys.Insert: return "INSERT";
            case Keys.Home: return "HOME";
            case Keys.End: return "END";
            case Keys.PageUp: return "PAGEUP";
            case Keys.PageDown: return "PAGEDOWN";
            default: return null;
        }
    }

    public static bool Down(string name, out string error)
    {
        error = "";
        var vk = VirtualKey(name);
        if (vk == null) { error = Loc.T("Taste '") + name + Loc.T("' wird nicht unterstützt"); return false; }
        var down = new INPUT { type = 1, U = new INPUTUNION { ki = new KEYBDINPUT { wVk = vk.Value } } };
        if (SendInput(1, new[] { down }, Marshal.SizeOf<INPUT>()) != 1)
        {
            error = Loc.T("Windows SendInput-Fehler ") + Marshal.GetLastWin32Error() + Loc.T(" (blockiert ein Spiel mit Administratorrechten?)");
            return false;
        }
        return true;
    }

    public static void Up(string name)
    {
        var vk = VirtualKey(name);
        if (vk == null) return;
        var up = new INPUT { type = 1, U = new INPUTUNION { ki = new KEYBDINPUT { wVk = vk.Value, dwFlags = 2 } } };
        SendInput(1, new[] { up }, Marshal.SizeOf<INPUT>());
    }

    public static bool Tap(string name, int holdMs, out string error)
    {
        if (!Down(name, out error)) return false;
        Thread.Sleep(Math.Max(1, holdMs));
        Up(name);
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] pInputs, int cbSize);
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public INPUTUNION U; }
    [StructLayout(LayoutKind.Explicit)] private struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; [FieldOffset(0)] public HARDWAREINPUT hi; }
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct HARDWAREINPUT { public uint uMsg; public ushort wParamL, wParamH; }
}

/// <summary>Führt Ausgaben strikt nacheinander in einem eigenen Thread aus (Reihenfolge bleibt auch bei schnellem Schalten korrekt).</summary>
internal sealed class OutputPump : IDisposable
{
    private readonly BlockingCollection<Action> queue = new();
    private readonly Thread thread;

    public OutputPump()
    {
        thread = new Thread(Run) { IsBackground = true, Name = "ShiftTracker.Output" };
        thread.Start();
    }

    public void Enqueue(Action a) { if (!queue.IsAddingCompleted) queue.Add(a); }

    private void Run()
    {
        foreach (var job in queue.GetConsumingEnumerable())
        {
            try { job(); } catch { }
        }
    }

    public void Dispose()
    {
        queue.CompleteAdding();
        thread.Join(500);
    }
}
