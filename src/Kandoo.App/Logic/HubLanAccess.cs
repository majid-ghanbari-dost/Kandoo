namespace Kandoo.App.Logic;

/// <summary>
/// Opt-in switch for the Hub listening on the store network (PM 2026-12-26, phone pairing).
/// The Hub listens on this computer only until the owner first issues a phone pairing code on the
/// «دستگاه‌ها» page; that action turns the switch on (a marker file next to the Hub URL) and restarts
/// the Hub once. The switch is then kept, so every later start of the Hub listens on the store
/// network and the paired phone can find it again.
/// </summary>
public static class HubLanAccess
{
    public const string FileName = "kandoo.hub-lan.v1.txt";

    private static string MarkerPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FileName);

    /// <summary>True when the owner has enabled phone access.</summary>
    public static bool IsEnabled()
    {
        try
        {
            return File.Exists(MarkerPath());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Turns the switch on. Returns true only when it was off before (the Hub must restart).</summary>
    public static bool Enable()
    {
        try
        {
            var path = MarkerPath();
            if (File.Exists(path))
            {
                return false;
            }

            File.WriteAllText(path, "1");
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }
}
