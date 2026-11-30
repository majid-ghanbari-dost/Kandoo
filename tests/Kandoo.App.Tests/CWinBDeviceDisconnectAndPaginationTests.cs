using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBDeviceDisconnectAndPaginationTests
{
    private static readonly Guid TestStoreId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid TestDeviceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private static HubConnectionSettings CreateSettings() => new(
        BaseUrl: "https://127.0.0.1:8443",
        StoreId: TestStoreId,
        SessionToken: "owner-session-token");

    [Fact]
    public async Task HubDeviceAdministrationDataSource_DisconnectAsync_PostsToDisconnectRouteAndParsesLocksReleased()
    {
        HttpMethod? capturedMethod = null;
        string? capturedPath = null;
        string? capturedBody = null;

        using var handler = new DelegateHttpMessageHandler(async request =>
        {
            capturedMethod = request.Method;
            capturedPath = request.RequestUri?.AbsolutePath;
            capturedBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync();
            return JsonResponse(HttpStatusCode.OK, """{"status":"DISCONNECTED","locks_released":3}""");
        });
        using var client = new HttpClient(handler);
        var source = new HubDeviceAdministrationDataSource(client, CreateSettings());

        var outcome = await source.DisconnectAsync(TestDeviceId);

        Assert.Equal(HttpMethod.Post, capturedMethod);
        Assert.Equal($"/v1/stores/{TestStoreId:D}/devices/{TestDeviceId:D}/disconnect", capturedPath);
        Assert.Equal("{}", capturedBody);
        Assert.Equal("DISCONNECTED", outcome.Status);
        Assert.Equal(3, outcome.LocksReleased);
    }

    [Fact]
    public async Task HubDeviceAdministrationDataSource_DisconnectAsync_RejectsEmptyGuidAndUnexpectedStatus()
    {
        using var handler = new DelegateHttpMessageHandler(_ =>
            Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"status":"UNEXPECTED"}""")));
        using var client = new HttpClient(handler);
        var source = new HubDeviceAdministrationDataSource(client, CreateSettings());

        await Assert.ThrowsAsync<ArgumentException>(() => source.DisconnectAsync(Guid.Empty));
        await Assert.ThrowsAsync<JsonException>(() => source.DisconnectAsync(TestDeviceId));
    }

    [Fact]
    public async Task HubCustomersDataSource_LoadCustomersAsync_FollowsNextCursorAndGuardsAgainstCursorCycles()
    {
        var requestedUrls = new List<string>();
        using var handler = new DelegateHttpMessageHandler(request =>
        {
            var raw = request.RequestUri!.PathAndQuery;
            requestedUrls.Add(raw);

            if (!raw.Contains("cursor=", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                    {
                      "items": [
                        { "customer_id": "c-1", "name": "مریم رضایی", "phone": "09121112233", "total_purchases_rials": 1200000 }
                      ],
                      "next_cursor": "cur-page-2"
                    }
                    """));
            }

            if (raw.Contains("cursor=cur-page-2", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                    {
                      "items": [
                        { "customer_id": "c-1", "name": "مریم رضایی", "phone": "09121112233", "total_purchases_rials": 1200000 },
                        { "customer_id": "c-2", "name": "علی محمدی", "phone": "09351112233", "total_purchases_rials": 800000 }
                      ],
                      "next_cursor": "cur-page-2"
                    }
                    """));
            }

            throw new InvalidOperationException($"Unexpected URL: {raw}");
        });

        using var client = new HttpClient(handler);
        var source = new HubCustomersDataSource(client, CreateSettings());

        var rows = await source.LoadCustomersAsync();

        Assert.Equal(2, requestedUrls.Count);
        Assert.Equal(2, rows.Count);
        Assert.Equal("c-1", rows[0].CustomerId);
        Assert.Equal("c-2", rows[1].CustomerId);
    }

    [Fact]
    public async Task HubCustomersDataSource_LoadDirectoryAsync_AggregatesAcrossInvoicePagesAndDeduplicatesCanonicalPhonesWithoutCollidingMaskedPhones()
    {
        var requestedUrls = new List<string>();
        using var handler = new DelegateHttpMessageHandler(request =>
        {
            var raw = request.RequestUri!.PathAndQuery;
            requestedUrls.Add(raw);

            if (request.RequestUri.AbsolutePath.EndsWith("/customers", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, """{"code":"NOT_FOUND"}"""));
            }

            if (!raw.Contains("cursor=", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                    {
                      "items": [
                        {
                          "invoice_id": "inv-1",
                          "display_number": 101,
                          "status": "ISSUED",
                          "customer_phone": "+989123456789",
                          "amount_rials": 1000000,
                          "remaining_balance_rials": 200000,
                          "issued_at_utc": "2026-11-20T10:00:00Z"
                        },
                        {
                          "invoice_id": "inv-mask-1",
                          "display_number": 102,
                          "status": "ISSUED",
                          "customer_name": "مشتری الف",
                          "masked_mobile": "0912***0101",
                          "amount_rials": 400000
                        }
                      ],
                      "next_cursor": "inv-cur-2"
                    }
                    """));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                {
                  "items": [
                    {
                      "invoice_id": "inv-2",
                      "display_number": 103,
                      "status": "ISSUED",
                      "customer_name": "زهرا کریمی",
                      "customer_phone": "۰۹۱۲-۳۴۵-۶۷۸۹",
                      "amount_rials": 1500000,
                      "remaining_balance_rials": 300000,
                      "issued_at_utc": "2026-11-18T08:00:00Z"
                    },
                    {
                      "invoice_id": "inv-mask-2",
                      "display_number": 104,
                      "status": "ISSUED",
                      "customer_name": "مشتری ب",
                      "masked_mobile": "0912***0102",
                      "amount_rials": 600000
                    }
                  ]
                }
                """));
        });

        using var client = new HttpClient(handler);
        var source = new HubCustomersDataSource(client, CreateSettings());

        var result = await source.LoadDirectoryAsync();

        Assert.Equal(CustomerDataOrigin.HubInvoicesProjection, result.Origin);
        Assert.Equal(3, requestedUrls.Count);
        Assert.Equal(3, result.Customers.Count);

        var zahra = Assert.Single(result.Customers, c => c.Name == "زهرا کریمی");
        Assert.Equal(2_500_000, zahra.TotalPurchasesRials);
        Assert.Equal(500_000, zahra.OutstandingRials);
        Assert.Equal(2, zahra.Invoices.Count);

        Assert.Single(result.Customers, c => c.Phone == "0912***0101");
        Assert.Single(result.Customers, c => c.Phone == "0912***0102");
    }

    [Fact]
    public async Task HubAccountingDataSource_TryLoadTopSellingProductsAsync_AggregatesAcrossCursorPagesAndSkipsCancelledInvoices()
    {
        using var handler = new DelegateHttpMessageHandler(request =>
        {
            var raw = request.RequestUri!.PathAndQuery;
            if (!raw.Contains("cursor=", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                    {
                      "items": [
                        {
                          "invoice_id": "inv-a",
                          "status": "ISSUED",
                          "line_items": [
                            { "name": "شیر کم‌چرب", "quantity_millis": 2000, "line_total_rials": 600000 }
                          ]
                        },
                        {
                          "invoice_id": "inv-cancelled",
                          "status": "CANCELLED",
                          "line_items": [
                            { "name": "شیر کم‌چرب", "quantity_millis": 9000, "line_total_rials": 9900000 }
                          ]
                        }
                      ],
                      "next_cursor": "acct-page-2"
                    }
                    """));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                {
                  "items": [
                    {
                      "invoice_id": "inv-b",
                      "status": "ISSUED",
                      "line_items": [
                        { "name": "شیر کم‌چرب", "quantity_millis": 3000, "line_total_rials": 900000 },
                        { "name": "پنیر سفید", "quantity_millis": 1000, "line_total_rials": 750000 }
                      ]
                    }
                  ]
                }
                """));
        });

        using var client = new HttpClient(handler);
        var source = new HubAccountingDataSource(client, CreateSettings());

        var top = await source.TryLoadTopSellingProductsAsync();

        Assert.Equal(2, top.Count);
        Assert.Equal("شیر کم‌چرب", top[0].ProductName);
        Assert.Equal(5_000, top[0].QuantityMillis);
        Assert.Equal(1_500_000, top[0].AmountRials);
        Assert.Equal("پنیر سفید", top[1].ProductName);
    }

    [Fact]
    public void UiColorContrast_LightAndDarkPalettes_MeetWcagThresholdsAndBrandLogoResolves()
    {
        Assert.InRange(UiColorContrast.ComputeContrastRatio("#FFFFFF", "#000000"), 20.99, 21.01);
        Assert.Equal("کالاها — فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle("کالاها"));
        Assert.Equal("کالاها — فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle("کالاها — فاکتور دیجیتال کندو"));
        Assert.Equal("فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle(" "));

        foreach (var palette in new[] { UiThemePalette.Light, UiThemePalette.Dark })
        {
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.WaxSurfaceHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.ReadonlyInputBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.WaxSurfaceHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.TableHeaderBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.SecondaryMutedTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.SecondaryMutedTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.HoneyTextHex, palette.HoneyHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenBadgeTextHex, palette.GreenBadgeHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewBadgeTextHex, palette.ReviewBadgeHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenInlineTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenInlineTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewInlineTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewInlineTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.TitleBarForegroundHex, palette.TitleBarBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.CheckBoxTintHex, palette.CardBackgroundHex) >= 3.0);
        }

        // Honey #F2A900 on white fails 3:1 (1.97:1) — pin this so CheckBox never regresses to Honey on white.
        Assert.True(UiColorContrast.ComputeContrastRatio("#F2A900", "#FFFFFF") < 3.0);

        var repoFile = P31VectorReplayTests.FindRepositoryFile("assets/brand/kandoo-logo-128.png");
        var resolved = UiColorContrast.TryResolveBrandLogoPath(Path.GetDirectoryName(repoFile));
        Assert.NotNull(resolved);
        Assert.True(File.Exists(resolved));
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class DelegateHttpMessageHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request);
    }
}
