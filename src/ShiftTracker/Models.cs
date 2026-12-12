using System.Text.Json;

namespace ShiftTracker;

/// <summary>Alle Schaltzustände und ihre Geometrie (Gassen: links / Mitte / rechts).</summary>
internal static class States
{
    public static readonly string[] All = { "1", "2", "3", "4", "5", "R", "NL", "N", "NR" };
    public static readonly string[] V1 = { "1", "2", "3", "4", "5", "R", "N" };

    public static string[] Active(bool v2) => v2 ? All : V1;
    public static bool IsNeutral(string s) => s == "N" || s == "NL" || s == "NR";

    public static int Lane(string s)
    {
        switch (s)
        {
            case "1": case "2": case "NL": return 0;
            case "3": case "4": case "N": return 1;
            default: return 2;
        }
    }

    public static string NeutralOfLane(int lane) => lane == 0 ? "NL" : lane == 1 ? "N" : "NR";
    public static string Display(string s) => s == "NL" ? "N·L" : s == "NR" ? "N·R" : s;
    public static string LongName(string s) => s == "NL" ? Loc.T("Neutral links") : s == "NR" ? Loc.T("Neutral rechts") : s == "N" ? Loc.T("Neutral Mitte") : s == "R" ? Loc.T("Rückwärtsgang") : Loc.T("Gang ") + s;

    /// <summary>vJoy-Buttons (feste Belegung wie in V1/V2 zuvor).</summary>
    public static int VJoyButton(string s, bool v2)
    {
        switch (s)
        {
            case "1": return 1;
            case "2": return 2;
            case "3": return 3;
            case "4": return 4;
            case "5": return 5;
            case "R": return 6;
            case "NL": return 7;
            case "N": return v2 ? 8 : 7;
            default: return 9;
        }
    }
}

/// <summary>Ein Messergebnis des Detektors (Koordinaten im gedrehten/gespiegelten Vollbild).</summary>
internal sealed class Observation
{
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double Size { get; init; }
    public double E1 { get; init; }
    public double E2 { get; init; }
    public double C4 { get; init; }
    public double S4 { get; init; }
    public double Confidence { get; init; }
    public double Hue { get; init; }
    public double Contrast { get; init; }
    public double FrameW { get; init; }

    /// <summary>Auflösungs- und ausschnittsunabhängiger Merkmalsvektor.</summary>
    public double[] Features() => new[] { Cx / FrameW, Cy / FrameW, Size / FrameW, E1, E2, C4, S4 };
}

internal readonly record struct Classification(string? State, string? Second, double D1, double D2, bool Accepted);

/// <summary>
/// Selbstlernendes Positionsmodell: Pro Zustand werden beim Einlernen ~50 Messungen gespeichert (keine Bilder!).
/// Klassifiziert wird mit einem gewichteten, auf das gemessene Rauschen normierten Abstand.
/// </summary>
internal sealed class GearModel
{
    public const int Dim = 7;
    public const int MinSamples = 8;
    private static readonly double[] Weight = { 1, 1, .6, .6, .6, .6, .6 };
    private static readonly double[] Floor = { .0008, .0008, .0008, .01, .01, .01, .01 };

    private readonly object gate = new();
    private readonly Dictionary<string, List<double[]>> samples = new();
    private readonly Dictionary<string, double[]> centroids = new();
    private double[] sd = (double[])Floor.Clone();

    public void SetSamples(string state, List<double[]> list)
    {
        lock (gate) { samples[state] = list; Retrain(); }
    }

    public void Clear(string? state = null)
    {
        lock (gate)
        {
            if (state == null) samples.Clear(); else samples.Remove(state);
            Retrain();
        }
    }

    public int Count(string state)
    {
        lock (gate) return samples.TryGetValue(state, out var l) ? l.Count : 0;
    }

    public bool IsLearned(string state)
    {
        lock (gate) return centroids.ContainsKey(state);
    }

