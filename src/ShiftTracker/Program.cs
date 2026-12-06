namespace ShiftTracker;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Loc.Language = SettingsStore.Load().Language;
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
