using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace ShiftTracker;

/// <summary>Virtueller Xbox-360-Controller über ViGEmBus (derselbe Treiber, den auch x360ce nutzt) – kein vJoy nötig.</summary>
internal sealed class XboxOutput : IDisposable
{
    private readonly ViGEmClient client;
    private readonly IXbox360Controller pad;
    private Xbox360Button? active;

    public XboxOutput()
    {
        try { client = new ViGEmClient(); }
        catch (Exception ex)
        {
            throw new InvalidOperationException(Loc.T("ViGEmBus-Treiber nicht gefunden. Installiere ViGEmBus (wird auch von x360ce verwendet) und starte die App neu."), ex);
        }
        pad = client.CreateXbox360Controller();
        pad.Connect();
    }

    public static Xbox360Button Map(string state)
    {
        switch (state)
        {
            case "1": return Xbox360Button.A;
            case "2": return Xbox360Button.B;
            case "3": return Xbox360Button.X;
            case "4": return Xbox360Button.Y;
            case "5": return Xbox360Button.LeftShoulder;
            case "R": return Xbox360Button.RightShoulder;
            case "N": return Xbox360Button.Back;
            case "NL": return Xbox360Button.LeftThumb;
            default: return Xbox360Button.RightThumb;
        }
    }

    public void Press(string state)
    {
        var b = Map(state);
        if (active == b) return;
        Release();
        pad.SetButtonState(b, true);
        active = b;
    }

    public void Release()
    {
        if (active != null)
        {
            pad.SetButtonState(active, false);
            active = null;
        }
    }

    public void Dispose()
    {
        try { Release(); } catch { }
        try { pad.Disconnect(); } catch { }
        client.Dispose();
    }
}
