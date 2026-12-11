using System.Runtime.InteropServices;
using OpenCvSharp;

namespace ShiftTracker;

/// <summary>
/// Findet den Schaltknauf selbstständig – ohne Referenzbild.
/// Idee: Der Knauf hat ein dunkles, quadratisches Loch, das ringsum von einer farbigen Fläche eingerahmt ist.
/// Dunkle Flächen werden bei mehreren Helligkeitsschwellen gesucht und nach "quadratisch + rundum farbig umrahmt" bewertet.
/// Eine Hand (Hautfarbe, kein dunkles Quadrat im Farbring) kann dadurch nicht verwechselt werden.
/// Aus dem Loch werden Lage, Größe, Verzerrung und Drehung als stabile Merkmale berechnet.
/// </summary>
internal sealed class MarkerDetector
{
    private const int AnalysisWidth = 480;

    private int? lockedHue;
    private int streak;
    private double lastX, lastY;
    private readonly List<double> hueHistory = new();
    private double lastCx, lastCy, lastSize;
    private int missed = 999;
    private int[] queue = Array.Empty<int>();
    private byte[] visited = Array.Empty<byte>();

    public int? LockedHue
    {
        get => lockedHue;
        set { lockedHue = value; streak = 0; hueHistory.Clear(); }
    }

    public void ResetLock() { LockedHue = null; }

    private static double CircularMeanHue(IEnumerable<double> hues)
    {
        double s = 0, c = 0; int n = 0;
        foreach (var h in hues)
        {
            double a = h * Math.PI / 90.0; // OpenCV-Hue 0..179 -> 0..2π
            s += Math.Sin(a); c += Math.Cos(a); n++;
        }
        if (n == 0) return 0;
        double ang = Math.Atan2(s, c);
        if (ang < 0) ang += 2 * Math.PI;
        return ang * 90.0 / Math.PI;
    }

    private int Flood(byte[] g, int w, int h, double threshold, int seed, int bx0, int by0, int bx1, int by1,
                      out int minX, out int minY, out int maxX, out int maxY)
    {
        int head = 0, tail = 0;
        queue[tail++] = seed;
        visited[seed] = 1;
        minX = maxX = seed % w;
        minY = maxY = seed / w;
        while (head < tail)
        {
            int idx = queue[head++];
            int x = idx % w, y = idx / w;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
            int n;
            if (x > bx0) { n = idx - 1; if (visited[n] == 0 && g[n] < threshold) { visited[n] = 1; queue[tail++] = n; } }
            if (x < bx1 - 1) { n = idx + 1; if (visited[n] == 0 && g[n] < threshold) { visited[n] = 1; queue[tail++] = n; } }
            if (y > by0) { n = idx - w; if (visited[n] == 0 && g[n] < threshold) { visited[n] = 1; queue[tail++] = n; } }
            if (y < by1 - 1) { n = idx + w; if (visited[n] == 0 && g[n] < threshold) { visited[n] = 1; queue[tail++] = n; } }
        }
        return tail;
    }

    /// <summary>Mit Verfolgung: Nach einem Treffer wird der Knauf in der Nähe der letzten Position bevorzugt und mit gelockerten Bedingungen gesucht.</summary>
    public Observation? Detect(Mat frame, Rect crop)
    {
        var o = DetectCore(frame, crop, false) ?? (lockedHue != null ? DetectCore(frame, crop, true) : null);
        if (o != null) { lastCx = o.Cx; lastCy = o.Cy; lastSize = o.Size; missed = 0; }
        else if (missed < 999) missed++;
        return o;
    }

