namespace Kandoo.App;

/// <summary>Implemented by forms that must confirm before discarding edits.</summary>
public interface IConfirmNavigationAway
{
    Task<bool> ConfirmNavigationAwayAsync();
}
