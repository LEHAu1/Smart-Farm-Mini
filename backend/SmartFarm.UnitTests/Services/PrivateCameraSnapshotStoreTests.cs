using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.Services;
using SmartFarm.Infrastructure.CameraIntegration;

namespace SmartFarm.UnitTests.Services;

public sealed class PrivateCameraSnapshotStoreTests
{
    private const string ValidJpeg2x2 = "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAACAAIDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwD50ooor8MP9Uz/2Q==";

    [Fact]
    public async Task SyntheticProviderSnapshotPassesProductionImageValidation()
    {
        var root = NewPrivateRoot();
        try
        {
            var environment = new Mock<Microsoft.Extensions.Hosting.IHostEnvironment>();
            environment.SetupGet(x => x.EnvironmentName).Returns("Testing");
            var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
            {
                Enabled = true,
                EnableTestProvider = true
            }), new Mock<IHttpClientFactory>(MockBehavior.Strict).Object, environment.Object);
            Assert.True(registry.TryGet("synthetic-test", out var provider));
            var image = await provider.CaptureSnapshotAsync(CancellationToken.None);
            await using (image.Content)
            {
                var stored = await CreateStore(root, maxBytes: 5_242_880)
                    .StoreJpegAsync(image.Content, CancellationToken.None);
                Assert.Equal(image.Length, stored.ByteLength);
            }
            Assert.False((await provider.CheckStatusAsync(CancellationToken.None)).IsOnline);
        }
        finally { DeleteExactTempDirectory(root); }
    }

    [Fact]
    public async Task StoreAcceptsJpegAndUsesGeneratedPrivateFilename()
    {
        var root = NewPrivateRoot();
        try
        {
            var store = CreateStore(root, maxBytes: 5_242_880);
            var image = Convert.FromBase64String(ValidJpeg2x2);
            var stored = await store.StoreJpegAsync(new MemoryStream(image), CancellationToken.None);

            Assert.Matches("^[a-f0-9]{32}\\.jpg$", stored.FileName);
            Assert.Equal(image.Length, stored.ByteLength);
            var storedPath = Path.Combine(root, "private", stored.FileName);
            Assert.True(File.Exists(storedPath));
            Assert.True(IsInside(Path.Combine(root, "private"), storedPath));
        }
        finally { DeleteExactTempDirectory(root); }
    }

    [Fact]
    public async Task StoreRejectsNonJpegAndOversizedInput()
    {
        var root = NewPrivateRoot();
        try
        {
            var store = CreateStore(root, maxBytes: 1024);
            var invalid = await Assert.ThrowsAsync<CameraImageRejectedException>(() =>
                store.StoreJpegAsync(new MemoryStream("not an image"u8.ToArray()), CancellationToken.None));
            var oversized = await Assert.ThrowsAsync<CameraImageRejectedException>(() =>
                store.StoreJpegAsync(new MemoryStream(new byte[1025]), CancellationToken.None));

            Assert.Equal("CAMERA_INVALID_IMAGE", invalid.Code);
            Assert.Equal(400, invalid.StatusCode);
            Assert.Equal("CAMERA_IMAGE_TOO_LARGE", oversized.Code);
            Assert.Equal(413, oversized.StatusCode);
        }
        finally { DeleteExactTempDirectory(root); }
    }

    [Fact]
    public async Task StoreRejectsExcessiveJpegPixelDimensions()
    {
        var root = NewPrivateRoot();
        try
        {
            var store = CreateStore(root, maxBytes: 1024);
            var image = CreateJpegWithDimensions(8192, 8192);
            var exception = await Assert.ThrowsAsync<CameraImageRejectedException>(() =>
                store.StoreJpegAsync(new MemoryStream(image), CancellationToken.None));

            Assert.Equal("CAMERA_INVALID_IMAGE", exception.Code);
            Assert.Contains("dimensions", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally { DeleteExactTempDirectory(root); }
    }

    [Fact]
    public async Task StoreRejectsStructuredJpegWithInvalidEntropyData()
    {
        var root = NewPrivateRoot();
        try
        {
            var store = CreateStore(root, maxBytes: 1024);
            // Keep the valid tables and frame headers but remove the scan data before EOI.
            // The signature/marker/dimension preflight alone accepts this structure.
            var valid = Convert.FromBase64String(ValidJpeg2x2);
            var scanDataStart = FindScanDataStart(valid);
            var image = new byte[scanDataStart + 2];
            Buffer.BlockCopy(valid, 0, image, 0, scanDataStart);
            image[^2] = 0xFF;
            image[^1] = 0xD9;
            var exception = await Assert.ThrowsAsync<CameraImageRejectedException>(() =>
                store.StoreJpegAsync(new MemoryStream(image), CancellationToken.None));

            Assert.Equal("CAMERA_INVALID_IMAGE", exception.Code);
            Assert.Equal(400, exception.StatusCode);
            Assert.Contains("entropy-coded", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally { DeleteExactTempDirectory(root); }
    }

    [Fact]
    public void ConstructorRejectsPublicWebRootStorage()
    {
        var root = NewPrivateRoot();
        try
        {
            var environment = new Mock<IWebHostEnvironment>();
            environment.SetupGet(x => x.WebRootPath).Returns(Path.Combine(root, "wwwroot"));
            var options = Options.Create(new CameraMonitoringOptions { SnapshotStoragePath = Path.Combine(root, "wwwroot", "snapshots") });

            Assert.Throws<InvalidOperationException>(() => new PrivateCameraSnapshotStore(options, environment.Object));
        }
        finally { DeleteExactTempDirectory(root); }
    }

    private static PrivateCameraSnapshotStore CreateStore(string root, long maxBytes)
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(x => x.WebRootPath).Returns(Path.Combine(root, "wwwroot"));
        return new PrivateCameraSnapshotStore(Options.Create(new CameraMonitoringOptions
        {
            SnapshotStoragePath = Path.Combine(root, "private"),
            MaxImageBytes = maxBytes,
            MaxStorageBytes = 1_048_576
        }), environment.Object);
    }

    private static byte[] CreateJpegWithDimensions(int width, int height) =>
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x11, 0x08,
        (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x03,
        0x01, 0x11, 0x00, 0x02, 0x11, 0x00, 0x03, 0x11, 0x00,
        0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
        0xFF, 0xD9
    ];

    private static int FindScanDataStart(byte[] bytes)
    {
        var index = 2;
        while (index < bytes.Length - 2)
        {
            if (bytes[index] != 0xFF) throw new InvalidOperationException("Unexpected fixture marker.");
            while (bytes[index] == 0xFF) index++;
            var marker = bytes[index++];
            if (marker is 0xD8 or 0xD9 or 0x01 or >= 0xD0 and <= 0xD7) continue;
            var segmentLength = (bytes[index] << 8) | bytes[index + 1];
            var segmentStart = index;
            index += segmentLength;
            if (marker == 0xDA) return index;
            if (index <= segmentStart) throw new InvalidOperationException("Invalid fixture segment.");
        }
        throw new InvalidOperationException("JPEG fixture has no scan.");
    }

    private static string NewPrivateRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "SmartFarmCameraStoreTests", Guid.NewGuid().ToString("N"));
        Assert.False(Directory.Exists(path));
        return path;
    }

    private static bool IsInside(string root, string file) =>
        Path.GetFullPath(file).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void DeleteExactTempDirectory(string root)
    {
        var testRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "SmartFarmCameraStoreTests")) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(root);
        if (!full.StartsWith(testRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Refusing cleanup outside unique test temp directory.");
        if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
    }
}
