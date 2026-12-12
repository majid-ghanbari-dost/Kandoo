using System.Reflection;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Keeps the M-026 contrast gate itself from silently disappearing or being skipped.
/// The full forbidden-color scan remains in <see cref="M026ThemeTextContrastTests"/>;
/// that test is intentionally the single source of truth for the pattern set.
/// </summary>
public sealed class M026ThemeGateIntegrityTests
{
    [Fact]
    public void CodeBehindContrastGate_IsCompiled_AndNotSkipped()
    {
        // The type/name references make deletion or renaming a compile-time failure.
        var test = typeof(M026ThemeTextContrastTests).GetMethod(
            nameof(M026ThemeTextContrastTests.No_Code_Behind_Uses_Light_Only_Text_Or_Surface_Colors));
        Assert.NotNull(test);

        var fact = test!.GetCustomAttribute<FactAttribute>();
        Assert.NotNull(fact);
        Assert.Null(fact!.Skip);
    }
}
