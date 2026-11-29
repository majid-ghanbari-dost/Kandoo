using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// ANY AGENT test hardening + UI-fidelity textual pass (Q-C96-02, companion to the screenshot
/// blocker Q-C96-01): board-text fidelity gates for the Setup wizard (C-WIN-A board) and the
/// role-selection screen (this lane's role-switch surface, Role-Select-v2). Only texts present
/// on BOTH sides are gated — the current gaps are documented in docs/questions/Q-C96-02.md and
/// must not be frozen by tests until the screens implement the board wording. Comparison
/// normalizes ZWNJ and the ی/ي, ک/ك letter variants plus whitespace (same as the C97/C92 gates).
/// </summary>
public sealed class SetupAndRoleSelectBoardTextTests
{
    /// <summary>Role-Select-v2: this lane's role switch — all structural board copy is in place.</summary>
    [Fact]
    public void RoleSelectV2_Board_Texts_Are_Verbatim_In_Screen()
    {
        var required = new[]
        {
            "انتخاب نقش",
            "به کندو خوش آمدید",
            "نقش خود را انتخاب کنید",
            "فروشگاه",
            "فاکتور، کالا و مشتری‌های فروشگاه خودم",
            "مشتری",
            "فاکتورهای خریدم را یک‌جا ببینم",
            "هر دو",
            "هم فروشگاه دارم، هم مشتری هستم",
            "هر وقت بخواهید می‌توانید از بخش «نقش‌ها» عوض کنید.",
        };
        AssertBoardTexts(
            "docs/design/Role-Select-v2.dc.html",
            new[] { "src/Kandoo.App/RoleSelectionPage.xaml", "src/Kandoo.App/RoleSelectionPage.xaml.cs" },
            required);
    }

    /// <summary>
    /// Setup wizard: gate the board copy that the screen now implements verbatim. The phone-label
    /// parenthetical «شماره‌ی موبایل مدیر (کد تأیید پیامک می‌شود)» is deliberately NOT gated — the
    /// demo build never sends an SMS (the code is shown on screen), so the screen carries the
    /// honest wording instead (UI-QUALITY-SPEC §3). See Q-C96-02.md.
    /// </summary>
    [Fact]
    public void Setup_Board_Texts_Are_Verbatim_In_Screen()
    {
        var required = new[]
        {
            "راه‌اندازی",
            "اطلاعات فروشگاه",
            "پشتیبان‌گیری",
            "نام فروشگاه",
            "نام مدیر",
            "ارسال کد تأیید",
            "به کندو خوش آمدید",
            "راه‌اندازی فروشگاه در سه قدم",
            "تأیید شماره‌ی مدیر",
            "اولین کاربر، مدیر فروشگاه می‌شود و بعداً می‌تواند فروشنده و اپراتور اضافه کند.",
        };
        AssertBoardTexts(
            "docs/design/Setup.dc.html",
            new[] { "src/Kandoo.App/SetupWizardPage.xaml", "src/Kandoo.App/SetupWizardPage.xaml.cs" },
            required);
    }

    private static void AssertBoardTexts(string board, string[] files, string[] required)
    {
        var boardText = Normalize(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(board)));
        var haystack = Normalize(string.Join(
            "\n",
            files.Select(f => File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(f)))));

        foreach (var text in required)
        {
            Assert.True(
                haystack.Contains(Normalize(text), StringComparison.Ordinal),
                $"Screen board text «{text}» not found in [{string.Join(", ", files)}] (board {board})");
            Assert.True(
                boardText.Contains(Normalize(text), StringComparison.Ordinal),
                $"Required text «{text}» is not in its own board file — fix this test table.");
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
