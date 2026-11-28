using Microsoft.Data.SqlClient;

namespace Kandoo.HolooConnector;

public sealed class HolooConsentRequiredException(string message) : InvalidOperationException(message);

/// <summary>
/// UX spec placement decision status for the Holoo read-only connection &amp; consent screen.
/// docs/product-ux-spec.md (§2.2, §8) explicitly leaves placement unresolved ([؟]), filed as Q-C93-01.
/// </summary>
public enum HolooConsentPlacementMode
{
    PendingPmResolution = 0,
    SetupWizardOptionalStep = 1,
    SettingsAccountingSection = 2,
    BothSetupAndSettings = 3,
}

public sealed record HolooReadOnlyConnectionSettings(
    bool ConsentGranted,
    string ManagerName,
    string SqlInstanceName,
    string DatabaseName,
    HolooAccessTier PreferredTier,
    bool ReadOnlyConfirmed,
    DateTimeOffset UpdatedAt)
{
    public void ValidateForPersistence()
    {
        if (string.IsNullOrWhiteSpace(ManagerName))
            throw new ArgumentException("ManagerName is required.", nameof(ManagerName));
        if (string.IsNullOrWhiteSpace(SqlInstanceName))
            throw new ArgumentException("SqlInstanceName is required.", nameof(SqlInstanceName));
        if (string.IsNullOrWhiteSpace(DatabaseName))
            throw new ArgumentException("DatabaseName is required.", nameof(DatabaseName));
        if (!Enum.IsDefined(PreferredTier))
            throw new ArgumentOutOfRangeException(nameof(PreferredTier));
    }

    public string ToReadOnlyConnectionString(
        string? serverOverride = null,
        bool? encrypt = null,
        bool trustServerCertificate = true)
    {
        if (!ConsentGranted || !ReadOnlyConfirmed)
            throw new HolooConsentRequiredException("Both ConsentGranted and ReadOnlyConfirmed are required before building a SQL connection string.");

        if (PreferredTier == HolooAccessTier.Tier3PrintCaptureFallback)
            throw new InvalidOperationException("Tier3PrintCaptureFallback does not permit SQL Server connections.");

        ValidateForPersistence();

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = string.IsNullOrWhiteSpace(serverOverride) ? SqlInstanceName.Trim() : serverOverride.Trim(),
            InitialCatalog = DatabaseName.Trim(),
            IntegratedSecurity = true,
            ApplicationIntent = ApplicationIntent.ReadOnly,
            PersistSecurityInfo = false,
            TrustServerCertificate = trustServerCertificate,
            ConnectTimeout = 10,
        };

        if (encrypt.HasValue)
            builder.Encrypt = encrypt.Value;

        return builder.ConnectionString;
    }

    public HolooConsentRecord ToConsentRecord(Guid? consentId = null) => new(
        consentId ?? Guid.NewGuid(),
        ConsentGranted && ReadOnlyConfirmed,
        ManagerName.Trim(),
        SqlInstanceName.Trim(),
        DatabaseName.Trim(),
        PreferredTier,
        UpdatedAt,
        Revoked: false,
        RevokedAt: null);
}

public sealed record HolooConsentTierOption(
    HolooAccessTier Tier,
    string TitleFa,
    string DescriptionFa,
    bool IsRecommended,
    bool RequiresElevatedWarning);

public sealed record HolooConsentPlacementDescriptor(
    HolooConsentPlacementMode PlacementMode,
    string QuestionId,
    string PrimaryRouteSpecFa,
    string FallbackRouteSpecFa,
    string UnresolvedReasonFa);

public sealed record HolooConsentScreenModel(
    string TitleFa,
    string SubtitleFa,
    string ConsentCheckboxLabelFa,
    string ReadOnlyConfirmationLabelFa,
    string ConfirmActionLabelFa,
    string RevokeActionLabelFa,
    string ReadOnlyBadgeFa,
    IReadOnlyList<string> GuaranteesFa,
    IReadOnlyList<HolooConsentTierOption> TierOptionsFa,
    HolooConsentPlacementDescriptor Placement);

/// <summary>
/// Canonical Persian copy, read-only guardrail guarantees, and UX-spec placement descriptor
/// for Holoo consent and connection settings (C-93 Phase 2; Q-C93-01).
/// </summary>
public static class HolooConsentUiPolicy
{
    public const string PlacementQuestionId = "Q-C93-01";
    public const string OriginBadgeFa = "ورود از هلو";
    public const string UnconfirmedStockBadgeFa = "موجودی تأییدنشده";

