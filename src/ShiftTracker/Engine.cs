using System.Diagnostics;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace ShiftTracker;

internal sealed class FrameInfo : IDisposable
{
    public Bitmap? Image;
    public int FrameW, FrameH;
    public Observation? Obs;
    public Classification Cls;
    public string? Active;
    public double Fps;

    public void Dispose()
    {
        Image?.Dispose();
        Image = null;
    }
}

/// <summary>
/// Geführtes Einlernen: Der Nutzer schaltet in einen Zustand und hält ruhig. Sobald der Knauf stillsteht,
/// werden ~50 Messungen gesammelt (Hand darf dabei am Hebel sein – genau so lernt das Modell, die Hand zu ignorieren).
/// </summary>
internal sealed class LearnSession
{
    public const int Target = 50;
    public readonly string[] Targets;
    public int Index { get; private set; }
    public bool Done { get; private set; }
    public string Message { get; private set; } = "";
    public double Progress { get; private set; }
    public string Current => Targets[Math.Min(Index, Targets.Length - 1)];

    private readonly List<double[]> window = new();
    private readonly List<double[]> collected = new();
    private bool collecting, needMove;
    private int misses;
    private long holdSince;

    public LearnSession(string[] targets)
    {
        Targets = targets;
        Message = Prompt();
    }

    private string Prompt() => Loc.T("Schalte in ") + States.LongName(Current) + Loc.T(" und halte den Hebel ruhig");

    private double Range(int dim)
    {
        double min = double.MaxValue, max = double.MinValue;
        foreach (var w in window) { if (w[dim] < min) min = w[dim]; if (w[dim] > max) max = w[dim]; }
        return max - min;
    }

    private static List<double[]> Trim(List<double[]> list)
    {
        var xs = list.Select(s => s[0]).OrderBy(v => v).ToList();
        var ys = list.Select(s => s[1]).OrderBy(v => v).ToList();
        double mx = xs[xs.Count / 2], my = ys[ys.Count / 2];
        var dist = list.Select(s => Math.Sqrt((s[0] - mx) * (s[0] - mx) + (s[1] - my) * (s[1] - my))).ToList();
        double med = dist.OrderBy(v => v).ToList()[dist.Count / 2];
        double lim = 3 * med + 0.002;
        return list.Where((s, i) => dist[i] <= lim).ToList();
    }

    public (string State, List<double[]> Samples)? Feed(Observation? obs, double[]? f, long now)
    {
        if (Done) return null;
        if (obs == null || f == null || obs.Confidence < .3)
        {
            // kurze Aussetzer (bis ~8 Bilder) werden toleriert, damit das Einlernen nicht ständig neu beginnt
            if (++misses > 8)
            {
                window.Clear(); collected.Clear(); collecting = false; holdSince = 0; Progress = 0;
                needMove = false;
                Message = Loc.T("Marker nicht gefunden – Knauf muss im Bild sichtbar sein");
            }
            return null;
        }
        misses = 0;

        window.Add(f);
        if (window.Count > 8) window.RemoveAt(0);
        if (window.Count < 8) return null;
        double range = Math.Max(Range(0), Range(1));

        if (needMove)
        {
            Message = Prompt();
            if (range > 0.005) { needMove = false; window.Clear(); }
            return null;
        }

        if (!collecting)
        {
            if (range > 0.006) { holdSince = 0; Progress = 0; Message = Prompt(); return null; }
            if (holdSince == 0) holdSince = now;
            if (now - holdSince < 500) { Progress = 0; Message = Loc.T("Halten …"); return null; }
            collecting = true;
            collected.Clear();
        }

        if (collected.Count >= 5)
        {
            double m0 = collected.Average(c => c[0]), m1 = collected.Average(c => c[1]);
            if (Math.Abs(f[0] - m0) > 0.012 || Math.Abs(f[1] - m1) > 0.012)
            {
                collecting = false; collected.Clear(); holdSince = 0; window.Clear(); Progress = 0;
                Message = Loc.T("Hebel bewegt – bitte ruhig halten");
                return null;
            }
        }

        collected.Add(f);
        Progress = collected.Count / (double)Target;
        Message = Loc.T("Lerne ") + States.Display(Current) + " … " + collected.Count + "/" + Target;
        if (collected.Count < Target) return null;

        var cleaned = Trim(collected);
        string state = Current;
        collected.Clear(); window.Clear(); collecting = false; holdSince = 0;
        Index++;
        if (Index >= Targets.Length) { Done = true; Progress = 1; Message = Loc.T("Einlernen abgeschlossen"); }
        else { needMove = true; Progress = 0; Message = Prompt(); }
        return (state, cleaned);
    }
}

