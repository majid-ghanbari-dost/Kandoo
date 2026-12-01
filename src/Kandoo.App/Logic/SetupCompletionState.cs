namespace Kandoo.App;

/// <summary>Only a successful save unlocks the separate enter-app action.</summary>
public sealed class SetupCompletionState
{
    public bool IsSaved { get; private set; }

    public void Save(Action persist)
    {
        ArgumentNullException.ThrowIfNull(persist);
        if (IsSaved) throw new InvalidOperationException("Setup has already been saved.");
        persist();
        IsSaved = true;
    }
}
