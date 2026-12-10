using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using Xunit;

namespace Kandoo.Capture.Tests;

public sealed class CaptureExtractionTests
{
    [Fact]
    public void C19_SyntheticOpenXpsGlyphsReconstructTextAndPersianOrder()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("Documents/1/Pages/1.fpage");
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write("""
                <FixedPage xmlns="http://schemas.openxps.org/oxps/v1.0">
                  <Glyphs OriginX="10" OriginY="10" UnicodeString="ید" />
                  <Glyphs OriginX="10" OriginY="30" UnicodeString="ABC" />
                </FixedPage>
                """);
        }

        stream.Position = 0;
        var text = new XpsTextExtractor().ExtractText(stream);
        Assert.Equal("دی" + Environment.NewLine + "ABC", text);
    }

    [Fact]
    public void C19_XpsTextExtractor_RejectsDtdAndExternalEntityExpansion()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("Documents/1/Pages/1.fpage");
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write("""
                <?xml version="1.0" encoding="utf-8"?>
                <!DOCTYPE FixedPage [<!ENTITY secret "expanded">]>
                <FixedPage xmlns="http://schemas.openxps.org/oxps/v1.0">
                  <Glyphs OriginX="10" OriginY="10" UnicodeString="&secret;" />
                </FixedPage>
                """);
        }

        stream.Position = 0;
        Assert.Throws<XmlException>(() => new XpsTextExtractor().ExtractText(stream));
    }

    [Fact]
    public async Task C19_SpoolFileTracker_SkipsSymlinkedSpoolFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-c19-symlink", Guid.NewGuid().ToString("N"));
        var spool = Path.Combine(directory, "spool");
        var captures = Path.Combine(directory, "captures");
        var outside = Path.Combine(directory, "outside.spl");
        Directory.CreateDirectory(spool);
        try
        {
            var outsideBytes = new byte[] { 0x1B, 0x40, 0x01 };
            var realBytes = new byte[] { 0x1B, 0x40, 0x02 };
            await File.WriteAllBytesAsync(outside, outsideBytes);
            await File.WriteAllBytesAsync(Path.Combine(spool, "real.SPL"), realBytes);

            var linkPath = Path.Combine(spool, "linked.SPL");
            var created = TryCreateFileSymbolicLink(linkPath, outside);
            if (!OperatingSystem.IsWindows())
                Assert.True(created);

            var sink = new RecordingSink();
            var tracker = new SpoolFileTracker(new PrintCaptureOptions
            {
                SpoolDirectory = spool,
                CaptureDirectory = captures,
                StableScans = 2,
            }, sink);

            await tracker.ScanOnceAsync();
            await tracker.ScanOnceAsync();

            var realHash = Convert.ToHexString(SHA256.HashData(realBytes)).ToLowerInvariant();
            var captured = Assert.Single(sink.Artifacts);
            Assert.Equal(realHash, captured.Sha256);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static bool TryCreateFileSymbolicLink(string linkPath, string targetPath)
    {
        try
        {
            File.CreateSymbolicLink(linkPath, targetPath);
            return true;
        }
        catch (Exception ex) when (OperatingSystem.IsWindows() && (ex is UnauthorizedAccessException or IOException))
        {
            return false;
        }
    }

    [Fact]
    public void C19_SyntheticEscPosRasterReconstructsPixelsAndWritesPng()
    {
        var data = new byte[] { 0x1D, 0x76, 0x30, 0, 1, 0, 2, 0, 0x80, 0x01 };
        var image = new EscPosRasterExtractor().Extract(data);
        Assert.Equal(8, image.Width);
        Assert.Equal(2, image.Height);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(7, 1));
        Assert.False(image.IsBlack(1, 0));

        using var png = new MemoryStream();
        image.WritePng(png);
        var bytes = png.ToArray();
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);
        Assert.Equal(new byte[] { 0, 0, 0, 8 }, bytes[16..20]);
        Assert.Equal(new byte[] { 0, 0, 0, 2 }, bytes[20..24]);
    }

    [Fact]
    public async Task C19_SyntheticSpoolFilesRequireStabilityAndProduceHashedReviewArtifacts()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-c19", Guid.NewGuid().ToString("N"));
        var spool = Path.Combine(directory, "spool");
        var captures = Path.Combine(directory, "captures");
        Directory.CreateDirectory(spool);
        try
        {
            var splBytes = new byte[] { 0x1B, 0x40 };
            await File.WriteAllBytesAsync(Path.Combine(spool, "00001.SPL"), splBytes);
            await File.WriteAllBytesAsync(Path.Combine(spool, "00001.SHD"), new byte[] { 1, 2, 3 });
            var sink = new RecordingSink();
            var tracker = new SpoolFileTracker(new PrintCaptureOptions
            {
                SpoolDirectory = spool,
                CaptureDirectory = captures,
                StableScans = 2
            }, sink);

            await tracker.ScanOnceAsync();
            Assert.Empty(sink.Artifacts);
            await tracker.ScanOnceAsync();
            Assert.Equal(2, sink.Artifacts.Count);
            await tracker.ScanOnceAsync();
            Assert.Equal(2, sink.Artifacts.Count);

            var spl = sink.Artifacts.Single(artifact => artifact.Extension == ".spl");
            Assert.Equal(Convert.ToHexString(SHA256.HashData(splBytes)).ToLowerInvariant(), spl.Sha256);
            Assert.True(File.Exists(spl.CapturedPath));
            Assert.Equal(splBytes, await File.ReadAllBytesAsync(spl.CapturedPath));
            Assert.All(sink.Artifacts, artifact => Assert.Equal(CaptureDisposition.Review, artifact.Disposition));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task C19_StartupBaselineSuppressesExistingSyntheticFilesUntilTheyChange()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-c19-baseline", Guid.NewGuid().ToString("N"));
        var spool = Path.Combine(directory, "spool");
        Directory.CreateDirectory(spool);
        try
        {
            var source = Path.Combine(spool, "existing.SPL");
            await File.WriteAllBytesAsync(source, new byte[] { 1 });
            var sink = new RecordingSink();
            var tracker = new SpoolFileTracker(new PrintCaptureOptions
            {
                SpoolDirectory = spool,
                CaptureDirectory = Path.Combine(directory, "captures"),
                StableScans = 2
            }, sink);
            tracker.IgnoreExisting();
            await tracker.ScanOnceAsync();
            await tracker.ScanOnceAsync();
            Assert.Empty(sink.Artifacts);

            await File.WriteAllBytesAsync(source, new byte[] { 1, 2 });
            await tracker.ScanOnceAsync();
            Assert.Empty(sink.Artifacts);
            await tracker.ScanOnceAsync();
            Assert.Single(sink.Artifacts);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void C19_EscPosRasterRejectsUnsupportedModeAndTruncatedPayload_AndSupportsDoubleScale()
    {
        var extractor = new EscPosRasterExtractor();
        Assert.Throws<InvalidDataException>(() => extractor.Extract(new byte[] { 0x00, 0x01, 0x02 }));
        Assert.Throws<InvalidDataException>(() => extractor.Extract(new byte[] { 0x1D, 0x76, 0x30, 4, 1, 0, 1, 0, 0xFF }));
        Assert.Throws<InvalidDataException>(() => extractor.Extract(new byte[] { 0x1D, 0x76, 0x30, 0, 2, 0, 2, 0, 0xFF }));

        // Mode 3 = double width (2x) and double height (2x)
        var scaled = extractor.Extract(new byte[] { 0x1D, 0x76, 0x30, 3, 1, 0, 1, 0, 0x80 });
        Assert.Equal(16, scaled.Width);
        Assert.Equal(2, scaled.Height);
        Assert.True(scaled.IsBlack(0, 0));
        Assert.True(scaled.IsBlack(1, 1));
        Assert.False(scaled.IsBlack(2, 0));
    }

    [Fact]
    public async Task C19_CaptureFolderSpoolSink_Processes_Synthetic_Shd_And_OpenXps_Spl_With_Zero_Native_Effects()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-c19-shd-xps", Guid.NewGuid().ToString("N"));
        var spool = Path.Combine(directory, "spool");
        var captures = Path.Combine(directory, "captures");
        Directory.CreateDirectory(spool);
        try
        {
            byte[] xpsBytes;
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
                {
                    var entry = zip.CreateEntry("Documents/1/Pages/1.fpage");
                    using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                    writer.Write("""
                        <FixedPage xmlns="http://schemas.openxps.org/oxps/v1.0">
                          <Glyphs OriginX="10" OriginY="10" UnicodeString="باتک" />
                        </FixedPage>
                        """);
                }
                xpsBytes = ms.ToArray();
            }

            var shdBytes = new byte[] { 0x4B, 0x41, 0x4E, 0x44 };
            await File.WriteAllBytesAsync(Path.Combine(spool, "00007.SHD"), shdBytes);
            await File.WriteAllBytesAsync(Path.Combine(spool, "00007.SPL"), xpsBytes);

            var packages = new List<CaptureReviewPackage>();
            var sink = new CaptureFolderSpoolSink(
                captures,
                Guid.Parse("11111111-1111-4111-8111-111111111111"),
                Guid.Parse("22222222-2222-4222-8222-222222222222"),
                extractor: null,
                onReviewReadyAsync: (pkg, _) =>
                {
                    packages.Add(pkg);
                    return Task.CompletedTask;
                });

            var tracker = new SpoolFileTracker(new PrintCaptureOptions
            {
                SpoolDirectory = spool,
                CaptureDirectory = captures,
                StableScans = 2,
            }, sink);

            await tracker.ScanOnceAsync();
            await tracker.ScanOnceAsync();

            var shdHash = Convert.ToHexString(SHA256.HashData(shdBytes)).ToLowerInvariant();
            var splHash = Convert.ToHexString(SHA256.HashData(xpsBytes)).ToLowerInvariant();

            Assert.True(File.Exists(Path.Combine(captures, shdHash + ".shd.review.json")));
            Assert.True(File.Exists(Path.Combine(captures, splHash + ".spl.review.json")));
            var pkg = Assert.Single(packages);
            Assert.Contains("کتاب", pkg.Evidence.XpsTextLines);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task C19_SpoolFileTracker_Retries_After_Transient_Sink_IOException()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-c19-retry", Guid.NewGuid().ToString("N"));
        var spool = Path.Combine(directory, "spool");
        var captures = Path.Combine(directory, "captures");
        Directory.CreateDirectory(spool);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(spool, "00009.SPL"), new byte[] { 0x1B, 0x40, 0x0A });
            var sink = new FlakyOnceSink();
            var tracker = new SpoolFileTracker(new PrintCaptureOptions
            {
                SpoolDirectory = spool,
                CaptureDirectory = captures,
                StableScans = 2,
            }, sink);

            await tracker.ScanOnceAsync();
            await tracker.ScanOnceAsync(); // fails transiently with IOException -> StableCount resets to 1
            Assert.Equal(1, sink.Attempts);
            Assert.False(sink.Succeeded);

            await tracker.ScanOnceAsync(); // StableCount reaches 2 -> succeeds
            Assert.Equal(2, sink.Attempts);
            Assert.True(sink.Succeeded);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void C19_XpsTextExtractor_Orders_TenPlusPages_Naturally_And_Enforces_Size_Budget()
    {
        using var multiPageStream = new MemoryStream();
        using (var archive = new ZipArchive(multiPageStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            static void AddPage(ZipArchive zip, string path, string text)
            {
                var entry = zip.CreateEntry(path);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write($"""
                    <FixedPage xmlns="http://schemas.openxps.org/oxps/v1.0">
                      <Glyphs OriginX="10" OriginY="10" UnicodeString="{text}" />
                    </FixedPage>
                    """);
            }

            // Insert out of natural order: 10 before 2
            AddPage(archive, "Documents/1/Pages/10.fpage", "P10");
            AddPage(archive, "Documents/1/Pages/1.fpage", "P1");
            AddPage(archive, "Documents/1/Pages/2.fpage", "P2");
        }

        multiPageStream.Position = 0;
        var orderedText = new XpsTextExtractor().ExtractText(multiPageStream);
        Assert.Equal(string.Join(Environment.NewLine, "P1", "P2", "P10"), orderedText);

        using var bombStream = new MemoryStream();
        using (var archive = new ZipArchive(bombStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var hugeEntry = archive.CreateEntry("Documents/1/Pages/1.fpage");
            using var writer = new StreamWriter(hugeEntry.Open(), Encoding.UTF8);
            writer.Write("<FixedPage xmlns=\"http://schemas.openxps.org/oxps/v1.0\">");
            writer.Write(new string(' ', 16 * 1024 * 1024 + 256));
            writer.Write("</FixedPage>");
        }

        bombStream.Position = 0;
        Assert.Throws<InvalidDataException>(() => new XpsTextExtractor().ExtractText(bombStream));
    }

    [Fact]
    public void C19_EscPosRasterExtractor_Rejects_Oversized_Pixel_Budget_FailClosed()
    {
        // mode=3 scales 2x width and 2x height: 500 bytes = 8000 px wide, 2100 dots = 4200 px high => 33.6M px (> 32M limit)
        const int widthBytes = 500;
        const int heightDots = 2100;
        var oversized = new byte[8 + widthBytes * heightDots];
        oversized[0] = 0x1D;
        oversized[1] = 0x76;
        oversized[2] = 0x30;
        oversized[3] = 3;
        oversized[4] = widthBytes & 0xFF;
        oversized[5] = (widthBytes >> 8) & 0xFF;
        oversized[6] = heightDots & 0xFF;
        oversized[7] = (heightDots >> 8) & 0xFF;

        Assert.Throws<InvalidDataException>(() => new EscPosRasterExtractor().Extract(oversized));
    }

    private sealed class FlakyOnceSink : ICapturedSpoolSink
    {
        public int Attempts { get; private set; }
        public bool Succeeded { get; private set; }

        public Task<CaptureDisposition> AcceptAsync(CapturedSpoolArtifact artifact, CancellationToken cancellationToken = default)
        {
            Attempts++;
            if (Attempts == 1)
                throw new IOException("Simulated transient file lock.");

            Succeeded = true;
            return Task.FromResult(CaptureDisposition.Review);
        }
    }

    private sealed record RecordedArtifact(CapturedSpoolArtifact Artifact, CaptureDisposition Disposition)
    {
        public string Extension => Artifact.Extension;
        public string Sha256 => Artifact.Sha256;
        public string CapturedPath => Artifact.CapturedPath;
    }

    private sealed class RecordingSink : ICapturedSpoolSink
    {
        public List<RecordedArtifact> Artifacts { get; } = new();

        public Task<CaptureDisposition> AcceptAsync(CapturedSpoolArtifact artifact, CancellationToken cancellationToken = default)
        {
            Artifacts.Add(new RecordedArtifact(artifact, CaptureDisposition.Review));
            return Task.FromResult(CaptureDisposition.Review);
        }
    }
}
