using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-028 §1 (PO ruling): the golden-hexagon logo (assets in <c>assets/brand/</c>) is shown in the
/// sidebar header to the LEFT of the word «کندو» at the top of the main menu — and the sidebar is
/// on every page, so the logo is on every page — plus the Setup page and the phone app header.
/// Evidence: a sidebar-header crop in the screenshot index (stage2 evidence). These pins fail the
/// build if any of the three placements, their order, or the shared brand MauiImage id regresses.
/// </summary>
public sealed class M028LogoEverywhereTests
{
    private static string RepoFile(string relative) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(relative), Encoding.UTF8);

    [Fact]
    public void BrandMark_IsTheOwnerAsset_ThroughOneSharedMauiImageId()
    {
        var csproj = RepoFile("src/Kandoo.App/Kandoo.App.csproj");
        Assert.Contains(@"..\..\assets\brand\kandoo-logo-48.png", csproj, StringComparison.Ordinal);
        Assert.Contains(@"Link=""Resources\Images\kandoo_logo.png""", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void SidebarHeader_ShowsTheLogo_LeftOfTheWordKandoo()
    {
        var sidebar = RepoFile("src/Kandoo.App/StoreSidebarHelper.cs");
        Assert.Contains("Source = \"kandoo_logo.png\"", sidebar, StringComparison.Ordinal);
        // PO wording: the logo sits to the LEFT of «کندو». The brand row is pinned LTR so RTL
        // page flow can never flip the [logo][word] order.
        Assert.Contains("FlowDirection = FlowDirection.LeftToRight", sidebar, StringComparison.Ordinal);
        var logoAt = sidebar.IndexOf("kandoo_logo.png", StringComparison.Ordinal);
        var wordAt = sidebar.IndexOf("Text = \"کندو\"", StringComparison.Ordinal);
        Assert.True(logoAt >= 0 && wordAt > logoAt,
            "the «کندو» label must follow the logo inside the LTR brand row (logo rendered on the left).");
    }

    [Fact]
    public void SetupPage_ShowsTheLogo()
    {
        var setup = RepoFile("src/Kandoo.App/SetupWizardPage.xaml");
        Assert.Contains("kandoo_logo.png", setup, StringComparison.Ordinal);
    }

    [Fact]
    public void PhoneStoreHeader_ShowsTheLogo_AtTheBoardMeasure_LeftOfTheTitle()
    {
        var chrome = RepoFile("src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs");
        // The shared factory (merged via #130) is the one source of the phone brand mark.
        Assert.Contains("CreateBrandLogo(", chrome, StringComparison.Ordinal);
        Assert.Contains("\"kandoo_logo.png\"", chrome, StringComparison.Ordinal);
        // Phone-Review-v2 board measures the header mark at 34 x 34.
        Assert.Contains("CreateBrandLogo(34)", chrome, StringComparison.Ordinal);
        // RTL flow renders the second child to the LEFT of the title — the same order as the rail.
        var titleAt = chrome.IndexOf("titleRow.Add(titleLabel)", StringComparison.Ordinal);
        var logoAt = chrome.IndexOf("titleRow.Add(brandMark)", StringComparison.Ordinal);
        Assert.True(titleAt >= 0 && logoAt > titleAt,
            "the brand mark must follow the title inside the RTL title row (logo rendered on the left).");
    }

    [Fact]
    public void PhoneCustomerLoginHeader_ShowsTheLogo()
    {
        var login = RepoFile("src/Kandoo.App/CustomerOtpPage.xaml");
        Assert.Contains("kandoo_logo.png", login, StringComparison.Ordinal);
    }

    [Fact]
    public void EvidenceIndex_CarriesTheSidebarHeaderCrop_InBothThemes()
    {
        var script = RepoFile("scripts/Capture-InstalledAppScreens.ps1");
        // The capture runs inside the per-theme loop, so one crop lands per theme in the index.
        Assert.Contains("SidebarHeader-$theme.png", script, StringComparison.Ordinal);
        Assert.Contains("Crop-EvidenceImage", script, StringComparison.Ordinal);
    }
}
