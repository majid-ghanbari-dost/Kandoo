using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class ReviewActionPolicyTests
{
    [Fact]
    public void OnlyRealPendingReviewWithHubSettingsAllowsMutations()
    {
        // Fictional rows and credentials: no request is sent.
        var settings = new HubConnectionSettings("https://hub.invalid", Guid.NewGuid(), "fictional-token");
        var pending = new ReviewQueueRow("synthetic-review", "DEMO-1", "", "REVIEW", 0);
        Assert.True(ReviewActionPolicy.CanMutate(false, settings, pending));
        Assert.False(ReviewActionPolicy.CanMutate(true, settings, pending));
        Assert.False(ReviewActionPolicy.CanMutate(false, null, pending));
        Assert.False(ReviewActionPolicy.CanMutate(false, settings, null));
        Assert.False(ReviewActionPolicy.CanMutate(false, settings, pending with { QueueStatus = "ISSUED" }));
    }
}