/// <summary>Kamera-Thread: Bild holen → Knauf finden → Zustand bestimmen → entprellen → Ausgabe.</summary>
internal sealed class TrackerEngine : IDisposable
{
    private static readonly (int W, int H)[] Resolutions = { (640, 480), (1280, 720), (1920, 1080) };

    private readonly AppSettings settings;
    private readonly MarkerDetector detector = new();
    private readonly OutputPump pump = new();
    private readonly Queue<double[]> recent = new();
    private double[]? smooth;
    private long smoothAt;
    private readonly HashSet<string> neutralSent = new();
    private VideoCapture? capture;
    private Thread? thread;
    private volatile bool running;
    private volatile bool armed;
    private volatile bool realignRequested;
    private volatile LearnSession? learn;
    private FrameInfo? latest;
    private VJoyOutput? vjoy;
    private XboxOutput? xbox;
    private string? heldKey;   // nur im Ausgabe-Thread benutzt
    private string? activeState, candidate;
    private long candSince;
    private int candFrames;

    public GearModel Model { get; } = new();
    public bool ModelDirty { get; set; }
    public bool Running => running;
    public bool Armed => armed;
    public LearnSession? Learning => learn;
    public int? MarkerHue => detector.LockedHue;
    public event Action<string>? Log;
    public event Action? CameraLost;

    public TrackerEngine(AppSettings s)
    {
        settings = s;
        Model.Import(s.Samples, s.Centroids);
        detector.LockedHue = s.MarkerHue;
    }

    // ---------------------------------------------------------------- Kamera

    public static List<CameraInfo> ScanCameras() => CameraCatalog.Scan();

    public static (VideoCaptureAPIs Api, bool Mjpg, int Res)[] BuildProfiles(int r)
    {
        const VideoCaptureAPIs M = VideoCaptureAPIs.MSMF, D = VideoCaptureAPIs.DSHOW;
        return new[]
        {
            (M, true, r), (M, false, r), (D, true, r), (D, false, r),
            (M, true, 0), (D, true, 0), (M, false, 0), (D, false, 0),
            (M, false, -1), (D, false, -1)
        };
    }

    public static string[] ProfileNames(int r)
    {
        return BuildProfiles(Math.Clamp(r, 0, 2)).Select(p =>
            (p.Api == VideoCaptureAPIs.MSMF ? "MSMF" : "DirectShow") + " · " + (p.Mjpg ? "MJPG" : Loc.T("Standard")) + " · " +
            (p.Res < 0 ? Loc.T("Kameravorgabe") : Resolutions[p.Res].W + "×" + Resolutions[p.Res].H)).ToArray();
    }

    private VideoCapture? OpenProfile(int index, (VideoCaptureAPIs Api, bool Mjpg, int Res) p)
    {
        var cap = new VideoCapture(index, p.Api);
        if (!cap.IsOpened()) { cap.Dispose(); return null; }
        try
        {
            if (p.Mjpg) cap.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
            if (p.Res >= 0)
            {
                cap.Set(VideoCaptureProperties.FrameWidth, Resolutions[p.Res].W);
                cap.Set(VideoCaptureProperties.FrameHeight, Resolutions[p.Res].H);
            }
            cap.Set(VideoCaptureProperties.Fps, 30);
        }
        catch { }
        return cap;
    }

