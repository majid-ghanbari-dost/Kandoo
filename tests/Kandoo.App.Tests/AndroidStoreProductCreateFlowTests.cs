using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class AndroidStoreProductCreateFlowTests
{
    private static readonly HubConnectionSettings TestSettings = new(
        "https://127.0.0.1:8443",
        Guid.Parse("33333333-4444-5555-6666-777777777777"),
        "tok_android_product_create_test");

    private const string DuplicateResponse = """
        {
          "code": "NEAR_DUPLICATE_WARNING",
          "message": "کالای مشابه در فهرست فروشگاه وجود دارد.",
          "candidate_product_id": "prod-existing-77"
        }
        """;

    private const string CreatedResponse = """
        {
          "status": "CREATED",
          "product": {
            "product_id": "prod-new-88",
            "name": "بادکنک کرومی",
            "product_tag_number": 1088,
            "version": 1
          },
          "stock_millis": 5000
        }
        """;

    [Fact]
    public async Task SubmitAsync_ConfirmsDuplicateAndRetriesWithCandidateAcknowledgement()
    {
        var callCount = 0;
        string? retryBody = null;
        var handler = new StubHandler(async request =>
        {
            callCount++;
            if (callCount == 1)
            {
                return JsonResponse(HttpStatusCode.Conflict, DuplicateResponse);
            }

            retryBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse(HttpStatusCode.Created, CreatedResponse);
        });
        var source = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);
        var confirmationCount = 0;

        var outcome = await AndroidStoreProductCreateFlow.SubmitAsync(
            CreateRequest(),
            request => source.CreateProductDetailedAsync(request),
            warning =>
            {
                confirmationCount++;
                Assert.Equal("prod-existing-77", warning.CandidateProductId);
                return Task.FromResult(true);
            });

        Assert.Equal(1, confirmationCount);
        Assert.Equal(2, callCount);
        Assert.Null(outcome.DeclinedWarning);
        Assert.Equal("prod-new-88", outcome.Created?.ProductId);
        using var retry = JsonDocument.Parse(retryBody!);
        Assert.Equal("prod-existing-77", retry.RootElement.GetProperty("acknowledged_candidate_id").GetString());
        Assert.Equal(1090, retry.RootElement.GetProperty("product_tag_number").GetInt64());
        Assert.Equal("op-create-android-1", retry.RootElement.GetProperty("operation_id").GetString());
    }

    [Fact]
    public async Task SubmitAsync_DeclinedDuplicateLeavesFormUnsubmitted()
    {
        var callCount = 0;
        var handler = new StubHandler(_ =>
        {
            callCount++;
            return Task.FromResult(JsonResponse(HttpStatusCode.Conflict, DuplicateResponse));
        });
        var source = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);

        var outcome = await AndroidStoreProductCreateFlow.SubmitAsync(
            CreateRequest(),
            request => source.CreateProductDetailedAsync(request),
            _ => Task.FromResult(false));

        Assert.Equal(1, callCount);
        Assert.Null(outcome.Created);
        Assert.NotNull(outcome.DeclinedWarning);
        Assert.Equal("prod-existing-77", outcome.DeclinedWarning.CandidateProductId);
    }

    [Fact]
    public async Task SubmitAsync_QueuesAcknowledgedRequestWhenConfirmedRetryIsTemporarilyUnavailable()
    {
        var callCount = 0;
        var handler = new StubHandler(_ =>
        {
            callCount++;
            return Task.FromResult(callCount == 1
                ? JsonResponse(HttpStatusCode.Conflict, DuplicateResponse)
                : JsonResponse(HttpStatusCode.ServiceUnavailable, "{\"code\":\"TEMPORARILY_UNAVAILABLE\"}"));
        });
        var source = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);

        var failure = await Assert.ThrowsAsync<AndroidStoreProductCreateRetryException>(
            () => AndroidStoreProductCreateFlow.SubmitAsync(
                CreateRequest(),
                request => source.CreateProductDetailedAsync(request),
                _ => Task.FromResult(true)));

        Assert.Equal(2, callCount);
        Assert.Equal("prod-existing-77", failure.RequestToQueue.AcknowledgedCandidateId);
        Assert.Equal("op-create-android-1", failure.RequestToQueue.OperationId);
    }

    private static ProductEditorCreateRequest CreateRequest() => new(
        Name: "بادکنک کرومی",
        UnitPriceRials: 260_000,
        InitialStockMillis: 5_000,
        ProductTagNumber: 1090,
        OperationId: "op-create-android-1");

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request);
    }
}
