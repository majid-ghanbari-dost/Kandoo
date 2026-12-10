namespace Kandoo.App;

/// <summary>Demo and already-issued review rows must never trigger Hub mutations.</summary>
public static class ReviewActionPolicy
{
    public static bool CanMutate(bool isDemo, HubConnectionSettings? settings, ReviewQueueRow? selected) =>
        !isDemo && settings is not null && selected is not null && selected.QueueStatus == "REVIEW";
}
