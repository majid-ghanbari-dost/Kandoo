using System.Globalization;
using System.Xml.Linq;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

// Synthetic identities and temporary directories only; no real SMS or backup.
// Ported onto the post-#100 rebuilt wizard's SetupDemoVerification API (Send returns
// void; the on-screen code is read from CurrentDemoCode), per the LIVE-HANDOFF round-8
// C-WIN-A order to carry M-015 behavior-only onto the rebuilt wizard.
public sealed class SetupWizardM015Tests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kandoo-m015-" + Guid.NewGuid());

    [Fact]
    public void ThreeStepServicesValidateShowVerifyResendAndSavePreferences()
    {
        var backupPath = Path.Combine(_root, "backup");
        Assert.Throws<ArgumentException>(() => SetupConfiguration.Create("", "Fictional Manager", "09123456789", backupPath, "daily"));
        Assert.False(CustomerPhone.TryNormalize("not-a-phone", out _));
        Assert.True(CustomerPhone.TryNormalize("۰۹۱۲۳۴۵۶۷۸۹", out _));

        var verification = new SetupDemoVerification(Path.Combine(_root, "outbox"));
        verification.Send("09123456789");
        var firstCode = verification.CurrentDemoCode;
        Assert.Equal(6, firstCode!.Length);
        Assert.Contains(firstCode, File.ReadAllText(Path.Combine(_root, "outbox", "demo-sms.log")));
        Assert.False(verification.Verify(firstCode == "000000" ? "111111" : "000000"));
        verification.Send("09123456789");
        var resentCode = verification.CurrentDemoCode;
        Assert.Contains(resentCode!, File.ReadAllLines(Path.Combine(_root, "outbox", "demo-sms.log"))[^1]);
        Assert.True(verification.Verify(resentCode!));
        Assert.False(verification.Verify(resentCode!));

        var store = new SetupConfigurationStore(Path.Combine(_root, "app"));
        var config = SetupConfiguration.Create("Fictional Shop", "Fictional Manager", "09123456789", backupPath, "weekly");
        store.Save(config);
        Assert.Equal(config, store.Load());
        Assert.False(Directory.Exists(backupPath)); // a saved preference is not an active backup.
    }

    [Fact]
    public void SetupTextAndButtonTokenPairsMeetBodyContrast()
    {
        var path = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml");
        var doc = XDocument.Load(path);
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        string Token(string name) => doc.Root!.Elements().Single(e => (string?)e.Attribute(x + "Key") == name).Value;
        foreach (var pair in new[] { ("Ink", "Wax"), ("Ink", "Cream"), ("Ink", "Honey"), ("Cream", "Green"), ("Review", "Wax") })
        {
            var ratio = Contrast(Token(pair.Item1), Token(pair.Item2));
            Assert.True(ratio >= 4.5, $"{pair.Item1} on {pair.Item2} = {ratio:F2}:1");
        }
    }

    private static double Contrast(string first, string second)
    {
        static double Luminance(string hex)
        {
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            var text = hex.TrimStart('#');
            double C(int index) => Linear(int.Parse(text.Substring(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d);
            return 0.2126 * C(0) + 0.7152 * C(2) + 0.0722 * C(4);
        }
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
}
