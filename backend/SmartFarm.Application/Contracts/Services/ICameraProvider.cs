namespace SmartFarm.Application.Contracts.Services;

public sealed record CameraProviderDescriptor(string ProviderKey, string DisplayName, string ProviderType, bool SupportsSnapshot, bool SupportsStream);
public sealed record CameraProviderStatus(bool IsOnline, DateTimeOffset CheckedAtUtc);
public sealed record CameraImage(Stream Content, long Length, string ContentType);
public sealed record CameraStreamLease(Stream Content, string ContentType, IAsyncDisposable Lifetime, CancellationToken MaximumDurationToken);

public interface ICameraProvider
{
    CameraProviderDescriptor Descriptor { get; }
    Task<CameraProviderStatus> CheckStatusAsync(CancellationToken cancellationToken);
    Task<CameraImage> CaptureSnapshotAsync(CancellationToken cancellationToken);
    Task<CameraStreamLease> OpenStreamAsync(CancellationToken cancellationToken);
}

public interface ICameraProviderRegistry
{
    IReadOnlyList<CameraProviderDescriptor> ListConfigured();
    bool TryGet(string providerKey, out ICameraProvider provider);
}

public sealed record StoredCameraImage(string FileName, long ByteLength);

public interface ICameraSnapshotStore
{
    Task<StoredCameraImage> StoreJpegAsync(Stream content, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string fileName, CancellationToken cancellationToken);
    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}

public sealed class CameraProviderException(string message) : Exception(message);
public sealed class CameraStorageException(string message) : Exception(message);
public sealed class CameraImageRejectedException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}
