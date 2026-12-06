namespace Kandoo.App;

/// <summary>
/// M-024 §1 (PO ruling 2026-12-05): Diagnostics and developer tools (demo/real data
/// switch, manual Hub address, session id/token fields, states gallery, diagnostic
/// bundle, role switch) are visible ONLY in a debug build or when the environment
/// variable <c>KANDOO_DEV=1</c> is set. A release build shows none of it and never
/// displays a token or session id.
/// </summary>
public static class DevToolsGate
{
    public const string EnvironmentVariableName = "KANDOO_DEV";

    public static bool Enabled
    {
        get
        {
#if DEBUG
            return true;
#else
            return string.Equals(
                Environment.GetEnvironmentVariable(EnvironmentVariableName)?.Trim(),
                "1",
                StringComparison.Ordinal);
#endif
        }
    }
}
