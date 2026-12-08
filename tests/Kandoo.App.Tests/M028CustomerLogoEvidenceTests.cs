using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-028 §1 / M-032 §2 parity (dispatch round 4, R-028 row 5): the header brand mark is on
/// EVERY customer screen, and the CI capture carries pixel evidence of it. The mark itself is
/// the owner's golden hexagon from <c>assets/brand/</c> (never redrawn — the redraw bans live
/// in <see cref="CustomerLoginLogoAndContrastTests"/>). This class pins the two halves of the
/// contract: the app-side named mark per page, and the capture-side evidence machinery
/// (<c>Get-FrameBrandMarkEvidence</c> writes <c>logo_mark</c> into the per-theme manifests and
/// raises <c>CUST_LOGO_MARK_MISSING</c> when a frame's mark did not render).
/// </summary>
public sealed class M028CustomerLogoEvidenceTests
{
    [Fact]
    public void Every_Customer_Screen_Header_Carries_The_Named_Brand_Mark()
    {
        foreach (var page in new[]
                 {
                     "src/Kandoo.App/CustomerOtpPage.xaml",
                     "src/Kandoo.App/CustomerInvoicesPage.xaml",
                     "src/Kandoo.App/CustomerInvoiceDetailPage.xaml",
                 })
        {
            var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(page));
            Assert.Contains("x:Name=\"HeaderBrandMark\"", xaml);
            Assert.Contains("Source=\"kandoo_logo.png\"", xaml);
            Assert.Contains("SemanticProperties.Description=\"لوگوی کندو\"", xaml);
        }
    }

    [Fact]
    public void The_Capture_Script_Verifies_The_Mark_Pixels_Per_Frame()
    {
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("scripts/Capture-CustomerScreens.ps1"));
        // The evidence function and its manifest/log contract (evidence names, M-028 §1 parity):
        Assert.Contains("Get-FrameBrandMarkEvidence", script);
        Assert.Contains("logo_mark = $logo", script);          // per-frame manifest field (any site)
        Assert.Contains("brand_pixels", script);
        Assert.Contains("CUST_LOGO_EVIDENCE", script);
        Assert.Contains("CUST_LOGO_MARK_MISSING", script);
        Assert.Contains("logo_evidence", script);              // summary manifest field
    }
}