    public int LearnedCount(IEnumerable<string> states)
    {
        lock (gate) return states.Count(s => centroids.ContainsKey(s));
    }

    private void Retrain()
    {
        centroids.Clear();
        foreach (var kv in samples)
        {
            if (kv.Value.Count < MinSamples) continue;
            var c = new double[Dim];
            foreach (var s in kv.Value) for (int i = 0; i < Dim; i++) c[i] += s[i];
            for (int i = 0; i < Dim; i++) c[i] /= kv.Value.Count;
            centroids[kv.Key] = c;
        }

        var within = new double[Dim];
        int n = 0;
        foreach (var kv in centroids)
        {
            foreach (var s in samples[kv.Key])
            {
                for (int i = 0; i < Dim; i++) { double d = s[i] - kv.Value[i]; within[i] += d * d; }
                n++;
            }
        }
        int dof = Math.Max(1, n - centroids.Count);

        var between = new double[Dim];
        if (centroids.Count >= 2)
        {
            for (int i = 0; i < Dim; i++)
            {
                double mean = centroids.Values.Average(c => c[i]);
                between[i] = Math.Sqrt(centroids.Values.Average(c => (c[i] - mean) * (c[i] - mean)));
            }
        }

        for (int i = 0; i < Dim; i++)
            sd[i] = Math.Max(Math.Max(1.7 * Math.Sqrt(within[i] / dof), 0.2 * between[i]), Floor[i]);
    }

    private double Dist(double[] f, double[] c)
    {
        double sum = 0;
        for (int i = 0; i < Dim; i++) { double d = Weight[i] * (f[i] - c[i]) / sd[i]; sum += d * d; }
        return Math.Sqrt(sum);
    }

    public Classification Classify(double[] f, string[] active, double maxDist)
    {
        lock (gate)
        {
            double d1 = double.PositiveInfinity, d2 = double.PositiveInfinity;
            string? s1 = null, s2 = null;
            foreach (var st in active)
            {
                if (!centroids.TryGetValue(st, out var c)) continue;
                double d = Dist(f, c);
                if (d < d1) { d2 = d1; s2 = s1; d1 = d; s1 = st; }
                else if (d < d2) { d2 = d; s2 = st; }
            }
            bool ok = s1 != null && d1 <= maxDist && (double.IsInfinity(d2) || d1 < 0.8 * d2);
            return new Classification(s1, s2, d1, d2, ok);
        }
    }

    /// <summary>Sehr langsames Nachführen des Zentrums (gleicht Drift und Haltungsunterschiede aus).</summary>
    public void Adapt(string state, double[] f, double alpha)
    {
        lock (gate)
        {
            if (!centroids.TryGetValue(state, out var c)) return;
            for (int i = 0; i < Dim; i++) c[i] += alpha * (f[i] - c[i]);
        }
    }

    /// <summary>Verschiebt alle Zentren starr, so dass der gewählte Zustand genau f trifft (Kamera wurde minimal verschoben).</summary>
    public bool Realign(string state, double[] f)
    {
        lock (gate)
        {
            if (!centroids.TryGetValue(state, out var c)) return false;
            double dx = f[0] - c[0], dy = f[1] - c[1];
            foreach (var other in centroids.Values) { other[0] += dx; other[1] += dy; }
            return true;
        }
    }

    /// <summary>Kleinster Abstand zweier gelernter Zustände (in Rausch-Einheiten) – zeigt, wie gut sich Zustände trennen lassen.</summary>
    public (double Dist, string A, string B)? MinSeparation(string[] active)
    {
        lock (gate)
        {
            (double, string, string)? best = null;
            var keys = active.Where(centroids.ContainsKey).ToArray();
            for (int i = 0; i < keys.Length; i++)
                for (int j = i + 1; j < keys.Length; j++)
                {
                    double d = Dist(centroids[keys[i]], centroids[keys[j]]);
                    if (best == null || d < best.Value.Item1) best = (d, keys[i], keys[j]);
                }
            return best;
        }
    }

