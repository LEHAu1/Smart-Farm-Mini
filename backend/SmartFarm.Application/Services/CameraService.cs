using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Camera;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using Microsoft.Extensions.Options;

namespace SmartFarm.Application.Services;

public sealed class CameraService : ICameraService
{
    private readonly ICameraRepository _repository;
    private readonly ICameraProviderRegistry _providers;
    private readonly ICameraSnapshotStore _snapshots;
    private readonly CameraMonitoringOptions _options;

    public CameraService(ICameraRepository repository, ICameraProviderRegistry providers, ICameraSnapshotStore snapshots, IOptions<CameraMonitoringOptions> options)
    {
        _repository = repository;
        _providers = providers;
        _snapshots = snapshots;
        _options = options.Value;
    }

    public async Task<PageResult<CameraDto>> GetPagedAsync(Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var page = ClampPage(pageNumber, pageSize);
        var (items, total) = await _repository.GetPagedAsync(ownerId, page.Page, page.Size, cancellationToken);
        return new PageResult<CameraDto>(items.Select(Map).ToArray(), total, page.Page, page.Size);
    }

    public async Task<CameraDto?> GetAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var entity = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<CameraDto> CreateAsync(Guid ownerId, CameraCreateRequest request, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        EnsureFeatureEnabled();
        var provider = RequireProvider(request.ProviderKey);
        ValidateDisplayName(request.DisplayName);
        var entity = new Camera(ownerId, request.DisplayName, provider.Descriptor.ProviderKey, request.AssociatedDeviceId, DateTimeOffset.UtcNow);
        if (!await _repository.AddIfDeviceOwnedAsync(entity, cancellationToken))
            throw new CameraServiceException("CAMERA_DEVICE_NOT_OWNED", "Associated device is not owned by the current account.", 404);
        return Map(entity);
    }

