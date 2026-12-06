using Kandoo.Core;

namespace Kandoo.App.Logic;

/// <summary>
/// The ONE answer to "which data folder does the installed Hub use?", shared by the app-launched
/// Hub and the installer-provisioned launcher.
/// </summary>
/// <remarks>
/// M-025: the app now starts the Hub itself on every launch. If it passed a different data folder
/// than First-Run Setup did, the owner would open their shop and find an EMPTY database — a worse
/// bug than the one being fixed. The installer records the chosen folder in
/// <c>HKLM\SOFTWARE\Kandoo\DataDirectory</c> and <c>Start-KandooHub.ps1</c> reads exactly that, so
/// this type reads it too:
/// 1. HKLM\SOFTWARE\Kandoo\DataDirectory (what Setup stored; 64-bit view, because the installer is)
/// 2. %LOCALAPPDATA%\Kandoo (the documented per-user default)
///
/// The containment rule (the data folder may never sit inside the install folder, because uninstall
/// removes the install folder) is NOT re-implemented here: it lives in <see cref="KandooDataPaths"/>
/// and is applied by <c>StoreLocalSettingsStore.ResolveInstalledDataRoot</c> (in the parent
/// namespace, <c>Kandoo.App</c>).
/// </remarks>
public static class HubDataRoot
{
    /// <summary>Registry location the installer writes (KandooHub.Installer.iss [Registry]).</summary>
    public const string RegistrySubKey = @"SOFTWARE\Kandoo";

    /// <summary>Value name holding the owner's chosen data folder.</summary>
    public const string RegistryValueName = "DataDirectory";

    /// <summary>
    /// Resolves the Hub data root for the installed app. Never throws: an unreadable registry or an
    /// invalid path falls back to the per-user default, exactly as the launcher does.
    /// </summary>
    /// <param name="readConfiguredDirectory">Injected in tests; reads HKLM in production.</param>
    /// <param name="installDirectory">
    /// The install root ({install}), when known. A configured folder inside it is refused by
    /// <c>StoreLocalSettingsStore.ResolveInstalledDataRoot</c>.
    /// </param>
    public static string Resolve(
        Func<string?>? readConfiguredDirectory = null,
        string? installDirectory = null,
        string? localApplicationData = null)
    {
        var configured = (readConfiguredDirectory ?? ReadConfiguredDirectory)();
        return StoreLocalSettingsStore.ResolveInstalledDataRoot(
            configuredDataDirectory: string.IsNullOrWhiteSpace(configured) ? null : configured.Trim(),
            localApplicationData: localApplicationData,
            installDirectory: installDirectory);
    }

    /// <summary>Reads HKLM\SOFTWARE\Kandoo\DataDirectory. Returns null when absent or unreadable.</summary>
    public static string? ReadConfiguredDirectory()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            // The installer is 64-bit, so the value lives in the 64-bit view even for a 32-bit process.
            using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(
                Microsoft.Win32.RegistryHive.LocalMachine,
                Microsoft.Win32.RegistryView.Registry64);
            using var key = root.OpenSubKey(RegistrySubKey, writable: false);
            var value = key?.GetValue(RegistryValueName) as string;
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return null;
        }
    }
}
