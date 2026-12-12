using System.Reflection;

namespace ShiftTracker;

/// <summary>App icon / logo, loaded from the embedded assets/icon.png (silently absent if the file is missing at build time).</summary>
internal static class AppIcon
{
    private static Bitmap? logo;
    private static Icon? window;
    private static bool loaded;

    public static Bitmap? Logo { get { Load(); return logo; } }
    public static Icon? Window { get { Load(); return window; } }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png");
            if (stream == null) return;
            using var raw = new Bitmap(stream);
            logo = new Bitmap(raw);
            using var small = new Bitmap(logo, new Size(64, 64));
            window = Icon.FromHandle(small.GetHicon());
        }
        catch { }
    }
}