    /// <summary>Misst Bildrate und Helligkeit: schwarze oder ruckelnde Profile werden verworfen.</summary>
    private static (double Fps, double Bright) Probe(VideoCapture cap)
    {
        using var f = new Mat();
        for (int i = 0; i < 12; i++) { try { cap.Read(f); } catch { } }
        var sw = Stopwatch.StartNew();
        int good = 0;
        double bright = 0;
        while (sw.ElapsedMilliseconds < 700)
        {
            bool ok;
            try { ok = cap.Read(f) && !f.Empty() && f.Channels() == 3; } catch { ok = false; }
            if (ok)
            {
                good++;
                var m = Cv2.Mean(f);
                bright = Math.Max(bright, (m.Val0 + m.Val1 + m.Val2) / 3);
            }
            else Thread.Sleep(5);
        }
        return (good * 1000.0 / Math.Max(1, sw.ElapsedMilliseconds), bright);
    }

    /// <summary>Öffnet und testet ein Profil mit Zeitlimit – hängende Kameratreiber blockieren das Programm nicht mehr.</summary>
    private (VideoCapture? Cap, double Fps, double Bright) TryProfile(int index, (VideoCaptureAPIs Api, bool Mjpg, int Res) p, int timeoutMs)
    {
        var task = Task.Run<(VideoCapture? Cap, double Fps, double Bright)>(() =>
        {
            var c = OpenProfile(index, p);
            if (c == null) return (null, 0.0, 0.0);
            var (f, b) = Probe(c);
            return (c, f, b);
        });
        try
        {
            if (task.Wait(timeoutMs)) return task.Result;
        }
        catch { return (null, 0.0, 0.0); }
        task.ContinueWith(t =>
        {
            try { if (t.Status == TaskStatus.RanToCompletion) t.Result.Cap?.Dispose(); } catch { }
        });
        return (null, -1.0, 0.0);
    }

