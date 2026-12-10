using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// ANY AGENT test hardening (follow-up of the PR #51 pair review, Q-REVIEW-PR51):
/// board-text fidelity gate for the C-92 store phone chrome and the Android
/// Customers phone screen. Only board-sourced texts are gated — the un-boarded
/// copy flagged in Q-REVIEW-PR51.md must NOT be frozen by tests until its
/// wording is approved. Sample data and [placeholders] are dynamic and excluded
/// by construction. Comparison normalizes ZWNJ and the ی/ي, ک/ك letter variants
/// plus whitespace (same as C97CustomerBoardTextTests).
/// </summary>
public sealed class C92PhoneChromeBoardTextTests
{
    /// <summary>
    /// The Phone-* boards define one shared 4-tab bottom nav; the shared chrome
    /// component must render exactly those labels.
    /// </summary>
    [Fact]
    public void C92_Phone_Nav_Labels_Are_Verbatim_In_Board_And_Chrome()
    {
        var labels = new[] { "بازبینی", "فاکتور", "کالاها", "بیشتر" };
        var board = Normalize(File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("docs/design/Phone-Review.dc.html")));
        var chrome = Normalize(File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs")));

        foreach (var label in labels)
        {
            Assert.True(
                board.Contains(Normalize(label), StringComparison.Ordinal),
                $"Phone-Review board is missing nav label «{label}» — fix the board or this test table.");
            Assert.True(
                chrome.Contains(Normalize(label), StringComparison.Ordinal),
                $"AndroidStorePhoneChrome.cs is missing board nav label «{label}».");
        }
    }

