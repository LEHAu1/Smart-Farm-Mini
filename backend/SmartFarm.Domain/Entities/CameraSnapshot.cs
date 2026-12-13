namespace SmartFarm.Domain.Entities;

public sealed class CameraSnapshot
{
    private CameraSnapshot() { }

    public CameraSnapshot(Guid cameraId, string storageFileName, long byteLength, DateTimeOffset createdAtUtc,
        CameraSnapshotCaptureSource captureSource = CameraSnapshotCaptureSource.ProviderCapture)
    {
        if (cameraId == Guid.Empty) throw new ArgumentException("Camera ID is required.", nameof(cameraId));
        if (string.IsNullOrWhiteSpace(storageFileName) || Path.GetFileName(storageFileName) != storageFileName)
            throw new ArgumentException("A generated file name is required.", nameof(storageFileName));
        if (byteLength is <= 0 or > 5_242_880) throw new ArgumentOutOfRangeException(nameof(byteLength));
        if (createdAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must be UTC.", nameof(createdAtUtc));
        if (!Enum.IsDefined(captureSource)) throw new ArgumentOutOfRangeException(nameof(captureSource));
        Id = Guid.NewGuid();
        CameraId = cameraId;
        StorageFileName = storageFileName;
        ByteLength = byteLength;
        CreatedAtUtc = createdAtUtc;
        CaptureSource = captureSource;
    }

    public Guid Id { get; private set; }
    public Guid CameraId { get; private set; }
    public string StorageFileName { get; private set; } = string.Empty;
    public long ByteLength { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public CameraSnapshotCaptureSource CaptureSource { get; private set; }
}

public enum CameraSnapshotCaptureSource : byte
{
    ProviderCapture = 0,
    ScreenCapture = 1
}
