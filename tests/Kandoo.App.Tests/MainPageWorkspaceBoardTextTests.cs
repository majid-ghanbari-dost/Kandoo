using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Store workspace (MainPage) board-text fidelity gate, per the PO executive order
/// (2026-12-01 §4): the store main page is the Review.dc.html workspace — ink rail on the
/// right (RTL), «فاکتورهای منتظر تأیید» title, pending-review queue, contextual actions.
/// Only texts present on BOTH the board and the screen are gated; copy unique to the approved
/// board is expected to exist verbatim (Persian shaping must survive packaging).
/// Comparison normalizes ZWNJ + ی/ي, ک/ك variants and whitespace (same rule as C92/C97).
/// </summary>
public sealed class MainPageWorkspaceBoardTextTests
{
    [Fact]
    public void ReviewBoard_Texts_Are_Verbatim_In_StoreWorkspace()
    {
        var required = new[]
        {
            "فاکتورهای منتظر تأیید",
            "کندو در این فاکتورها مطمئن نبود. بررسی کنید و بفرستید.",
            "نیازمند بازبینی",
            "پیامک ارسال شد",
            "دلیل:",
            "مشتری:",
            "تأیید و ارسال پیامک",
            "ارسال دوباره",
            "صف بازبینی",
            "فاکتورها",
            "کالاها",
            "تنظیمات",
            "کندو",
        };
        AssertBoardTexts(
            "docs/design/Review.dc.html",
            new[]
            {
                "src/Kandoo.App/MainPage.xaml",
                "src/Kandoo.App/MainPage.xaml.cs",
                "src/Kandoo.App/StoreSidebarHelper.cs",
                "src/Kandoo.App/Logic/ReviewQueueModels.cs",
                "src/Kandoo.App/Logic/FakeReviewQueueDataSource.cs"
            },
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
                $"Store workspace: required text «{text}» not found in [{string.Join(", ", files)}] (board {board})");
            Assert.True(
                boardText.Contains(Normalize(text), StringComparison.Ordinal),
                $"Store workspace: required text «{text}» is not in its own board file — fix this test table.");
        }
    }

    private static string Normalize(string text)
    {
        // ZWNJ (‌) removal, Arabic ی/ي and ک/ك unification, whitespace collapse.
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '‌':
                    continue;
                case 'ي': builder.Append('ی'); break;
                case 'ك': builder.Append('ک'); break;
                default:
                    if (char.IsWhiteSpace(ch))
                    {
                        if (builder.Length > 0 && builder[builder.Length - 1] != ' ')
                        {
                            builder.Append(' ');
                        }
                    }
                    else
                    {
                        builder.Append(ch);
                    }
                    break;
            }
        }

        return builder.ToString();
    }
}