    /// <summary>
    /// Structural board copy of the Customers phone screen must exist verbatim in
    /// the screen sources. Excludes the Q-REVIEW-PR51 strings (no board source).
    /// </summary>
    [Fact]
    public void C92_Phone_Customers_Board_Texts_Are_Verbatim_In_Screen()
    {
        var required = new[]
        {
            "مشتری‌ها",
            "جست‌وجو: نام یا شماره",
            "بازبینی",
            "فاکتور",
            "کالاها",
            "بیشتر",
        };
        var boardPath = "docs/design/Phone-Customers.dc.html";
        var files = new[]
        {
            "src/Kandoo.App/Platforms/Android/AndroidStoreCustomersPage.cs",
            "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs",
        };

        var board = Normalize(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(boardPath)));
        var haystack = Normalize(string.Join(
            "\n",
            files.Select(f => File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(f)))));

        foreach (var text in required)
        {
            Assert.True(
                haystack.Contains(Normalize(text), StringComparison.Ordinal),
                $"Customers phone screen: board text «{text}» not found in [{string.Join(", ", files)}]");
            Assert.True(
                board.Contains(Normalize(text), StringComparison.Ordinal),
                $"Customers phone screen: required text «{text}» is not in its own board file — fix this test table.");
        }
    }

    /// <summary>
    /// Board-sourced structural texts of the remaining PR #51 phone screens (Q-REVIEW-PR51's
    /// companion gap report: docs/questions/Q-C96-02.md). Only texts that exist on both sides
    /// are gated — the documented gaps are NOT frozen here.
    /// </summary>
    [Theory]
    [InlineData("docs/design/Phone-More.dc.html",
        new[] { "src/Kandoo.App/Platforms/Android/AndroidStoreMorePage.cs", "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs" },
        new[] { "بیشتر", "مشتری‌ها", "حسابداری", "دستگاه‌ها و دسترسی", "تنظیمات", "راهنما", "بازبینی", "فاکتور", "کالاها" })]
    [InlineData("docs/design/Phone-Return.dc.html",
        new[] { "src/Kandoo.App/Platforms/Android/AndroidStoreReturnPage.cs", "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs" },
        new[] { "برگشت فاکتور", "تعداد برگشتی", "دلیل (الزامی)", "ثبت برگشت", "بازبینی", "فاکتور", "کالاها", "بیشتر" })]
    [InlineData("docs/design/Phone-Accounting.dc.html",
        new[] { "src/Kandoo.App/Platforms/Android/AndroidStoreAccountingPage.cs", "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs" },
        new[] { "حسابداری", "امروز", "این هفته", "این ماه", "طلب از مشتری‌ها", "ارزش موجودی انبار", "کارت‌خوان", "کارت‌به‌کارت", "نقدی", "نمای حرفه‌ای (برای حسابدار)" })]
    public void C92_Phone_Board_Texts_Are_Verbatim_In_Screens(string board, string[] files, string[] required)
    {
        var boardText = Normalize(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(board)));
        var haystack = Normalize(string.Join(
            "\n",
            files.Select(f => File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(f)))));

        foreach (var text in required)
        {
            Assert.True(
                haystack.Contains(Normalize(text), StringComparison.Ordinal),
                $"Phone screen: board text «{text}» not found in [{string.Join(", ", files)}] (board {board})");
            Assert.True(
                boardText.Contains(Normalize(text), StringComparison.Ordinal),
                $"Phone screen: required text «{text}» is not in its own board file — fix this test table.");
        }
    }

    /// <summary>
    /// Remaining board-sourced texts of the C-AND-STORE phone surfaces (Q-C96-02 gap map).
    /// Phone-Product-v2 governs over Phone-Product (v2 = current spec). Un-boarded and
    /// unimplemented copy is documented in Q-C96-02.md and deliberately NOT gated.
    /// </summary>
    [Theory]
    [InlineData("docs/design/Phone-Products.dc.html",
        new[] { "src/Kandoo.App/Platforms/Android/AndroidStoreProductsPage.cs", "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs" },
        new[] { "کالاها", "همه", "قیمت ناقص", "کالای جدید", "بازبینی", "فاکتور", "بیشتر" })]
    [InlineData("docs/design/Phone-Product-v2.dc.html",
        new[] { "src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs", "src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs" },
        new[] { "ثبت کالا", "کالای جدید", "کالا را ریز کنید", "نام کالا", "گروه / زیرگروه (اختیاری)", "نوع", "رنگ", "قیمت فروش", "قیمت خرید", "تعداد در انبار", "تگ رقمی", "خودکار", "بازبینی", "فاکتور" })]
    // Q-REVIEW-PR75 note 1: the phone pairing consumer is MainPage's PairingSection
    // (HubPairingDataSource.PairAsync), not the desktop Settings/Devices admin pages.
    [InlineData("docs/design/Phone-Pair.dc.html",
        new[] { "src/Kandoo.App/MainPage.xaml", "src/Kandoo.App/MainPage.xaml.cs" },
        new[] { "اتصال به فروشگاه", "کد جفت‌سازی را از صفحه‌ی «دستگاه‌ها» در ویندوز مرکزی فروشگاه بخوانید و اینجا بنویسید.", "سطح دسترسی شما را مدیر فروشگاه هنگام صدور کد تعیین کرده است.", "کد جفت‌سازی", "اتصال" })]
    public void C92_Remaining_Phone_Board_Texts_Are_Verbatim_In_Screens(string board, string[] files, string[] required)
    {
        var boardText = Normalize(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(board)));
        var haystack = Normalize(string.Join(
            "\n",
            files.Select(f => File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(f)))));

        foreach (var text in required)
        {
            Assert.True(
                haystack.Contains(Normalize(text), StringComparison.Ordinal),
                $"Phone screen: board text «{text}» not found in [{string.Join(", ", files)}] (board {board})");
            Assert.True(
                boardText.Contains(Normalize(text), StringComparison.Ordinal),
                $"Phone screen: required text «{text}» is not in its own board file — fix this test table.");
        }
    }

    /// <summary>ZWNJ + letter-variant + whitespace normalization for the comparison.</summary>
    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\u200c': // ZWNJ
                    continue;
                case 'ي':
                    builder.Append('ی');
                    break;
                case 'ك':
                    builder.Append('ک');
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }
}
