using SmartFarm.Application.DTOs.Camera;
using SmartFarm.Application.DTOs.Common;

namespace SmartFarm.Application.Contracts.Services;

public interface ICameraService
{
    Task<PageResult<CameraDto>> GetPagedAsync(Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<CameraDto?> GetAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    Task<CameraDto> CreateAsync(Guid ownerId, CameraCreateRequest request, CancellationToken cancellationToken = default);
    Task<CameraDto?> UpdateAsync(Guid id, Guid ownerId, CameraUpdateRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    Task<CameraStatusDto?> CheckStatusAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    Task<CameraSnapshotDto?> CaptureSnapshotAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    Task<CameraSnapshotDto?> UploadSnapshotAsync(Guid id, Guid ownerId, Stream image, long contentLength, string contentType, CancellationToken cancellationToken = default);
    Task<PageResult<CameraSnapshotDto>?> GetSnapshotsAsync(Guid id, Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<(CameraSnapshotDto Metadata, string StorageFileName)?> GetSnapshotAsync(Guid id, Guid snapshotId, Guid ownerId, CancellationToken cancellationToken = default);
    Task<Stream> OpenSnapshotAsync(string storageFileName, CancellationToken cancellationToken = default);
    Task<CameraStreamLease?> OpenStreamAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    IReadOnlyList<CameraProviderDto> GetProviders();
}

public sealed class CameraServiceException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}
