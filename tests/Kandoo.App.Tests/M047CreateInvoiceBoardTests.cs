using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-047 Task 1 source pins: <c>CreateInvoicePage</c> rebuilt from <c>docs/design/Invoice.dc.html</c>.
/// The board text, the rail + form column, the product picker that replaces the typed identifiers,
/// the owner-session Hub client and the store-safe error path are all pinned here, because none of
/// them can be exercised without a Hub and a window.
/// </summary>
public sealed class M047CreateInvoiceBoardTests
{
    private static readonly Regex LineComment = new(@"//[^\n]*", RegexOptions.Compiled);

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }

    private static string PageFile(string name) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", name));

    private static string Xaml => PageFile("CreateInvoicePage.xaml");

    private static string Code => LineComment.Replace(PageFile("CreateInvoicePage.xaml.cs"), string.Empty);

    private static int Occurrences(string haystack, string needle) =>
        haystack.Split(needle, StringSplitOptions.None).Length - 1;

    [Fact]
    public void PageTakesTheStoreRailAndTheFormColumn()
    {
        // The shape StoreSidebarHelper.ApplyContentContainer needs: [rail | ScrollView].
        Assert.Contains("ColumnDefinitions=\"Auto,*\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SidebarHost\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("Grid.Column=\"1\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("Padding=\"40,28\"", Xaml, StringComparison.Ordinal);

        Assert.Contains("StoreSidebarHelper.AttachSidebar(", Code, StringComparison.Ordinal);
        Assert.Contains("StoreSidebarSection.Invoices", Code, StringComparison.Ordinal);
        // form column (960 px), not the 1180 px list column
        Assert.Contains("formLayout: true", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void NoTechnicalFieldIsOnTheScreen()
    {
        // M-047: the operation id is generated in code and the product id is replaced by the picker.
        Assert.DoesNotContain("شناسه عملیات", Xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("شناسه کالا", Xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("OperationIdEntry", Code, StringComparison.Ordinal);
        Assert.DoesNotContain("ProductIdEntry", Code, StringComparison.Ordinal);

        // …and the id is still generated, once per attempt.
        Assert.Contains("invoice-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void ProductComesFromTheHubCatalogNotFromATypedIdentifier()
    {
        Assert.Contains("x:Name=\"ProductTagEntry\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ProductNameEntry\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"StockLabel\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"LineTotalLabel\"", Xaml, StringComparison.Ordinal);

        Assert.Contains("new HubProductDataSource(", Code, StringComparison.Ordinal);
        // search by name / code / barcode with the app's digit normalisation
        Assert.Contains("HubConnectionResolver.NormalizeSearchDigits(", Code, StringComparison.Ordinal);
        Assert.Contains("row.UnitPriceRials", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCustomerSwitchAndThePrintCheckboxArePinned()
    {
        Assert.Contains("x:Name=\"CustomerPhoneSwitch\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"PrintCheckbox\"", Xaml, StringComparison.Ordinal);
        // the per-invoice decision of 2026-12-01 goes through the shared rule
        Assert.Contains("InvoiceCustomerNumber.TryCreate(", Code, StringComparison.Ordinal);
        Assert.Contains("customerPhoneDeclined: declined", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePageUsesTheOwnerSessionClient()
    {
        Assert.Contains("StoreSidebarHelper.CreateHubHttpClient()", Code, StringComparison.Ordinal);
        Assert.DoesNotContain("new HttpClient(", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void FailuresArePersianAndTheTechnicalDetailGoesToTheReport()
    {
        // no exception text may be assigned to a label, and no interpolated exception either
        Assert.DoesNotMatch(new Regex(@"\.Text\s*=\s*exception\.Message\s*;"), Code);
        Assert.DoesNotMatch(new Regex(@"\.Text\s*=\s*\$""[^""]*\{exception\.Message\}"), Code);
        Assert.Contains("StorePageDiagnostics.RecordPageError(", Code, StringComparison.Ordinal);
        Assert.Contains("کپی گزارش خطا", Xaml, StringComparison.Ordinal);
        Assert.Contains("HubServiceMessages.UnavailableTitle", Code, StringComparison.Ordinal);
        Assert.Contains("HubServiceMessages.UnexpectedSubtitle", Code, StringComparison.Ordinal);
    }

    [Fact]
    public void BoardCopyIsOnThePage()
    {
        string[] boardText =
        {
            "صدور فاکتور", "فروش", "اجاره (به‌زودی)", "سایر خدمات (به‌زودی)",
            "شماره‌ی مشتری (برای پیامک فاکتور)", "تاریخ", "نام مشتری (الزامی)",
            "کالاها", "تگ رقمی (سریع‌ترین راه)", "یا نام کالا", "نوع", "رنگ", "تعداد",
            "موجودی:", "روش تسویه", "کارت‌خوان", "کارت‌به‌کارت", "نقدی",
            "چاپ فاکتور برای مشتری (اختیاری)", "فاکتور دیجیتال همیشه برای مشتری پیامک می‌شود.",
        };
        foreach (var text in boardText)
        {
            Assert.Contains(text, Xaml, StringComparison.Ordinal);
        }

        // the two other services are announced, never offered
        Assert.Contains("x:Name=\"RentTabButton\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OtherServiceTabButton\"", Xaml, StringComparison.Ordinal);
        Assert.Equal(2, Occurrences(Xaml, "IsEnabled=\"False\""));
    }

    [Fact]
    public void BothThemesArePainted()
    {
        // Every text colour is a light/dark pair (M026ThemeTextContrastTests enforces the same on
        // every page): the amber tab keeps ink on honey in both themes through the paired binding.
        Assert.True(Occurrences(Xaml, "AppThemeBinding") >= 20,
            "the page must carry a light/dark pair for every surface, label and border");
        Assert.Equal(0, Occurrences(Xaml, "TextColor=\"{StaticResource Ink}\""));
        Assert.Equal(1, Occurrences(Xaml, "BackgroundColor=\"{StaticResource Honey}\""));
        Assert.Contains("TextColor=\"{AppThemeBinding Light={StaticResource Ink}, Dark={StaticResource Ink}}\"", Xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("TextColor=\"{StaticResource Wax}\"", Xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("TextColor=\"{StaticResource Cream}\"", Xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void SettlementRadiosAreDisplayOnly()
    {
        // The Hub needs an integer amount per payment, and the board has no amount field, so the
        // radios must never reach the issue body (M-047 manager note 1).
        Assert.Contains("x:Name=\"CardReaderRadio\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CardToCardRadio\"", Xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CashRadio\"", Xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("PaymentMethod", Code, StringComparison.Ordinal);
        Assert.DoesNotContain("CardReaderRadio.IsChecked", Code, StringComparison.Ordinal);
    }
}
