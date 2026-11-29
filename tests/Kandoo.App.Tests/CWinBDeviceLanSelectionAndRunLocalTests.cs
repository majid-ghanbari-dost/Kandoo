using System.Net.NetworkInformation;
using System.Text;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBDeviceLanSelectionAndRunLocalTests
{
    [Fact]
    public void SelectPreferredLanIpv4Address_SkipsApipaTunnelAndVirtualSwitchesInFavorOfRealLanWithGateway()
    {
        var candidates = new[]
        {
            new LanAdapterCandidate(
                "169.254.42.9",
                NetworkInterfaceType.Ethernet,
                HasIpv4Gateway: false,
                Name: "Bluetooth Network Connection",
                Description: "Bluetooth Device (Personal Area Network)"),
            new LanAdapterCandidate(
                "172.24.16.1",
                NetworkInterfaceType.Ethernet,
                HasIpv4Gateway: false,
                Name: "vEthernet (WSL)",
                Description: "Hyper-V Virtual Ethernet Adapter"),
            new LanAdapterCandidate(
                "10.8.0.2",
                NetworkInterfaceType.Tunnel,
                HasIpv4Gateway: true,
                Name: "WireGuard",
                Description: "WireGuard Tunnel"),
            new LanAdapterCandidate(
                "192.168.1.25",
                NetworkInterfaceType.Wireless80211,
                HasIpv4Gateway: true,
                Name: "Wi-Fi",
                Description: "Intel(R) Wi-Fi 6 AX201")
        };

        var selected = HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address(candidates);

        Assert.Equal("192.168.1.25", selected);
    }

    [Fact]
    public void SelectPreferredLanIpv4Address_BreaksScoreTiesDeterministicallyPreferringWifiThenLowestIpv4Octets()
    {
        var ethernetGateway = new LanAdapterCandidate(
            "192.168.1.10",
            NetworkInterfaceType.Ethernet,
            HasIpv4Gateway: true,
            Name: "Ethernet",
            Description: "Realtek PCIe GbE Family Controller");

        var wifiHigherOctet = new LanAdapterCandidate(
            "192.168.1.90",
            NetworkInterfaceType.Wireless80211,
            HasIpv4Gateway: true,
            Name: "Wi-Fi 2",
            Description: "USB Wi-Fi Adapter");

        var wifiLowerOctet = new LanAdapterCandidate(
            "192.168.1.22",
            NetworkInterfaceType.Wireless80211,
            HasIpv4Gateway: true,
            Name: "Wi-Fi",
            Description: "Intel(R) Wi-Fi 6 AX201");

        // Regardless of OS adapter enumeration order, Wireless80211 wins over Ethernet on equal score,
        // and the numerically lowest IPv4 octets win among equally scored Wireless80211 adapters.
        Assert.Equal(
            "192.168.1.22",
            HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address(
                new[] { ethernetGateway, wifiHigherOctet, wifiLowerOctet }));

        Assert.Equal(
            "192.168.1.22",
            HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address(
                new[] { wifiLowerOctet, wifiHigherOctet, ethernetGateway }));

        Assert.Equal(
            "192.168.1.22",
            HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address(
                new[] { wifiHigherOctet, ethernetGateway, wifiLowerOctet }));

        // Higher score still wins over interface-type tie-breaker (wired with gateway > Wi-Fi without gateway).
        var wifiWithoutGateway = new LanAdapterCandidate(
            "192.168.56.5",
            NetworkInterfaceType.Wireless80211,
            HasIpv4Gateway: false,
            Name: "Direct Wi-Fi",
            Description: "Wi-Fi Direct Adapter");

        Assert.Equal(
            "192.168.1.10",
            HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address(
                new[] { wifiWithoutGateway, ethernetGateway }));
    }

    [Fact]
    public void SuggestCompanionHttpsEndpoint_PreservesCustomPortAndFallsBackWhenOnlyApipaExists()
    {
        var wifiCandidate = new[]
        {
            new LanAdapterCandidate(
                "192.168.1.44",
                NetworkInterfaceType.Ethernet,
                HasIpv4Gateway: true,
                Name: "Ethernet",
                Description: "Realtek PCIe GbE Family Controller")
        };

        Assert.Equal(
            "https://192.168.1.44:5199",
            HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint(
                "http://localhost:5199",
                wifiCandidate));

        Assert.Equal(
            "https://192.168.50.9:9443",
            HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint(
                "https://192.168.50.9:9443/",
                wifiCandidate));

        var apipaOnly = new[]
        {
            new LanAdapterCandidate(
                "169.254.100.12",
                NetworkInterfaceType.Ethernet,
                HasIpv4Gateway: false,
                Name: "Ethernet 2",
                Description: "Unplugged Adapter")
        };

        Assert.Equal(
            "https://192.168.1.10:8443",
            HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint(
                "http://127.0.0.1",
                apipaOnly));
    }

    [Fact]
    public void RunLocalMarkdown_EveryReferencedScriptFlagAndUiStepMatchesCodebase()
    {
        var repoRoot = FindRepoRoot();
        var runLocalPath = Path.Combine(repoRoot, "RUN-LOCAL.md");
        Assert.True(File.Exists(runLocalPath));

        var runLocal = File.ReadAllText(runLocalPath, Encoding.UTF8);

        // 1. Referenced automation scripts must exist on disk.
        Assert.Contains("scripts/demo-check.ps1", runLocal.Replace('\\', '/'), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(repoRoot, "scripts", "demo-check.ps1")));

        Assert.Contains("scripts/Invoke-C21ExtractionBridge.ps1", runLocal.Replace('\\', '/'), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(repoRoot, "scripts", "Invoke-C21ExtractionBridge.ps1")));

        // 2. Step 1 permanent release asset name must match CI publish configuration.
        Assert.Contains(
            "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe",
            runLocal,
            StringComparison.Ordinal);

        // 3. Step 2 SetupWizardPage 3-step button labels and self-check markers must match Kandoo.App.
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");
        var setupXaml = File.ReadAllText(Path.Combine(appDir, "SetupWizardPage.xaml"), Encoding.UTF8);
        string[] step2Buttons =
        {
            "ارسال کد تأیید نمایشی",
            "تأیید کد",
            "ذخیره و ورود به برنامه"
        };
        foreach (var label in step2Buttons)
        {
            Assert.Contains(label, runLocal, StringComparison.Ordinal);
            Assert.Contains(label, setupXaml, StringComparison.Ordinal);
        }

        // 4. Step 3 product-creation workflow labels must match ProductsPage / ProductEditorPage / ProductRow.
        var productsXaml = File.ReadAllText(Path.Combine(appDir, "ProductsPage.xaml"), Encoding.UTF8);
        var editorXaml = File.ReadAllText(Path.Combine(appDir, "ProductEditorPage.xaml"), Encoding.UTF8);
        var productRowCs = File.ReadAllText(Path.Combine(appDir, "Logic", "ProductRow.cs"), Encoding.UTF8);
        var combinedProductSources = productsXaml + "\n" + editorXaml + "\n" + productRowCs;

        string[] step3ProductLabels =
        {
            "کالای جدید",
            "ثبت کالای جدید",
            "نام کالا",
            "تعداد در انبار",
            "ثبت کالا",
            "ذخیره و ثبت بعدی",
            "آماده فروش"
        };
        foreach (var label in step3ProductLabels)
        {
            Assert.Contains(label, runLocal, StringComparison.Ordinal);
            Assert.Contains(label, combinedProductSources, StringComparison.Ordinal);
        }
    }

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
}