    public bool Connect(int index, out string error)
    {
        Disconnect();
        error = "";
        try
        {
            var profiles = BuildProfiles(Math.Clamp(settings.Resolution, 0, 2));
            var order = new List<int>();
            bool forced = settings.CamForced >= 0 && settings.CamForced < profiles.Length;
            if (forced) order.Add(settings.CamForced);
            else
            {
                if (settings.CamProfile >= 0 && settings.CamProfile < profiles.Length) order.Add(settings.CamProfile);
                for (int i = 0; i < profiles.Length; i++) if (!order.Contains(i)) order.Add(i);
            }

            VideoCapture? chosen = null;
            int chosenIdx = -1, fallbackIdx = -1;
            double fallbackFps = 0;
            foreach (int pi in order)
            {
                var (cap, fps, bright) = TryProfile(index, profiles[pi], 6000);
                if (fps < 0) { Log?.Invoke(ProfileNames(settings.Resolution)[pi] + ": " + Loc.T("Zeitüberschreitung – übersprungen")); continue; }
                if (cap == null) continue;
                Log?.Invoke(ProfileNames(settings.Resolution)[pi] + ": " + fps.ToString("F0") + " fps, " + Loc.T("Helligkeit ") + bright.ToString("F0"));
                if (bright >= 3 && (forced || fps >= 15)) { chosen = cap; chosenIdx = pi; break; }
                if (bright >= 3 && fps > fallbackFps) { fallbackFps = fps; fallbackIdx = pi; }
                cap.Release();
                cap.Dispose();
            }
            if (chosen == null && fallbackIdx >= 0) { chosen = OpenProfile(index, profiles[fallbackIdx]); chosenIdx = fallbackIdx; }
            if (chosen == null) { error = Loc.T("Kamera liefert nur ein schwarzes Bild oder lässt sich nicht öffnen. Prüfe, ob ein anderes Programm sie benutzt."); return false; }

            settings.CamProfile = chosenIdx;
            capture = chosen;
            running = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "ShiftTracker.Camera" };
            thread.Start();
            Log?.Invoke(Loc.T("Kamera ") + CameraCatalog.NameOf(index) + Loc.T(" verbunden (") + (int)chosen.Get(VideoCaptureProperties.FrameWidth) + "×" + (int)chosen.Get(VideoCaptureProperties.FrameHeight) + ")");
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>Markerfarbe festlegen (OpenCV-Farbton 0..179) oder null = automatisch.</summary>
    public void SetMarkerHue(int? hue)
    {
        detector.LockedHue = hue;
        Log?.Invoke(hue == null ? Loc.T("Markerfarbe wird neu erkannt …") : Loc.T("Markerfarbe gesetzt (Farbton ") + hue + ")");
    }

    public void Disconnect()
    {
        running = false;
        var t = thread;
        thread = null;
        if (t != null && t != Thread.CurrentThread) t.Join(2000);
        capture?.Release();
        capture?.Dispose();
        capture = null;
        var old = Interlocked.Exchange(ref latest, null);
        old?.Dispose();
    }

    public FrameInfo? TakeLatest() => Interlocked.Exchange(ref latest, null);

    // ---------------------------------------------------------------- Steuerung

    public void SetArmed(bool on)
    {
        armed = on;
        if (!on) pump.Enqueue(() => { PadReleaseAll(); ReleaseHeldKey(); });
        else if (settings.HoldMode && activeState != null)
        {
            string st = activeState, mode = settings.Output;
            var keys = new Dictionary<string, string>(settings.Keys);
            pump.Enqueue(() => HoldEmit(st, mode, keys));   // aktuellen Gang sofort halten
        }
        Log?.Invoke(on ? Loc.T("Ausgabe AKTIV") : Loc.T("Ausgabe pausiert"));
    }

    public void StartLearning(string[] states)
    {
        if (states.Length == 0) return;
        activeState = null; candidate = null; candFrames = 0;
        learn = new LearnSession(states);
        Log?.Invoke(Loc.T("Einlernen gestartet: ") + string.Join(", ", states.Select(States.Display)));
    }

    public void CancelLearning()
    {
        if (learn != null) Log?.Invoke(Loc.T("Einlernen abgebrochen"));
        learn = null;
    }

    public void RequestRealign() { realignRequested = true; }

    public void ResetMarkerColor()
    {
        detector.ResetLock();
        Log?.Invoke(Loc.T("Markerfarbe wird neu erkannt …"));
    }

    public void ReleaseOutputs()
    {
        pump.Enqueue(() => { ReleaseHeldKey(); PadDisposeAll(); });
    }

    /// <summary>Schreibt Modell und Markerfarbe in die Einstellungen (vor dem Speichern aufrufen).</summary>
    public void SyncToSettings()
    {
        var (s, c) = Model.Export();
        settings.Samples = s;
        settings.Centroids = c;
        settings.MarkerHue = detector.LockedHue;
    }

    // ---------------------------------------------------------------- Verarbeitung

    private Mat Orient(Mat raw)
    {
        var result = new Mat();
        switch (settings.Rotation)
        {
            case 1: Cv2.Rotate(raw, result, RotateFlags.Rotate90Clockwise); break;
            case 2: Cv2.Rotate(raw, result, RotateFlags.Rotate180); break;
            case 3: Cv2.Rotate(raw, result, RotateFlags.Rotate90Counterclockwise); break;
            default: raw.CopyTo(result); break;
        }
        if (settings.MirrorH || settings.MirrorV)
        {
            var mode = settings.MirrorH && settings.MirrorV ? FlipMode.XY : settings.MirrorH ? FlipMode.Y : FlipMode.X;
            var flipped = new Mat();
            Cv2.Flip(result, flipped, mode);
            result.Dispose();
            result = flipped;
        }
        return result;
    }

    private Rect CropRect(int fw, int fh)
    {
        var c = settings.Crop;
        int x = Math.Clamp((int)Math.Round(c[0] * fw), 0, fw - 64);
        int y = Math.Clamp((int)Math.Round(c[1] * fh), 0, fh - 64);
        int w = Math.Clamp((int)Math.Round(c[2] * fw), 64, fw - x);
        int h = Math.Clamp((int)Math.Round(c[3] * fh), 64, fh - y);
        return new Rect(x, y, w, h);
    }

    private void Loop()
    {
        var clock = Stopwatch.StartNew();
        long lastPreview = 0, fpsStart = 0;
        int frames = 0, failures = 0;
        double fps = 0;
        while (running)
        {
            var cap = capture;
            if (cap == null) break;
            using var raw = new Mat();
            bool ok;
            try { ok = cap.Read(raw); } catch { ok = false; }
            if (!ok || raw.Empty() || raw.Channels() != 3)
            {
                if (++failures > 300)
                {
                    running = false;
                    Log?.Invoke(Loc.T("Kamera liefert keine Bilder mehr."));
                    CameraLost?.Invoke();
                    break;
                }
                Thread.Sleep(5);
                continue;
            }
            failures = 0;
            long now = clock.ElapsedMilliseconds;
            frames++;
            if (now - fpsStart >= 1000) { fps = frames * 1000.0 / (now - fpsStart); frames = 0; fpsStart = now; }

            try
            {
                using var frame = Orient(raw);
                Process(frame, now, fps, ref lastPreview);
            }
            catch (Exception ex)
            {
                Log?.Invoke(Loc.T("Fehler: ") + ex.Message);
                Thread.Sleep(20);
            }
        }
    }

    private void Process(Mat frame, long now, double fps, ref long lastPreview)
    {
        Rect crop = CropRect(frame.Width, frame.Height);
        Observation? obs = detector.Detect(frame, crop);
        double[]? raw = obs != null && obs.Confidence >= .3 ? obs.Features() : null;

        // Glättung gegen Wackeln: exponentieller Mittelwert über wenige Bilder
        double[]? f = null;
        if (raw != null)
        {
            if (smooth == null || now - smoothAt > 250) smooth = (double[])raw.Clone();
            else for (int i = 0; i < smooth.Length; i++) smooth[i] = smooth[i] * 0.55 + raw[i] * 0.45;
            smoothAt = now;
            f = (double[])smooth.Clone();
            recent.Enqueue(f); while (recent.Count > 12) recent.Dequeue();
        }
        else if (smooth != null && now - smoothAt < 150)
            f = (double[])smooth.Clone();   // kurzer Aussetzer: letzten Wert weiterverwenden
        else recent.Clear();

        var active = States.Active(settings.V2);
        Classification cls = default;
        string? cand = null;
        var ls = learn;

        if (ls != null)
        {
            var finished = ls.Feed(obs, raw, now);
            if (finished != null)
            {
                Model.SetSamples(finished.Value.State, finished.Value.Samples);
                ModelDirty = true;
                Log?.Invoke(Loc.T("Gelernt: ") + States.Display(finished.Value.State) + " (" + finished.Value.Samples.Count + Loc.T(" Messungen)"));
            }
            if (ls.Done)
            {
                learn = null;
                ReportSeparation(active);
            }
        }
        else
        {
            if (f != null && Model.LearnedCount(active) > 0)
            {
                cls = Model.Classify(f, active, settings.Tolerance);
                cand = cls.Accepted ? cls.State : null;
                if (settings.AutoAdapt && cls.Accepted && cls.State == activeState && cls.D1 < 2.2 &&
                    (double.IsInfinity(cls.D2) || cls.D2 > 4))
                    Model.Adapt(cls.State!, f, 0.002);
            }
            Stabilize(cand, now);
        }

        if (realignRequested)
        {
            realignRequested = false;
            DoRealign();
        }

        if (now - lastPreview >= 30)
        {
            lastPreview = now;
            double ps = Math.Min(1.0, 960.0 / frame.Width);
            using var small = new Mat();
            Cv2.Resize(frame, small, new OpenCvSharp.Size((int)(frame.Width * ps), (int)(frame.Height * ps)), 0, 0, InterpolationFlags.Linear);
            var info = new FrameInfo
            {
                Image = BitmapConverter.ToBitmap(small),
                FrameW = frame.Width,
                FrameH = frame.Height,
                Obs = obs,
                Cls = cls,
                Active = activeState,
                Fps = fps
            };
            var old = Interlocked.Exchange(ref latest, info);
            old?.Dispose();
        }
    }

    private void ReportSeparation(string[] active)
    {
        var sep = Model.MinSeparation(active);
        if (sep == null) return;
        string quality = sep.Value.Dist >= 6 ? Loc.T("sehr gut") : sep.Value.Dist >= 4 ? Loc.T("gut") : Loc.T("knapp");
        Log?.Invoke(Loc.T("Trennschärfe: ") + quality + Loc.T(" (engster Abstand ") + States.Display(sep.Value.A) + " ↔ " + States.Display(sep.Value.B) + ": " + sep.Value.Dist.ToString("F1") + "σ)");
        if (sep.Value.Dist < 4)
            Log?.Invoke(Loc.T("Tipp: Diese beiden Zustände nochmals einlernen und den Hebel dabei sauber in der Position halten."));
    }

    private void DoRealign()
    {
        if (recent.Count < 5) { Log?.Invoke(Loc.T("Neu ausrichten nicht möglich: Marker nicht sichtbar.")); return; }
        var avg = new double[GearModel.Dim];
        foreach (var r in recent) for (int i = 0; i < avg.Length; i++) avg[i] += r[i] / recent.Count;
        string reference = Model.IsLearned("N") ? "N" : (activeState ?? "");
        if (reference.Length == 0 || !Model.Realign(reference, avg)) { Log?.Invoke(Loc.T("Neu ausrichten nicht möglich: Zustand N noch nicht gelernt.")); return; }
        ModelDirty = true;
        Log?.Invoke(Loc.T("Neu ausgerichtet auf ") + States.Display(reference));
    }

    // ---------------------------------------------------------------- Entprellen + Ausgabe

    private void Stabilize(string? cand, long now)
    {
        if (cand == null) { candidate = null; candFrames = 0; return; }
        if (cand != candidate) { candidate = cand; candSince = now; candFrames = 1; }
        else candFrames++;
        if (cand == activeState) return;

        bool fast = settings.V2 && States.IsNeutral(cand);
        int settle = fast ? 0 : settings.HoldMode ? Math.Max(settings.SettleMs, 100) : settings.V2 ? settings.SettleMs : Math.Max(settings.SettleMs, 200);
        int needFrames = 2;
        if (now - candSince < settle || candFrames < needFrames) return;

        string? prev = activeState;
        activeState = cand;
        Commit(prev, cand);
    }

    private List<string> BuildV2Sequence(string? prev, string state)
    {
        var seq = new List<string>();
        if (prev == null)
        {
            seq.Add(state);
        }
        else
        {
            int from = States.Lane(prev), to = States.Lane(state);
            bool includeStart = !States.IsNeutral(prev);
            int step = to >= from ? 1 : -1;
            for (int l = from; ; l += step)
            {
                bool isStart = l == from;
                if (!(isStart && !includeStart))
                {
                    string n = States.NeutralOfLane(l);
                    if (!neutralSent.Contains(n) && n != state) seq.Add(n);
                }
                if (l == to) break;
            }
            seq.Add(state);
        }
        if (States.IsNeutral(state)) { foreach (var n in seq) neutralSent.Add(n); }
        else neutralSent.Clear();
        return seq;
    }

    private void Commit(string? prev, string state)
    {
        string from = prev == null ? "—" : States.Display(prev);
        if (!armed)
        {
            Log?.Invoke(from + " → " + States.Display(state) + Loc.T(" · Ausgabe pausiert"));
            if (settings.V2) BuildV2Sequence(prev, state); // Neutralzustand mitführen, damit nach dem Aktivieren alles stimmt
            return;
        }

        if (settings.HoldMode)
        {
            string hmode = settings.Output;
            var hkeys = new Dictionary<string, string>(settings.Keys);
            Log?.Invoke(from + " → " + States.Display(state) + (state == "N" ? Loc.T("  [kurz]") : Loc.T("  [halten]")));
            pump.Enqueue(() => HoldEmit(state, hmode, hkeys));
            return;
        }
        var seq = settings.V2 ? BuildV2Sequence(prev, state) : new List<string> { state };
        bool dbl = !settings.V2 && !settings.HoldMode && settings.DoublePress && prev != null && prev != "N" && state != "N";
        string mode = settings.Output;
        bool v2 = settings.V2;
        var keys = new Dictionary<string, string>(settings.Keys);
        int gap = settings.DoublePressGapMs;
        Log?.Invoke(from + " → " + States.Display(state) + (seq.Count > 1 ? "  [" + string.Join(" › ", seq.Select(States.Display)) + "]" : ""));
        pump.Enqueue(() => Emit(seq, dbl, mode, v2, keys, gap));
    }

    private bool EnsurePad(string mode, bool v2)
    {
        if (mode != "xbox") return EnsureVJoy(v2);
        if (xbox != null) return true;
        try
        {
            xbox = new XboxOutput();
            Log?.Invoke(Loc.T("Xbox-Controller verbunden"));
            return true;
        }
        catch (Exception ex)
        {
            Log?.Invoke(ex.Message);
            return false;
        }
    }

    private void PadPress(string mode, string state, bool v2)
    {
        if (mode == "xbox") xbox!.Press(state);
        else vjoy!.SetStateButton((byte)States.VJoyButton(state, v2));
    }

    private void PadReleaseAll()
    {
        try { vjoy?.ReleaseActiveButton(); } catch { }
        try { xbox?.Release(); } catch { }
    }

    private void PadDisposeAll()
    {
        try { vjoy?.Dispose(); } catch { }
        vjoy = null;
        try { xbox?.Dispose(); } catch { }
        xbox = null;
    }

    private bool EnsureVJoy(bool v2)
    {
        if (vjoy != null) return true;
        try
        {
            vjoy = new VJoyOutput(v2 ? 9 : 7);
            Log?.Invoke(Loc.T("vJoy verbunden"));
            return true;
        }
        catch (Exception ex)
        {
            Log?.Invoke("vJoy: " + ex.Message);
            return false;
        }
    }

    private void ReleaseHeldKey()
    {
        if (heldKey != null) { KeyOutput.Up(heldKey); heldKey = null; }
    }

    /// <summary>V3: Gang = Taste gedrückt halten, bis ein anderer Zustand erkannt wird. Neutral = nur ein kurzer Tastendruck.</summary>
    private void HoldEmit(string state, string mode, Dictionary<string, string> keys)
    {
        if (mode != "keys")
        {
            if (!EnsurePad(mode, false)) return;
            try
            {
                PadPress(mode, state, false);   // ersetzt den vorher gehaltenen Button
                if (state == "N") { Thread.Sleep(60); PadReleaseAll(); }
            }
            catch (Exception ex) { Log?.Invoke(Loc.T("vJoy-Ausgabe fehlgeschlagen: ") + ex.Message); }
            return;
        }
        ReleaseHeldKey();
        string key = keys.TryGetValue(state, out var k) ? k : "";
        if (state == "N")
        {
            if (!KeyOutput.Tap(key, 40, out string e1)) Log?.Invoke(Loc.T("Taste '") + key + Loc.T("' nicht gesendet: ") + e1);
            return;
        }
        if (KeyOutput.Down(key, out string e2)) heldKey = key;
        else Log?.Invoke(Loc.T("Taste '") + key + "' (" + States.Display(state) + Loc.T(") nicht gesendet: ") + e2);
    }

    private void Emit(List<string> seq, bool dbl, string mode, bool v2, Dictionary<string, string> keys, int gap)
    {
        for (int i = 0; i < seq.Count; i++)
        {
            string st = seq[i];
            bool last = i == seq.Count - 1;
            if (mode != "keys")
            {
                if (!EnsurePad(mode, v2)) return;
                try { PadPress(mode, st, v2); }
                catch (Exception ex) { Log?.Invoke(Loc.T("vJoy-Ausgabe fehlgeschlagen: ") + ex.Message); return; }
                if (!last) Thread.Sleep(45);
            }
            else
            {
                string key = keys.TryGetValue(st, out var k) ? k : "";
                if (!KeyOutput.Tap(key, 25, out string err)) { Log?.Invoke(Loc.T("Taste '") + key + "' (" + States.Display(st) + Loc.T(") nicht gesendet: ") + err); return; }
                if (dbl && last)
                {
                    Thread.Sleep(gap);
                    KeyOutput.Tap(key, 25, out _);
                }
                if (!last) Thread.Sleep(20);
            }
        }
    }

    public void Dispose()
    {
        Disconnect();
        pump.Enqueue(() => { ReleaseHeldKey(); PadDisposeAll(); });
        pump.Dispose();
    }
}