    private Observation? DetectCore(Mat frame, Rect crop, bool relaxed)
    {
        double frameW = frame.Width;
        double scale = Math.Min(1.0, AnalysisWidth / (double)crop.Width);
        int w = Math.Max(48, (int)Math.Round(crop.Width * scale));
        int h = Math.Max(48, (int)Math.Round(crop.Height * scale));
        double sx = w / (double)crop.Width, sy = h / (double)crop.Height;

        using var roi = new Mat(frame, crop);
        using var small = new Mat();
        Cv2.Resize(roi, small, new OpenCvSharp.Size(w, h), 0, 0, InterpolationFlags.Area);
        using var blur = new Mat();
        Cv2.GaussianBlur(small, blur, new OpenCvSharp.Size(3, 3), 0);
        // Dunkle Kamerabilder automatisch aufhellen (Gain aus dem 95%-Helligkeitswert), damit Schwellen und Farbmaske stabil bleiben
        using var grayPre = new Mat();
        Cv2.CvtColor(blur, grayPre, ColorConversionCodes.BGR2GRAY);
        var pre = new byte[w * h];
        Marshal.Copy(grayPre.Data, pre, 0, pre.Length);
        var hist = new int[256];
        foreach (var pv in pre) hist[pv]++;
        int acc = 0, p95 = 255, limit = (int)(pre.Length * 0.05);
        for (int v = 255; v >= 0; v--) { acc += hist[v]; if (acc >= limit) { p95 = v; break; } }
        double gain = Math.Clamp(150.0 / Math.Max(25, p95), 0.5, 5.0);
        if (relaxed && p95 >= 200) gain = Math.Min(gain, 0.6);
        using var boosted = new Mat();
        Mat src = blur;
        if (gain > 1.15 || gain < 0.87) { Cv2.ConvertScaleAbs(blur, boosted, gain, 0); src = boosted; }
        using var hsvMat = new Mat();
        Cv2.CvtColor(src, hsvMat, ColorConversionCodes.BGR2HSV);
        using var grayMat = new Mat();
        Cv2.CvtColor(src, grayMat, ColorConversionCodes.BGR2GRAY);

        int total = w * h;
        var g = new byte[total];
        var hv = new byte[total * 3];
        Marshal.Copy(grayMat.Data, g, 0, total);
        Marshal.Copy(hsvMat.Data, hv, 0, total * 3);

        if (queue.Length < total) { queue = new int[total]; visited = new byte[total]; }

        // Farbmaske (gesättigt + nicht schwarz), ggf. auf die gelernte Markerfarbe eingeschränkt
        var colored = new byte[total];
        int satMin = relaxed ? 22 : 45, valMin = relaxed ? 20 : 24, hueTol = relaxed ? 24 : 16;
        int lh = lockedHue ?? -1;
        for (int i = 0; i < total; i++)
        {
            bool c = hv[i * 3 + 1] > satMin && g[i] > valMin;
            if (c && lh < 0)
            {
                int hh = hv[i * 3];
                if (hh <= 22 || hh >= 168) c = false;   // Hautfarbe nie als Marker lernen
            }
            if (c && lh >= 0)
            {
                int d = Math.Abs(hv[i * 3] - lh);
                d = Math.Min(d, 180 - d);
                c = d <= hueTol;
            }
            colored[i] = c ? (byte)1 : (byte)0;
        }

        // Integralbild der Farbmaske für schnelle Randabdeckungs-Abfragen
        int iw = w + 1;
        var integ = new int[iw * (h + 1)];
        for (int y = 0; y < h; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < w; x++)
            {
                rowSum += colored[y * w + x];
                integ[(y + 1) * iw + (x + 1)] = integ[y * iw + (x + 1)] + rowSum;
            }
        }
        double Cover(int x0, int y0, int x1, int y1)
        {
            if (x1 <= x0 || y1 <= y0) return 0;
            int sum = integ[y1 * iw + x1] - integ[y0 * iw + x1] - integ[y1 * iw + x0] + integ[y0 * iw + x0];
            return sum / (double)((x1 - x0) * (y1 - y0));
        }

        double minSide = 0.02 * frameW * sx, maxSide = 0.25 * frameW * sx;
        double minA = minSide * minSide * 0.6;
        double maxA = Math.Min(maxSide * maxSide * 0.9, total * 0.5);

