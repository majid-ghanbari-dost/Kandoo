using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

// Synthetic identities, outbox and backup preferences; no actual SMS or backup.
public sealed class SetupThreeStepServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kandoo-setup-three-" + Guid.NewGuid());

    [Fact]
    public void ValidatesVerifiesResendsAndSavesBeforeCompletion()
    {
        var backup = Path.Combine(_root, "backup");
        Assert.Throws<ArgumentException>(() => SetupConfiguration.Create("", "Fictional Manager", "09123456789", backup, "daily"));
        Assert.Throws<ArgumentException>(() => SetupConfiguration.Create("Fictional Shop", "Fictional Manager", "invalid", backup, "daily"));
        var verification = new SetupDemoVerification(Path.Combine(_root, "outbox"));
        verification.Send("09123456789");
        var first = Assert.IsType<string>(verification.CurrentDemoCode);
        Assert.Equal(6, first.Length);
        Assert.Contains(first, File.ReadAllText(Path.Combine(_root, "outbox", "demo-sms.log")));
        Assert.False(verification.Verify(first == "000000" ? "111111" : "000000"));
        verification.Send("09123456789");
        var second = Assert.IsType<string>(verification.CurrentDemoCode);
        Assert.Contains(second, File.ReadAllLines(Path.Combine(_root, "outbox", "demo-sms.log"))[^1]);
        Assert.True(verification.Verify(second));
        Assert.False(verification.Verify(second));

        var configuration = SetupConfiguration.Create("Fictional Shop", "Fictional Manager", "09123456789", backup, "weekly");
        var store = new SetupConfigurationStore(Path.Combine(_root, "app"));
        var completion = new SetupCompletionState();
        Assert.Throws<IOException>(() => completion.Save(() => throw new IOException("synthetic failure")));
        Assert.False(completion.IsSaved);
        completion.Save(() => store.Save(configuration));
        Assert.True(completion.IsSaved);
        Assert.Equal(configuration, store.Load());
        Assert.Throws<InvalidOperationException>(() => completion.Save(() => throw new Exception("must not execute")));
        Assert.False(Directory.Exists(backup));
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
