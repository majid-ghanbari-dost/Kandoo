namespace Kandoo.App.Logic;

/// <summary>
/// M-031 §2 — "unsaved changes" is decided by comparing the form's field snapshot taken when the
/// page was filled with the snapshot taken when the operator tries to leave. Kept free of MAUI
/// types so the rule is unit-testable without a UI host.
/// </summary>
public static class FormDirtyState
{
    /// <summary>
    /// True when any field differs from the baseline. Values are compared trimmed and
    /// ordinal — a trailing space typed by accident is not an unsaved change, while a real
    /// edit (or a field count mismatch from a dynamic field row) always is.
    /// </summary>
    public static bool HasChanges(IReadOnlyList<string?>? baseline, IReadOnlyList<string?>? current)
    {
        if (baseline is null || current is null)
        {
            return baseline is not null || current is not null;
        }

        if (baseline.Count != current.Count)
        {
            return true;
        }

        for (int i = 0; i < baseline.Count; i++)
        {
            var left = baseline[i]?.Trim() ?? string.Empty;
            var right = current[i]?.Trim() ?? string.Empty;
            if (!string.Equals(left, right, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
