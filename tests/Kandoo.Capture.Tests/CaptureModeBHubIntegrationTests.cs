using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Kandoo.Core;
using Kandoo.Hub;
using Xunit;

namespace Kandoo.Capture.Tests;

public sealed class CaptureModeBHubIntegrationTests
{
    private static readonly Guid TestStoreId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid TestDeviceId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid TestOwnerId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 8, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task CaptureToReviewPipeline_Golden29_Flows_Into_ModeBReviewService_And_Issues_After_Confirmation()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "kandoo-capture-hub-e2e", Guid.NewGuid().ToString("N"));
        try
        {
            var escPosSpl = new byte[] { 0x1D, 0x76, 0x30, 0, 1, 0, 2, 0, 0x80, 0x01 };
            var built = CaptureFolderBuilder.Build(new CaptureFolderBuildRequest(
                tempDir,
                "job_029",
                "e30-golden-job-29",
                escPosSpl,
                CapturedAt: T0));
            Assert.True(built.Inspection.IsValid);

            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "extract-capture-folder-29.json");
            using var goldenDoc = JsonDocument.Parse(await File.ReadAllTextAsync(fixturePath, Encoding.UTF8));

            var clock = new FixedClock(T0);
            using var hubStore = new SqliteHubStore("Data Source=:memory:;Pooling=False", clock: clock);
            var operatorSession = hubStore.IssueOwnerSession(
                TestStoreId, TestDeviceId, TestOwnerId, "capture-hub-session", T0, T0.AddHours(2));
            var reviewService = new ModeBReviewService(
                hubStore,
                new HubOperationService(hubStore, hubStore, clock, new HubReplicationOptions()),
                clock);

            CaptureReviewPackage? capturedPkg = null;
            var pipeline = new CaptureToReviewPipeline(
                new StubExtractor(new CaptureExtractionRunResult(
                    CaptureExtractionDisposition.Review,
                    "EXTRACTION_REVIEW",
                    10,
                    goldenDoc.RootElement.Clone())),
                (pkg, _) =>
                {
                    capturedPkg = pkg;
                    var acceptResult = reviewService.Accept(TestStoreId, pkg.CanonicalInvoiceJson);
                    Assert.Equal("REVIEW", acceptResult.Status);
                    return Task.CompletedTask;
                });

            await pipeline.ProcessCaptureFolderAsync(
                built.FolderPath,
                new CaptureProducerContext(TestStoreId, TestDeviceId),
                now: T0);

            Assert.NotNull(capturedPkg);
            var reviewId = capturedPkg!.ReviewId;
            Assert.Equal(0, hubStore.LoadOperationLog().Count(TestStoreId));

            // Fail-closed: premature issue refuses with unresolved attention cells
            Assert.Equal("UNRESOLVED_ATTENTION_CELLS", reviewService.Issue(reviewId, operatorSession.Session).Status);
            Assert.Equal(0, hubStore.LoadOperationLog().Count(TestStoreId));

            // Operator confirms all flagged fields from golden 29
            var derivedPrices = new[] { 1_450_000L, 4_870_000L, 570_000L, 570_000L };
            for (var i = 0; i < 4; i++)
            {
                Assert.Equal(
                    "REVIEW",
                    reviewService.Correct(
                        reviewId,
                        $"line_items/{i}/product_name",
                        JsonSerializer.SerializeToElement($"کالای چاپ {i + 1}"),
                        "operator-capture").Status);
                Assert.Equal(
                    "REVIEW",
                    reviewService.Correct(
                        reviewId,
                        $"line_items/{i}/unit_price",
                        JsonSerializer.SerializeToElement(derivedPrices[i]),
                        "operator-capture").Status);
            }

            Assert.Equal(
                "REVIEW",
                reviewService.Correct(
                    reviewId,
                    "summary/payable",
                    JsonSerializer.SerializeToElement(7_460_000L),
                    "operator-capture").Status);
            Assert.Equal(
                "REVIEW",
                reviewService.SetCustomerPhone(reviewId, "+989123450029", "operator-capture").Status);

            Assert.Empty(reviewService.ListAttention(reviewId));

            var issued = reviewService.Issue(reviewId, operatorSession.Session);
            Assert.Equal("ISSUED", issued.Status);
            Assert.Equal(1L, issued.DisplayNumber);
            var native = hubStore.GetInvoice(TestStoreId, issued.InvoiceId!.Value);
            Assert.NotNull(native);
            Assert.Equal(InvoiceStatus.Issued, native!.Status);
            Assert.Equal(4, native.Items.Count);
            Assert.Equal(7_460_000L, native.Items.Sum(static item => item.LineTotalRials));

            var replay = reviewService.Issue(reviewId, operatorSession.Session);
            Assert.True(replay.IdempotentReplay);
            Assert.Equal(issued.InvoiceId, replay.InvoiceId);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void XpsTextExtractor_Prohibits_Dtd_Declarations_On_Untrusted_Spool_Xml()
    {
        byte[] xpsWithDtd;
        using (var ms = new MemoryStream())
        {
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                var entry = zip.CreateEntry("Documents/1/Pages/1.fpage");
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write("""
                    <!DOCTYPE FixedPage [<!ENTITY test "xxe">]>
                    <FixedPage xmlns="http://schemas.openxps.org/oxps/v1.0">
                      <Glyphs OriginX="10" OriginY="10" UnicodeString="&test;" />
                    </FixedPage>
                    """);
            }

            xpsWithDtd = ms.ToArray();
        }

        using var input = new MemoryStream(xpsWithDtd, writable: false);
        Assert.Throws<System.Xml.XmlException>(() => new XpsTextExtractor().ExtractText(input));
    }

    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
    }

    private sealed class StubExtractor(CaptureExtractionRunResult result) : ICaptureFolderExtractor
    {
        public Task<CaptureExtractionRunResult> ExtractAsync(
            string captureFolderPath,
            DateTimeOffset? capturedAt = null,
            CancellationToken cancellationToken = default) => Task.FromResult(result);
    }
}
