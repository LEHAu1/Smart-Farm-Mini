using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.Services;

namespace SmartFarm.Infrastructure.CameraIntegration;

public sealed class PrivateCameraSnapshotStore : ICameraSnapshotStore
{
    private readonly string _root;
    private readonly long _maxImageBytes;
    private readonly long _maxStorageBytes;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public PrivateCameraSnapshotStore(IOptions<CameraMonitoringOptions> options, IWebHostEnvironment environment)
    {
        var settings = options.Value;
        var configured = settings.SnapshotStoragePath;
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartFarmMini", "CameraSnapshots")
            : configured);
        _maxImageBytes = Math.Clamp(settings.MaxImageBytes, 1024, 5_242_880);
        _maxStorageBytes = Math.Clamp(settings.MaxStorageBytes, _maxImageBytes, 10L * 1024 * 1024 * 1024);
        if (!string.IsNullOrWhiteSpace(environment.WebRootPath))
        {
            var webRoot = Path.GetFullPath(environment.WebRootPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var candidate = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (candidate.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Camera snapshot storage must be outside the public web root.");
        }
    }

    public async Task<StoredCameraImage> StoreJpegAsync(Stream content, CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var count = await content.ReadAsync(chunk, cancellationToken);
            if (count == 0) break;
            if (buffer.Length + count > _maxImageBytes)
                throw new CameraImageRejectedException("CAMERA_IMAGE_TOO_LARGE", "Image exceeds the configured size limit.", 413);
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        var bytes = buffer.ToArray();

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            // Keep the full pixel decode under the singleton store gate so concurrent
            // authenticated uploads cannot multiply peak decoder memory without bound.
            JpegImageValidator.ValidateAndDecode(bytes);
            Directory.CreateDirectory(_root);
            var currentBytes = Directory.EnumerateFiles(_root, "*.jpg", SearchOption.TopDirectoryOnly)
                .Sum(path => new FileInfo(path).Length);
            if (currentBytes + bytes.Length > _maxStorageBytes) throw new CameraStorageException("Camera snapshot storage quota is full.");
            var fileName = Guid.NewGuid().ToString("N") + ".jpg";
            var temporary = Path.Combine(_root, fileName + ".tmp");
            var destination = Path.Combine(_root, fileName);
            try
            {
                await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
                    await file.WriteAsync(bytes, cancellationToken);
                File.Move(temporary, destination);
            }
            catch
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                throw new CameraStorageException("Camera snapshot could not be stored.");
            }
            return new StoredCameraImage(fileName, bytes.Length);
        }
        finally { _writeGate.Release(); }
    }

    public Task<Stream> OpenReadAsync(string fileName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateName(fileName);
        Stream stream = new FileStream(Path.Combine(_root, fileName), FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateName(fileName);
        var path = Path.Combine(_root, fileName);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private static void ValidateName(string fileName)
    {
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _) || Path.GetExtension(fileName) != ".jpg" || Path.GetFileName(fileName) != fileName)
            throw new FileNotFoundException("Snapshot not found.");
    }
}

internal static class JpegImageValidator
{
    private const int MaxDimension = 8192;
    private const long MaxPixels = 16_000_000;

    public static void ValidateAndDecode(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[^2] != 0xFF || bytes[^1] != 0xD9)
            Reject("JPEG markers are invalid.");

        var index = 2;
        var dimensionsFound = false;
        var scanFound = false;
        var scanDataStart = -1;
        var expectedWidth = 0;
        var expectedHeight = 0;
        while (index < bytes.Length - 2)
        {
            if (bytes[index] != 0xFF) Reject("JPEG segment structure is invalid.");
            while (index < bytes.Length && bytes[index] == 0xFF) index++;
            if (index >= bytes.Length) Reject("JPEG segment structure is incomplete.");
            var marker = bytes[index++];

            if (marker is 0xD8 or 0xD9 or 0x01 or >= 0xD0 and <= 0xD7) continue;
            if (index + 2 > bytes.Length) Reject("JPEG segment length is missing.");
            var segmentLength = (bytes[index] << 8) | bytes[index + 1];
            if (segmentLength < 2 || index + segmentLength > bytes.Length) Reject("JPEG segment length is invalid.");

            if (IsStartOfFrame(marker))
            {
                if (segmentLength < 8) Reject("JPEG frame header is too short.");
                var height = (bytes[index + 3] << 8) | bytes[index + 4];
                var width = (bytes[index + 5] << 8) | bytes[index + 6];
                if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension || (long)width * height > MaxPixels)
                    Reject("JPEG dimensions exceed the supported safety limit.");
                expectedWidth = width;
                expectedHeight = height;
                dimensionsFound = true;
            }
            if (marker == 0xDA)
            {
                scanFound = true;
                scanDataStart = index + segmentLength;
                break;
            }
            index += segmentLength;
        }

        if (!dimensionsFound || !scanFound || scanDataStart < 0 || scanDataStart >= bytes.Length - 2)
            Reject("JPEG frame or entropy-coded image data is missing.");

        try
        {
            // Decode to one grayscale byte per pixel. Dimension checks above run first to
            // keep decoder allocation bounded for hostile or malformed inputs.
            using var decoded = Cv2.ImDecode(bytes, ImreadModes.Grayscale);
            if (decoded.Empty() || decoded.Cols != expectedWidth || decoded.Rows != expectedHeight ||
                decoded.Total() != (long)decoded.Cols * decoded.Rows)
                Reject("JPEG pixel data could not be decoded.");
        }
        catch (CameraImageRejectedException) { throw; }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new CameraImageRejectedException("CAMERA_INVALID_IMAGE", "JPEG pixel data could not be decoded.", 400);
        }
    }

    private static bool IsStartOfFrame(byte marker) => marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF;

    private static void Reject(string message) => throw new CameraImageRejectedException("CAMERA_INVALID_IMAGE", message, 400);
}
