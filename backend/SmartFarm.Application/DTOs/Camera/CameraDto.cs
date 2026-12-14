namespace SmartFarm.Application.DTOs.Camera;

using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

public sealed record CameraDto(
    Guid Id,
    Guid OwnerId,
    Guid? AssociatedDeviceId,
    string DisplayName,
    string ProviderKey,
    string ProviderType,
    bool IsEnabled,
    string ConnectionStatus,
    DateTimeOffset? LastSuccessfulContactUtc,
    DateTimeOffset? LatestSnapshotAtUtc);

public sealed record CameraProviderDto(string ProviderKey, string DisplayName, string ProviderType, bool SupportsSnapshot, bool SupportsStream);

public sealed record CameraSnapshotDto(Guid Id, Guid CameraId, long ByteLength, DateTimeOffset CreatedAtUtc, string CaptureSource);

public sealed record CameraStatusDto(Guid CameraId, string ConnectionStatus, DateTimeOffset? LastSuccessfulContactUtc, DateTimeOffset CheckedAtUtc);

public sealed record CameraCreateRequest(
    [param: Required, StringLength(120, MinimumLength = 1)] string DisplayName,
    [param: Required, StringLength(80, MinimumLength = 1), RegularExpression("^[a-zA-Z0-9_-]+$")] string ProviderKey,
    Guid? AssociatedDeviceId);

public sealed record CameraUpdateRequest(
    [param: Required, StringLength(120, MinimumLength = 1)] string DisplayName,
    [param: Required, StringLength(80, MinimumLength = 1), RegularExpression("^[a-zA-Z0-9_-]+$")] string ProviderKey,
    Guid? AssociatedDeviceId,
    bool IsEnabled);