    public static HolooConsentScreenModel GetScreenModel(
        HolooConsentPlacementMode placementMode = HolooConsentPlacementMode.PendingPmResolution) => new(
        TitleFa: "اتصال فقط‌خواندنی به هلو",
        SubtitleFa: "کندو بدون هیچ تغییر یا نوشتن در دیتابیس هلو، فقط کالاها، مشتری‌ها و فاکتورهای اخیر را می‌خواند.",
        ConsentCheckboxLabelFa: "به‌عنوان مدیر فروشگاه رضایت می‌دهم کندو به‌صورت فقط‌خواندنی (Read-Only) به دیتابیس هلو متصل شود.",
        ReadOnlyConfirmationLabelFa: "تأیید می‌کنم هیچ تغییری در فاکتورها، موجودی و قیمت‌های داخل هلو ایجاد نمی‌شود و هر زمان بخواهم می‌توانم اتصال را قطع کنم.",
        ConfirmActionLabelFa: "تأیید و ذخیره اتصال فقط‌خواندنی",
        RevokeActionLabelFa: "لغو رضایت و قطع اتصال هلو",
        ReadOnlyBadgeFa: "فقط‌خواندنی (ApplicationIntent=ReadOnly)",
        GuaranteesFa: new[]
        {
            "هیچ فاکتور، قیمت، موجودی یا مشتری داخل نرم‌افزار هلو تغییر یا حذف نمی‌شود (اتصال ۱۰۰٪ فقط‌خواندنی).",
            "در حالت پیشنهادی، اتصال فقط روی کپی یا بکاپ دیتابیس هلو (HolooCopy) برقرار می‌شود تا به دیتابیس اصلی فشار نیاید.",
            "موجودی کالاهای واردشده از هلو با برچسب «موجودی تأییدنشده» ثبت می‌شود تا زمان شمارش فیزیکی انبار.",
            "فاکتورهای اخیر هلو پیش از ثبت قطعی وارد صف بررسی می‌شوند و نشان «ورود از هلو» روی آن‌ها می‌ماند.",
        },
        TierOptionsFa: new[]
        {
            new HolooConsentTierOption(
                HolooAccessTier.Tier1WindowsAdminProvisioning,
                "حالت پیشنهادی: کپی یا بکاپ دیتابیس هلو (HolooCopy)",
                "امن‌ترین روش؛ کندو به فایل کپی یا بکاپ بازیابی‌شده با حساب فقط‌خواندنی متصل می‌شود و هیچ تماسی با دیتابیس زنده هلو ندارد.",
                IsRecommended: true,
                RequiresElevatedWarning: false),
            new HolooConsentTierOption(
                HolooAccessTier.Tier2OneTimeAdminPassword,
                "حالت پیشرفته: اتصال مستقیم فقط‌خواندنی به SQL هلو",
                "فقط برای مدیران فنی با کاربر فقط‌خواندنی (db_datareader + DENY WRITE) و ApplicationIntent=ReadOnly (گذرواژه مدیر هرگز ذخیره نمی‌شود).",
                IsRecommended: false,
                RequiresElevatedWarning: true),
            new HolooConsentTierOption(
                HolooAccessTier.Tier3PrintCaptureFallback,
                "جایگزین بدون SQL (ثبت از مسیر چاپ / خروجی فایل)",
                "دریافت اطلاعات بدون برقراری اتصال SQL روی سرور هلو.",
                IsRecommended: false,
                RequiresElevatedWarning: false),
        },
        Placement: new HolooConsentPlacementDescriptor(
            PlacementMode: placementMode,
            QuestionId: PlacementQuestionId,
            PrimaryRouteSpecFa: "تنظیمات -> حسابداری و هلو -> اتصال فقط‌خواندنی هلو (پیشنهادی در Q-C93-01)",
            FallbackRouteSpecFa: "راه‌اندازی اولیه -> گام اختیاری ورود از هلو (با لینک از صفحه تنظیمات)",
            UnresolvedReasonFa: "در مشخصات محصول (§2.2 و §8 docs/product-ux-spec.md) محل نهایی [؟] علامت خورده و در Q-C93-01 از مدیر محصول پرسیده شده است."));

    public static HolooReadOnlyConnectionSettings CreateValidatedSettings(
        string managerName,
        string sqlInstanceName,
        string databaseName,
        HolooAccessTier preferredTier = HolooAccessTier.Tier1WindowsAdminProvisioning,
        bool consentGranted = true,
        bool readOnlyConfirmed = true,
        DateTimeOffset? now = null)
    {
        var settings = new HolooReadOnlyConnectionSettings(
            ConsentGranted: consentGranted,
            ManagerName: managerName,
            SqlInstanceName: sqlInstanceName,
            DatabaseName: databaseName,
            PreferredTier: preferredTier,
            ReadOnlyConfirmed: readOnlyConfirmed,
            UpdatedAt: now ?? DateTimeOffset.UtcNow);
        settings.ValidateForPersistence();
        return settings;
    }

    public static void SaveAndRecordConsent(
        SqliteHolooShadowStore store,
        HolooReadOnlyConnectionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);

        store.SaveConnectionSettings(settings);
        store.RecordConsent(settings.ToConsentRecord());
    }

    public static HolooReadOnlyConnectionSettings RevokeSettings(
        SqliteHolooShadowStore store,
        DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        var current = store.GetConnectionSettings();
        var at = now ?? DateTimeOffset.UtcNow;

        foreach (var existing in store.ListConsents().Where(static c => c.ConsentGranted && !c.Revoked))
            store.RevokeConsent(existing.ConsentId, at);

        if (current is null)
        {
            var emptyRevoked = new HolooReadOnlyConnectionSettings(
                false, "مدیر فروشگاه", "(none)", "(none)",
                HolooAccessTier.Tier3PrintCaptureFallback, false, at);
            store.SaveConnectionSettings(emptyRevoked);
            return emptyRevoked;
        }

        var revoked = current with
        {
            ConsentGranted = false,
            ReadOnlyConfirmed = false,
            UpdatedAt = at,
        };
        store.SaveConnectionSettings(revoked);
        return revoked;
    }
}
