using Xunit;

namespace Kandoo.HolooDiscovery.Tests;

public sealed class BackupInspectorTests
{
    [Fact]
    public void ReadMagicNeverReadsMoreThanSixteenBytes()
    {
        using var stream = new CountingStream(new byte[4096]);
        var magic = BackupInspector.ReadMagic(stream);
        Assert.Equal(16, magic.Length);
        Assert.Equal(16, stream.BytesRead);
    }

    [Fact]
    public void ZipGuessUsesOnlyHeaderAndReportsEncryptionAsGuess()
    {
        var (compression, encryption) = BackupInspector.Guess(
            [0x50, 0x4B, 0x03, 0x04, 0x00, 0x00, 0x01, 0x00, 0xAA, 0xBB, 0xCC, 0xDD, 0x11, 0x22, 0x33, 0x44]);
        Assert.Equal("likely-zip", compression);
        Assert.Equal("possible-zip-flag", encryption);
    }

    [Fact]
    public void InspectReportsSizeAndAtMostSixteenMagicBytes()
    {
        using var sandbox = new TestSandbox();
        var root = sandbox.CreateFixture();
        var result = BackupInspector.Inspect(SyntheticProbe.BackupPath(root));
        Assert.Equal(16, result.SizeBytes);
        Assert.Equal(32, result.MagicHex.Length);
        Assert.Equal("likely-zip", result.CompressionGuess);
        Assert.Equal("possible-zip-flag", result.EncryptionGuess);
    }

    [Fact]
    public void InspectThrowsFileNotFoundForMissingFile()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"missing-holoo-{Guid.NewGuid():N}.bak");
        Assert.Throws<FileNotFoundException>(() => BackupInspector.Inspect(missing));
    }

    [Theory]
    [InlineData(new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00 }, "likely-zip", "not-indicated-in-first-16-bytes")]
    [InlineData(new byte[] { 0x1F, 0x8B, 0x08, 0x00 }, "likely-gzip", "unknown")]
    [InlineData(new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C }, "likely-7z", "unknown")]
    [InlineData(new byte[] { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07 }, "likely-rar", "unknown")]
    [InlineData(new byte[] { 0x42, 0x5A, 0x68, 0x39 }, "likely-bzip2", "unknown")]
    [InlineData(new byte[] { 0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00 }, "likely-xz", "unknown")]
    [InlineData(new byte[] { 0x28, 0xB5, 0x2F, 0xFD }, "likely-zstd", "unknown")]
    [InlineData(new byte[] { 0x01, 0x02, 0x03, 0x04 }, "unknown", "unknown")]
    public void GuessClassifiesKnownArchiveHeadersAndLeavesUnknownAsUnknown(
        byte[] magic,
        string expectedCompression,
        string expectedEncryption)
    {
        var (compression, encryption) = BackupInspector.Guess(magic);
        Assert.Equal(expectedCompression, compression);
        Assert.Equal(expectedEncryption, encryption);
    }

    private sealed class CountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int BytesRead { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }
    }
}
