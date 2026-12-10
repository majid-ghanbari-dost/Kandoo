using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// C-AND-STORE review-flow wire coverage. These emulator-free tests verify the
/// real Android review tab's Hub data source, not the explicitly synthetic demo
/// queue and not a runtime/device acceptance claim.
/// </summary>
public sealed class AndroidStoreReviewQueueWireTests
{
    [Fact]
    public async Task PairedReviewQueueReadsOnlyItsStoreAndUsesTheBearerSession()
    {
        var storeId = Guid.NewGuid();
        HttpMethod? observedMethod = null;
        string? observedPath = null;
        AuthenticationHeaderValue? observedAuthorization = null;
        var handler = new CallbackHandler(request =>
        {
            observedMethod = request.Method;
            observedPath = request.RequestUri!.AbsolutePath;
            observedAuthorization = request.Headers.Authorization;
            return Json(HttpStatusCode.OK, """
                {
                  "status":"OK",
                  "items":[{
                    "review_id":"review-synthetic-01",
                    "queue_status":"REVIEW",
                    "source":{
                      "invoice_id":"synthetic-invoice-01",
                      "header":{"invoice_number":"SYN-001","captured_at":"2026-02-03T04:05:06Z"},
                      "summary":{"payable":125000}
                    }
                  }]
                }
                """);
        });
        using var client = new HttpClient(handler);
        var source = new HubReviewQueueDataSource(
            client,
            new HubConnectionSettings("http://store-hub.test:5077/", storeId, "synthetic-session-token"));

        var rows = await source.LoadAsync(CancellationToken.None);

        Assert.Equal(HttpMethod.Get, observedMethod);
        Assert.Equal($"/v1/stores/{storeId:D}/reviews", observedPath);
        Assert.Equal("Bearer", observedAuthorization?.Scheme);
        Assert.Equal("synthetic-session-token", observedAuthorization?.Parameter);
        var row = Assert.Single(rows);
        Assert.Equal("review-synthetic-01", row.ReviewId);
        Assert.Equal("SYN-001", row.InvoiceNumber);
        Assert.Equal("REVIEW", row.QueueStatus);
        Assert.Equal(125_000L, row.AmountRials);
    }

    [Fact]
    public async Task ReviewQueueForwardsCancellationToTheHubRequest()
    {
        using var started = new ManualResetEventSlim();
        using var client = new HttpClient(new CallbackHandler((_, cancellationToken) =>
        {
            started.Set();
            return WaitForCancellationAsync(cancellationToken);
        }));
        var source = new HubReviewQueueDataSource(
            client,
            new HubConnectionSettings("http://store-hub.test:5077", Guid.NewGuid(), "synthetic-session-token"));
        using var cancellation = new CancellationTokenSource();

        var pending = source.LoadAsync(cancellation.Token);
        Assert.True(started.Wait(TimeSpan.FromSeconds(3)), "The request should reach the test transport.");
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task ReviewQueueRejectsHubErrorsWithoutTreatingThemAsAnEmptyQueue()
    {
        using var client = new HttpClient(new CallbackHandler(_ =>
            Json(HttpStatusCode.ServiceUnavailable, "{\"error\":\"synthetic transient outage\"}")));
        var source = new HubReviewQueueDataSource(
            client,
            new HubConnectionSettings("http://store-hub.test:5077", Guid.NewGuid(), "synthetic-session-token"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.LoadAsync(CancellationToken.None));

        Assert.Contains("HTTP 503", error.Message, StringComparison.Ordinal);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private static async Task<HttpResponseMessage> WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Unreachable after cancellation.");
    }

    private sealed class CallbackHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _callback;

        public CallbackHandler(Func<HttpRequestMessage, HttpResponseMessage> callback)
            : this((request, _) => Task.FromResult(callback(request)))
        {
        }

        public CallbackHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
        {
            _callback = callback;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => _callback(request, cancellationToken);
    }
}