    public async Task<CameraDto?> UpdateAsync(Guid id, Guid ownerId, CameraUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        EnsureFeatureEnabled();
        var entity = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (entity is null) return null;
        var provider = RequireProvider(request.ProviderKey);
        ValidateDisplayName(request.DisplayName);
        entity.Update(request.DisplayName, provider.Descriptor.ProviderKey, request.AssociatedDeviceId, request.IsEnabled, DateTimeOffset.UtcNow);
        if (!await _repository.SaveIfDeviceOwnedAsync(entity, cancellationToken))
            throw new CameraServiceException("CAMERA_DEVICE_NOT_OWNED", "Associated device is not owned by the current account.", 404);
        return Map(entity);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var entity = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (entity is null) return false;
        entity.SoftDelete(DateTimeOffset.UtcNow);
        await _repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CameraStatusDto?> CheckStatusAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var camera = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (camera is null) return null;
        var checkedAt = DateTimeOffset.UtcNow;
        if (!camera.IsEnabled || !_options.Enabled)
        {
            camera.RecordStatus(CameraConnectionStatus.Offline, checkedAt);
        }
        else if (!_providers.TryGet(camera.ProviderKey, out var provider))
        {
            camera.RecordStatus(CameraConnectionStatus.Offline, checkedAt);
        }
        else
        {
            try
            {
                var result = await provider.CheckStatusAsync(cancellationToken);
                camera.RecordStatus(result.IsOnline ? CameraConnectionStatus.Online : CameraConnectionStatus.Offline, result.CheckedAtUtc);
                checkedAt = result.CheckedAtUtc;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch
            {
                camera.RecordStatus(CameraConnectionStatus.Offline, checkedAt);
            }
        }
        await _repository.SaveChangesAsync(cancellationToken);
        return new CameraStatusDto(camera.Id, GetStatus(camera), camera.LastSuccessfulContactUtc, checkedAt);
    }

    public async Task<CameraSnapshotDto?> CaptureSnapshotAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var camera = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (camera is null) return null;
        var provider = RequireOperationalProvider(camera);
        if (!provider.Descriptor.SupportsSnapshot) throw new CameraServiceException("CAMERA_SNAPSHOT_UNSUPPORTED", "This provider does not support snapshots.", 409);
        CameraImage image;
        try { image = await provider.CaptureSnapshotAsync(cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            throw new CameraServiceException("CAMERA_PROVIDER_UNAVAILABLE", "Camera provider did not respond within the allowed time.", 503);
        }
        if (!string.Equals(image.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            await image.Content.DisposeAsync();
            throw new CameraServiceException("CAMERA_INVALID_IMAGE", "Camera returned an unsupported image type.", 502);
        }
        StoredCameraImage stored;
        try
        {
            await using (image.Content)
                stored = await _snapshots.StoreJpegAsync(image.Content, cancellationToken);
        }
        catch (CameraProviderException)
        {
            throw new CameraServiceException("CAMERA_INVALID_IMAGE", "Camera returned invalid or oversized image content.", 502);
        }
        catch (CameraImageRejectedException)
        {
            throw new CameraServiceException("CAMERA_INVALID_IMAGE", "Camera returned invalid or oversized image content.", 502);
        }
        catch (CameraStorageException)
        {
            throw new CameraServiceException("CAMERA_STORAGE_LIMIT", "Snapshot storage is unavailable or full.", 507);
        }
        try
        {
            var now = DateTimeOffset.UtcNow;
            var metadata = new CameraSnapshot(camera.Id, stored.FileName, stored.ByteLength, now);
            camera.RecordSnapshot(now);
            await _repository.AddSnapshotAsync(metadata, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);
            return Map(metadata);
        }
        catch
        {
            await _snapshots.DeleteAsync(stored.FileName, CancellationToken.None);
            throw;
        }
    }

    public async Task<CameraSnapshotDto?> UploadSnapshotAsync(Guid id, Guid ownerId, Stream image, long contentLength,
        string contentType, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        ArgumentNullException.ThrowIfNull(image);
        var camera = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (camera is null) return null;
        EnsureFeatureEnabled();
        if (!camera.IsEnabled) throw new CameraServiceException("CAMERA_DISABLED", "Camera is disabled.", 409);

        if (!string.Equals(contentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
            throw new CameraServiceException("CAMERA_INVALID_IMAGE", "Upload must be a JPEG image.", 400);
        if (contentLength <= 0)
            throw new CameraServiceException("CAMERA_INVALID_IMAGE", "Upload must contain a non-empty JPEG image.", 400);
        var maxBytes = Math.Clamp(_options.MaxImageBytes, 1024, 5_242_880);
        if (contentLength > maxBytes)
            throw new CameraServiceException("CAMERA_IMAGE_TOO_LARGE", "Image exceeds the configured size limit.", 413);

        StoredCameraImage stored;
        try
        {
            stored = await _snapshots.StoreJpegAsync(image, cancellationToken);
        }
        catch (CameraImageRejectedException exception)
        {
            throw new CameraServiceException(exception.Code, exception.Message, exception.StatusCode);
        }
        catch (CameraStorageException)
        {
            throw new CameraServiceException("CAMERA_STORAGE_LIMIT", "Snapshot storage is unavailable or full.", 507);
        }

        try
        {
            var now = DateTimeOffset.UtcNow;
            var metadata = new CameraSnapshot(camera.Id, stored.FileName, stored.ByteLength, now, CameraSnapshotCaptureSource.ScreenCapture);
            camera.RecordSnapshot(now);
            await _repository.AddSnapshotAsync(metadata, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);
            return Map(metadata);
        }
        catch
        {
            await _snapshots.DeleteAsync(stored.FileName, CancellationToken.None);
            throw;
        }
    }

    public async Task<PageResult<CameraSnapshotDto>?> GetSnapshotsAsync(Guid id, Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        if (await _repository.GetOwnedAsync(id, ownerId, cancellationToken) is null) return null;
        var page = ClampPage(pageNumber, pageSize);
        var (items, total) = await _repository.GetSnapshotsAsync(id, page.Page, page.Size, cancellationToken);
        return new PageResult<CameraSnapshotDto>(items.Select(Map).ToArray(), total, page.Page, page.Size);
    }

    public async Task<(CameraSnapshotDto Metadata, string StorageFileName)?> GetSnapshotAsync(Guid id, Guid snapshotId, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        if (await _repository.GetOwnedAsync(id, ownerId, cancellationToken) is null) return null;
        var snapshot = await _repository.GetSnapshotAsync(id, snapshotId, cancellationToken);
        return snapshot is null ? null : (Map(snapshot), snapshot.StorageFileName);
    }

    public Task<Stream> OpenSnapshotAsync(string storageFileName, CancellationToken cancellationToken = default)
    {
        if (Path.GetFileName(storageFileName) != storageFileName) throw new CameraServiceException("CAMERA_SNAPSHOT_NOT_FOUND", "Snapshot not found.", 404);
        return _snapshots.OpenReadAsync(storageFileName, cancellationToken);
    }

    public async Task<CameraStreamLease?> OpenStreamAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        ValidateOwner(ownerId);
        var camera = await _repository.GetOwnedAsync(id, ownerId, cancellationToken);
        if (camera is null) return null;
        var provider = RequireOperationalProvider(camera);
        if (!provider.Descriptor.SupportsStream) throw new CameraServiceException("CAMERA_STREAM_UNSUPPORTED", "This provider does not support live streaming.", 409);
        try { return await provider.OpenStreamAsync(cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            throw new CameraServiceException("CAMERA_PROVIDER_UNAVAILABLE", "Camera stream is unavailable or timed out.", 503);
        }
    }

    public IReadOnlyList<CameraProviderDto> GetProviders() => _options.Enabled
        ? _providers.ListConfigured().Select(p => new CameraProviderDto(p.ProviderKey, p.DisplayName, p.ProviderType, p.SupportsSnapshot, p.SupportsStream)).ToArray()
        : Array.Empty<CameraProviderDto>();

    private ICameraProvider RequireOperationalProvider(Camera camera)
    {
        EnsureFeatureEnabled();
        if (!camera.IsEnabled) throw new CameraServiceException("CAMERA_DISABLED", "Camera is disabled.", 409);
        return RequireProvider(camera.ProviderKey);
    }

    private ICameraProvider RequireProvider(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || !_providers.TryGet(key, out var provider))
            throw new CameraServiceException("CAMERA_PROVIDER_UNCONFIGURED", "The selected camera provider is not configured.", 409);
        return provider;
    }

    private void EnsureFeatureEnabled()
    {
        if (!_options.Enabled) throw new CameraServiceException("CAMERA_MONITORING_DISABLED", "Camera monitoring is disabled by server configuration.", 409);
    }

    private CameraDto Map(Camera camera)
    {
        _providers.TryGet(camera.ProviderKey, out var provider);
        return new CameraDto(camera.Id, camera.OwnerId, camera.AssociatedDeviceId, camera.DisplayName, camera.ProviderKey,
            provider?.Descriptor.ProviderType ?? "Unconfigured", camera.IsEnabled, GetStatus(camera), camera.LastSuccessfulContactUtc, camera.LatestSnapshotAtUtc);
    }

    private string GetStatus(Camera camera)
    {
        if (!camera.IsEnabled || !_options.Enabled) return "Disabled";
        if (!_providers.TryGet(camera.ProviderKey, out _)) return "Unconfigured";
        return camera.ConnectionStatus.ToString();
    }

    private static CameraSnapshotDto Map(CameraSnapshot snapshot) => new(snapshot.Id, snapshot.CameraId, snapshot.ByteLength,
        snapshot.CreatedAtUtc, snapshot.CaptureSource == CameraSnapshotCaptureSource.ScreenCapture ? "SCREEN_CAPTURE" : "PROVIDER_CAPTURE");
    private static void ValidateOwner(Guid ownerId) { if (ownerId == Guid.Empty) throw new CameraServiceException("UNAUTHENTICATED", "Authentication is required.", 401); }
    private static void ValidateDisplayName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 120) throw new CameraServiceException("CAMERA_VALIDATION_FAILED", "DisplayName is required and must be at most 120 characters.", 400);
    }
    private static (int Page, int Size) ClampPage(int pageNumber, int pageSize) => (Math.Max(1, pageNumber), Math.Clamp(pageSize, 1, 100));
}

public sealed class CameraMonitoringOptions
{
    public const string SectionName = "CameraMonitoring";
    public bool Enabled { get; set; }
    public string? SnapshotStoragePath { get; set; }
    public long MaxImageBytes { get; set; } = 5_242_880;
    public long MaxStorageBytes { get; set; } = 536_870_912;
    public int RequestTimeoutSeconds { get; set; } = 5;
    public int MaxStreamSeconds { get; set; } = 300;
    public int MaxConcurrentStreams { get; set; } = 2;
    public bool EnableTestProvider { get; set; }
    public string[] AllowedPrivateCameraIpAddresses { get; set; } = Array.Empty<string>();
    public Dictionary<string, CameraProviderSourceOptions> Providers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class CameraProviderSourceOptions
{
    public string DisplayName { get; set; } = string.Empty;
    public string ProviderType { get; set; } = "Esp32CamHttp";
    public string BaseAddress { get; set; } = string.Empty;
    public string? BearerToken { get; set; }
    public string StatusPath { get; set; } = "status";
    public string SnapshotPath { get; set; } = "capture";
    public string StreamPath { get; set; } = "stream";
}
