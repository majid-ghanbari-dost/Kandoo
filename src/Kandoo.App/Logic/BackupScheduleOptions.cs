namespace Kandoo.App;

/// <summary>
/// The backup-schedule dropdown in the setup wizard (step 3, «برنامه پشتیبان‌گیری»)
/// lists two options in XAML item order: index 0 = «روزانه», index 1 = «هفتگی».
/// This pure mapping keeps the displayed choice, the persisted code in
/// kandoo.setup.v1.json, and the tests in exact agreement (DEF-05, owner img 13).
/// </summary>
public static class BackupScheduleOptions
{
    public const string Daily = "daily";
    public const string Weekly = "weekly";

    /// <summary>
    /// Saved schedule code → picker item index. Missing, corrupt, or unknown values
    /// resolve to «روزانه» (index 0): the dropdown must never enter step 3 without a
    /// visible value, so a sensible default is always shown (PM_LOG / DEF-05).
    /// </summary>
    public static int ResolveIndex(string? schedule) => schedule switch
    {
        Weekly => 1,
        _ => 0,
    };

    /// <summary>Picker item index → the code persisted on finish. The invalid
    /// index (<c>null</c>) case stays in the caller so an empty selection is
    /// still rejected by <see cref="SetupConfiguration.Create"/>.</summary>
    public static string ToScheduleCode(int index) => index == 1 ? Weekly : Daily;
}