        double bestScore = 0, bestRaw = 0;
        bool tracking = missed <= 20 && lastSize > 0;
        int bestT = 0, bestSeed = -1, bx = 0, by = 0, bw = 0, bh = 0;

        for (int t = 20; t <= (relaxed ? 200 : 150); t += 8)
        {
            Array.Clear(visited, 0, total);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (visited[idx] != 0 || g[idx] >= t) continue;
                    int area = Flood(g, w, h, t, idx, 0, 0, w, h, out int minX, out int minY, out int maxX, out int maxY);
                    if (area < minA || area > maxA) continue;
                    int cw = maxX - minX + 1, ch = maxY - minY + 1;
                    double ratio = cw / (double)ch;
                    if (ratio < .55 || ratio > 1.8) continue;
                    double fill = area / (double)(cw * ch);
                    if (fill < .6) continue;
                    int p = Math.Max(3, (int)(.3 * Math.Max(cw, ch)));
                    int x0 = Math.Max(0, minX - p), y0 = Math.Max(0, minY - p);
                    int x1 = Math.Min(w, maxX + 1 + p), y1 = Math.Min(h, maxY + 1 + p);
                    double top = Cover(minX, y0, maxX + 1, minY);
                    double bottom = Cover(minX, maxY + 1, maxX + 1, y1);
                    double left = Cover(x0, minY, minX, maxY + 1);
                    double right = Cover(maxX + 1, minY, x1, maxY + 1);
                    double sg = Math.Min(Math.Min(top, bottom), Math.Min(left, right));
                    double mean = (top + bottom + left + right) / 4.0;
                    bool gated = false;
                    if (tracking)
                    {
                        double cxf = crop.X + (minX + maxX + 1) / 2.0 / sx, cyf = crop.Y + (minY + maxY + 1) / 2.0 / sy;
                        double szf = Math.Sqrt(area) / sx;
                        gated = Math.Abs(cxf - lastCx) < 0.09 * frameW && Math.Abs(cyf - lastCy) < 0.09 * frameW
                                && szf > 0.6 * lastSize && szf < 1.6 * lastSize;
                    }
                    if (sg < (gated ? .35 : .6) || (gated && mean < .5)) continue;
                    double raw = sg * mean * (1 - Math.Abs(Math.Log(ratio)) * .5) * Math.Min(1, fill / .85);
                    double score = gated ? raw * 1.6 : (tracking ? raw * .5 : raw);
                    if (score > bestScore)
                    {
                        bestScore = score; bestRaw = raw; bestT = t; bestSeed = idx;
                        bx = minX; by = minY; bw = cw; bh = ch;
                    }
                }
            }
        }
        if (bestSeed < 0) return null;

        // Verfeinern: Schwelle genau zwischen Lochhelligkeit und Farbring legen -> beleuchtungsunabhängige Kontur
        Array.Clear(visited, 0, total);
        int blobArea = Flood(g, w, h, bestT, bestSeed, 0, 0, w, h, out _, out _, out _, out _);
        var vals = new byte[blobArea];
        for (int i = 0; i < blobArea; i++) vals[i] = g[queue[i]];
        Array.Sort(vals);
        double hm = vals[blobArea / 2];

        int pad = Math.Max(3, (int)(.3 * Math.Max(bw, bh)));
        int rx0 = Math.Max(0, bx - pad), ry0 = Math.Max(0, by - pad);
        int rx1 = Math.Min(w, bx + bw + pad), ry1 = Math.Min(h, by + bh + pad);
        var ringVals = new List<byte>();
        var ringHues = new List<double>();
        for (int y = ry0; y < ry1; y++)
            for (int x = rx0; x < rx1; x++)
            {
                if (x >= bx && x < bx + bw && y >= by && y < by + bh) continue;
                int idx = y * w + x;
                if (colored[idx] == 0) continue;
                ringVals.Add(g[idx]);
                ringHues.Add(hv[idx * 3]);
            }
        if (ringVals.Count < 20) return null;
        ringVals.Sort();
        double rm = ringVals[ringVals.Count / 2];
        if (rm < (relaxed ? 1.08 : 1.15) * hm || rm - hm < (relaxed ? 4 : 6)) return null;

        int padR = (int)(.5 * Math.Max(bw, bh));
        int X0 = Math.Max(0, bx - padR), Y0 = Math.Max(0, by - padR);
        int X1 = Math.Min(w, bx + bw + padR), Y1 = Math.Min(h, by + bh + padR);
        int center = Math.Min(h - 1, by + bh / 2) * w + Math.Min(w - 1, bx + bw / 2);
        int m00 = 0;
        foreach (double frac in new[] { 0.5, 0.35, 0.2 })
        {
            double t2 = hm + frac * (rm - hm);
            int start = g[center] < t2 ? center : (g[bestSeed] < t2 ? bestSeed : -1);
            if (start < 0) continue;
            Array.Clear(visited, 0, total);
            int a = Flood(g, w, h, t2, start, X0, Y0, X1, Y1, out _, out _, out _, out _);
            if (a >= 10 && a <= 1.8 * blobArea) { m00 = a; break; }   // läuft die Fläche aus (Leck in dunklen Hintergrund) -> strengere Schwelle
        }
        if (m00 < 10) return null;

        double sumX = 0, sumY = 0;
        for (int i = 0; i < m00; i++) { sumX += queue[i] % w; sumY += queue[i] / w; }
        double mx = sumX / m00, my = sumY / m00;
        double mu20 = 0, mu02 = 0, mu11 = 0, r2sum = 0, zr = 0, zi = 0;
        for (int i = 0; i < m00; i++)
        {
            double dx = queue[i] % w - mx, dy = queue[i] / w - my;
            mu20 += dx * dx; mu02 += dy * dy; mu11 += dx * dy;
            double r2 = dx * dx + dy * dy;
            r2sum += r2;
            if (r2 > 1e-9)
            {
                double a = dx * dx - dy * dy, b = 2 * dx * dy;      // (dx + i dy)^2
                zr += (a * a - b * b) / r2;                          // Re (dx + i dy)^4 / r^2
                zi += (2 * a * b) / r2;                              // Im (dx + i dy)^4 / r^2
            }
        }
        mu20 /= m00; mu02 /= m00; mu11 /= m00;
        double den = mu20 + mu02;
        if (den < 1e-9 || r2sum < 1e-9) return null;

        var obs = new Observation
        {
            Cx = crop.X + mx / sx,
            Cy = crop.Y + my / sy,
            Size = Math.Sqrt(m00) / sx,
            E1 = (mu20 - mu02) / den,
            E2 = 2 * mu11 / den,
            C4 = zr / r2sum,
            S4 = zi / r2sum,
            Confidence = bestRaw,
            Hue = CircularMeanHue(ringHues),
            Contrast = rm / Math.Max(1, hm),
            FrameW = frameW
        };

        // Markerfarbe selbstständig festlegen: nach 12 aufeinanderfolgenden, ortsstabilen Treffern einrasten
        if (lockedHue == null)
        {
            bool near = streak > 0 && Math.Abs(obs.Cx - lastX) < 0.03 * frameW && Math.Abs(obs.Cy - lastY) < 0.03 * frameW;
            if (bestRaw >= .7 && near) streak++;
            else { streak = bestRaw >= .7 ? 1 : 0; hueHistory.Clear(); }
            if (streak > 0) hueHistory.Add(obs.Hue);
            lastX = obs.Cx; lastY = obs.Cy;
            if (streak >= 12) lockedHue = (int)Math.Round(CircularMeanHue(hueHistory)) % 180;
        }
        return obs;
    }
}
