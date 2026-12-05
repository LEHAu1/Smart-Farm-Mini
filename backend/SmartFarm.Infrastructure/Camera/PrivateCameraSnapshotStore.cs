using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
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
            if (buffer.Length + count > _maxImageBytes) throw new CameraProviderException("Camera image exceeds the configured size limit.");
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        var bytes = buffer.ToArray();
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[^2] != 0xFF || bytes[^1] != 0xD9)
            throw new CameraProviderException("Camera returned invalid JPEG content.");

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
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