    public (Dictionary<string, List<double[]>> Samples, Dictionary<string, double[]> Centroids) Export()
    {
        lock (gate)
        {
            return (samples.ToDictionary(k => k.Key, k => k.Value.Select(v => (double[])v.Clone()).ToList()),
                    centroids.ToDictionary(k => k.Key, k => (double[])k.Value.Clone()));
        }
    }

    public void Import(Dictionary<string, List<double[]>>? s, Dictionary<string, double[]>? c)
    {
        lock (gate)
        {
            samples.Clear();
            if (s != null)
                foreach (var kv in s)
                    if (kv.Value.All(v => v.Length == Dim)) samples[kv.Key] = kv.Value;
            Retrain();
            if (c != null)
                foreach (var kv in c)
                    if (kv.Value.Length == Dim && centroids.ContainsKey(kv.Key)) centroids[kv.Key] = kv.Value;
        }
    }
}

internal sealed class AppSettings
{
    public static readonly Dictionary<string, string> DefaultKeys = new()
    {
        ["1"] = "F13", ["2"] = "F14", ["3"] = "F15", ["4"] = "F16", ["5"] = "F17",
        ["R"] = "F18", ["N"] = "F19", ["NL"] = "F20", ["NR"] = "F21"
    };

    public string Language { get; set; } = "";
    public int Camera { get; set; }
    public int CamForced { get; set; } = -1;           // -1 = automatisch, sonst festes Kameraprofil
    public int CamProfile { get; set; } = -1;          // zuletzt funktionierendes Kameraprofil
    public int Resolution { get; set; } = 1;          // 0 = 640x480, 1 = 1280x720, 2 = 1920x1080
    public int Rotation { get; set; }                  // 0..3 (x 90°)
    public bool MirrorH { get; set; }
    public bool MirrorV { get; set; }
    public double[] Crop { get; set; } = { 0, 0, 1, 1 }; // x, y, w, h (0..1)
    public bool V2 { get; set; } = true;
    public bool HoldMode { get; set; }                  // V3: Taste des Gangs gedrückt halten, N nur kurz
    public string Output { get; set; } = "keys";       // keys | vjoy
    public Dictionary<string, string> Keys { get; set; } = new(DefaultKeys);
    public bool DoublePress { get; set; } = true;       // nur V1
    public int DoublePressGapMs { get; set; } = 90;
    public int SettleMs { get; set; } = 70;
    public double Tolerance { get; set; } = 7.0;
    public bool AutoAdapt { get; set; } = true;
    public int? MarkerHue { get; set; }
    public Dictionary<string, List<double[]>>? Samples { get; set; }
    public Dictionary<string, double[]>? Centroids { get; set; }

    public void EnsureValid()
    {
        foreach (var kv in DefaultKeys) if (!Keys.ContainsKey(kv.Key)) Keys[kv.Key] = kv.Value;
        if (Language != "de" && Language != "en") Language = Loc.DefaultLanguage();
        Rotation = Math.Clamp(Rotation, 0, 3);
        Resolution = Math.Clamp(Resolution, 0, 2);
        SettleMs = Math.Clamp(SettleMs, 0, 500);
        if (Math.Abs(Tolerance - 5.5) < 1e-9) Tolerance = 7.0;   // alter Standardwert war zu streng
        Tolerance = Math.Clamp(Tolerance, 2.5, 14);
        DoublePressGapMs = Math.Clamp(DoublePressGapMs, 20, 500);
        if (Crop == null || Crop.Length != 4 || Crop[2] < .05 || Crop[3] < .05) Crop = new double[] { 0, 0, 1, 1 };
    }
}

internal static class SettingsStore
{
    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShiftTracker", "settings.v3.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(ConfigPath)) ?? new AppSettings();
                s.EnsureValid();
                return s;
            }
        }
        catch { }
        var d = new AppSettings();
        d.EnsureValid();
        return d;
    }

    public static string? Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }
}
