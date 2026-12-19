using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class HubChildDrainSourceTests
{
    [Fact]
    public void RedirectedHubPipesAreBothAsynchronouslyDrained()
    {
        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/HubSupervisor.cs"));
        var begin = source.IndexOf("public sealed class SystemHubProcessLauncher", StringComparison.Ordinal);
        var end = source.IndexOf("public sealed class HttpHubHealthProbe", begin, StringComparison.Ordinal);
        Assert.True(begin >= 0 && end > begin);
        var launcher = source[begin..end];
        Assert.Contains("CreateNoWindow = true", launcher, StringComparison.Ordinal);
        foreach (var (property, handler, drain) in new[]
        {
            ("RedirectStandardOutput", "OutputDataReceived", "BeginOutputReadLine"),
            ("RedirectStandardError", "ErrorDataReceived", "BeginErrorReadLine")
        })
        {
            Assert.Single(Regex.Matches(launcher, $@"{property}\s*=\s*true\b"));
            Assert.Contains("process." + handler + " +=", launcher, StringComparison.Ordinal);
            Assert.Contains("process." + drain + "();", launcher, StringComparison.Ordinal);
            Assert.True(launcher.IndexOf("process." + handler + " +=", StringComparison.Ordinal) <
                        launcher.IndexOf("process." + drain + "();", StringComparison.Ordinal));
        }
        Assert.Contains("BoundedChannelFullMode.DropOldest", launcher, StringComparison.Ordinal);
        Assert.Contains("while (tail.Count > 200)", launcher, StringComparison.Ordinal);
        Assert.Contains("hub-child-stderr-", launcher, StringComparison.Ordinal);
        Assert.DoesNotContain("WaitForExit()", launcher, StringComparison.Ordinal);
    }
}
