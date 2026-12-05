using SmartFarm.Domain.Enums;

namespace SmartFarm.Domain.Entities;

public sealed class Camera
{
    private Camera() { }

    public Camera(Guid ownerId, string displayName, string providerKey, Guid? associatedDeviceId, DateTimeOffset createdAtUtc)
    {
        if (ownerId == Guid.Empty) throw new ArgumentException("Owner ID is required.", nameof(ownerId));
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Display name is required.", nameof(displayName));
        if (string.IsNullOrWhiteSpace(providerKey)) throw new ArgumentException("Provider key is required.", nameof(providerKey));
        ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        if (associatedDeviceId == Guid.Empty) throw new ArgumentException("Associated device ID cannot be empty.", nameof(associatedDeviceId));

        Id = Guid.NewGuid();
        OwnerId = ownerId;
        DisplayName = NormalizeName(displayName);
        ProviderKey = NormalizeKey(providerKey);
        AssociatedDeviceId = associatedDeviceId;
        CreatedAtUtc = UpdatedAtUtc = createdAtUtc;
        ConnectionStatus = CameraConnectionStatus.Disabled;
    }

    public Guid Id { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid? AssociatedDeviceId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string ProviderKey { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; }
    public CameraConnectionStatus ConnectionStatus { get; private set; }
    public DateTimeOffset? LastSuccessfulContactUtc { get; private set; }
    public DateTimeOffset? LatestSnapshotAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }

    public void Update(string displayName, string providerKey, Guid? associatedDeviceId, bool isEnabled, DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Display name is required.", nameof(displayName));
        if (string.IsNullOrWhiteSpace(providerKey)) throw new ArgumentException("Provider key is required.", nameof(providerKey));
        if (associatedDeviceId == Guid.Empty) throw new ArgumentException("Associated device ID cannot be empty.", nameof(associatedDeviceId));
        ValidateUpdateUtc(updatedAtUtc);
        DisplayName = NormalizeName(displayName);
        ProviderKey = NormalizeKey(providerKey);
        AssociatedDeviceId = associatedDeviceId;
        IsEnabled = isEnabled;
        ConnectionStatus = isEnabled ? CameraConnectionStatus.Unknown : CameraConnectionStatus.Disabled;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void RecordStatus(CameraConnectionStatus status, DateTimeOffset checkedAtUtc)
    {
        if (status is CameraConnectionStatus.Disabled or CameraConnectionStatus.Unconfigured)
            throw new ArgumentOutOfRangeException(nameof(status));
        ValidateUpdateUtc(checkedAtUtc);
        ConnectionStatus = IsEnabled ? status : CameraConnectionStatus.Disabled;
        if (IsEnabled && status == CameraConnectionStatus.Online) LastSuccessfulContactUtc = checkedAtUtc;
        UpdatedAtUtc = checkedAtUtc;
    }

    public void RecordSnapshot(DateTimeOffset capturedAtUtc)
    {
        ValidateUpdateUtc(capturedAtUtc);
        if (!IsEnabled) throw new InvalidOperationException("Disabled cameras cannot capture snapshots.");
        LatestSnapshotAtUtc = capturedAtUtc;
        LastSuccessfulContactUtc = capturedAtUtc;
        ConnectionStatus = CameraConnectionStatus.Online;
        UpdatedAtUtc = capturedAtUtc;
    }

    public void SoftDelete(DateTimeOffset deletedAtUtc)
    {
        ValidateUpdateUtc(deletedAtUtc);
        IsDeleted = true;
        IsEnabled = false;
        ConnectionStatus = CameraConnectionStatus.Disabled;
        UpdatedAtUtc = deletedAtUtc;
    }

    private void ValidateUpdateUtc(DateTimeOffset value)
    {
        ValidateUtc(value, nameof(value));
        if (value < CreatedAtUtc || value < UpdatedAtUtc) throw new ArgumentException("Update time cannot move backwards.", nameof(value));
    }
    private static string NormalizeName(string value) => value.Trim();
    private static string NormalizeKey(string value) => value.Trim().ToLowerInvariant();
    private static void ValidateUtc(DateTimeOffset value, string name)
    {
        if (value.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must use UTC offset (+00:00).", name);
    }
}
