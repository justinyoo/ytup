using System.Buffers.Binary;

namespace YouTubeUpload.Tests;

public sealed class PackageIconTests
{
    private const int MaxIconBytes = 1024 * 1024;
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void PackageIcon_IsAValid128x128PngWithinNuGetLimits()
    {
        var path = Path.Combine(TestData.RepositoryRoot, "src", "YouTubeUpload.Cli", "icon.png");
        Assert.True(File.Exists(path), $"Package icon is missing at {path}.");

        var bytes = File.ReadAllBytes(path);
        Assert.InRange(bytes.Length, 24, MaxIconBytes);
        Assert.Equal(PngSignature, bytes[..8]);

        // PNG IHDR chunk starts at byte 12 ("IHDR"), followed by 4-byte big-endian width and height.
        Assert.Equal("IHDR"u8.ToArray(), bytes[12..16]);
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));

        Assert.Equal(128, width);
        Assert.Equal(128, height);
    }
}
