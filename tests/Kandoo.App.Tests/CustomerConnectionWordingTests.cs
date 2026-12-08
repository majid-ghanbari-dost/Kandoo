using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-025 §4 parity (dispatch round 4, R-028 row 8): the customer connection states show only
/// ruled friendly Persian wording plus retry — no raw errors, no ports, no tokens — and the
/// technical text exists only behind the «کپی گزارش خطا» action. These facts guard that split
/// failing-build: the on-screen sentences carry no Latin letters/digits/ports, the actions come
/// from the shared error component, and the customer code-behinds never touch exception text.
/// </summary>
public sealed class CustomerConnectionWordingTests
{
    private static string Source(string fileName) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine("src/Kandoo.App", fileName)));

    [Theory]
    [InlineData("در حال حاضر ارتباط با سرور ممکن نیست.")]
    [InlineData("در حال بارگذاری فاکتورها…")]
    [InlineData("در حال بارگذاری فاکتور…")]
    [InlineData("ورود مشتری لازم است.")]
    [InlineData("درخواست‌ها زیاد است؛ کمی بعد دوباره تلاش کنید.")]
    [InlineData("درخواست انجام نشد.")]
    [InlineData("فاکتور یافت نشد.")]
    [InlineData("کد نادرست یا منقضی شده است.")]
    public void Customer_Connection_Sentences_Are_Friendly_Persian_With_No_Technical_Leaks(string sentence)
    {
        // The ruling: friend to the merchant family, no tech words, no Latin, no numbers —
        // exactly the guard HubServiceMessagesTests applies to the shared component strings.
        Assert.DoesNotMatch("[A-Za-z]", sentence);
        Assert.DoesNotMatch("[0-9]", sentence);
        Assert.DoesNotContain("هاب", sentence);
        Assert.DoesNotContain(":", sentence);
    }

    [Fact]
    public void The_Customer_Pages_Use_The_Shared_Error_Component_For_The_Actions()
    {
        var invoices = Source("CustomerInvoicesPage.xaml.cs");
        var detail = Source("CustomerInvoiceDetailPage.xaml.cs");
        var otp = Source("CustomerOtpPage.xaml.cs");

        foreach (var code in new[] { invoices, detail, otp })
        {
            Assert.Contains("HubServiceMessages.CopyReportLabel", code);
            Assert.Contains("CustomerErrorReport.Build(", code);
            // No exception text may reach any screen string: the pages never read .Message.
            Assert.DoesNotContain(".Message", code);
        }

        // Retry lives wherever a dead-end failure exists (the OTP page's send/enter buttons
        // ARE its retry, per the parity ruling documented in its XAML comment).
        Assert.Contains("HubServiceMessages.RetryLabel", invoices);
        Assert.Contains("HubServiceMessages.RetryLabel", detail);
    }

    [Fact]
    public void The_Copied_Report_Carries_The_Technical_Detail_The_Screen_Never_Shows()
    {
        var report = CustomerErrorReport.Build(
            "customer-invoices",
            "http://10.0.2.2:5214",
            new InvalidOperationException("connection refused (raw detail)"));

        Assert.Contains(HubServiceMessages.ReportHeader, report);
        Assert.Contains("http://10.0.2.2:5214", report);
        Assert.Contains("connection refused (raw detail)", report);
        Assert.Contains("InvalidOperationException", report);
    }

    [Fact]
    public void The_Connection_Sentences_Exist_In_The_Customer_Pages()
    {
        var invoices = Source("CustomerInvoicesPage.xaml.cs");
        var detail = Source("CustomerInvoiceDetailPage.xaml.cs");
        var otp = Source("CustomerOtpPage.xaml.cs");

        Assert.Contains("در حال حاضر ارتباط با سرور ممکن نیست.", invoices);
        Assert.Contains("در حال حاضر ارتباط با سرور ممکن نیست.", detail);
        Assert.Contains("در حال حاضر ارتباط با سرور ممکن نیست.", otp);
        Assert.Contains("فاکتور یافت نشد.", detail);
    }
}
