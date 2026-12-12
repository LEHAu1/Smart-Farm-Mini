namespace SmartFarm.Domain.Entities;

public enum PlantDoctorScanMode : byte { Manual = 1, Smart = 2 }
public enum PlantDoctorScanStatus : byte { Complete = 1, NoChange = 2, RejectedQuality = 3, Uncertain = 4 }

/// <summary>Immutable, owner-scoped record of a local visual/telemetry assessment.</summary>
public sealed class PlantDoctorScan
{
    private PlantDoctorScan() { }
    public PlantDoctorScan(Guid ownerId, Guid profileId, Guid cameraId, Guid snapshotId, PlantDoctorScanMode mode,
        PlantDoctorScanStatus status, double blurVariance, double brightness, double changeScore, double? confidence,
        int imageWidth, int imageHeight, string imageQualityCode,
        bool uncertain, string summary, string observationsJson, string recommendationsJson, string sourceIdsJson,
        string telemetryJson, string modelTag, string promptRevision, int durationMs, DateTimeOffset createdAtUtc)
    {
        if (ownerId == Guid.Empty || profileId == Guid.Empty || cameraId == Guid.Empty || snapshotId == Guid.Empty) throw new ArgumentException("Owner, profile, camera and snapshot are required.");
        if (createdAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must be UTC.");
        if (!Enum.IsDefined(mode) || !Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (!double.IsFinite(blurVariance) || blurVariance < 0 || !double.IsFinite(brightness) || brightness is < 0 or > 255 || !double.IsFinite(changeScore) || changeScore is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(blurVariance));
        if (confidence is { } c && (!double.IsFinite(c) || c is < 0 or > 1)) throw new ArgumentOutOfRangeException(nameof(confidence));
        if (imageWidth is < 0 or > 12000 || imageHeight is < 0 or > 12000) throw new ArgumentOutOfRangeException(nameof(imageWidth));
        Id = Guid.NewGuid(); OwnerId = ownerId; ProfileId = profileId; CameraId = cameraId; SnapshotId = snapshotId; Mode = mode; Status = status;
        BlurVariance = blurVariance; Brightness = brightness; ChangeScore = changeScore; Confidence = confidence; IsUncertain = uncertain;
        ImageWidth = imageWidth; ImageHeight = imageHeight; ImageQualityCode = Limit(imageQualityCode, 24);
        Summary = Limit(summary, 1000); ObservationsJson = Limit(observationsJson, 8000); RecommendationsJson = Limit(recommendationsJson, 8000);
        SourceIdsJson = Limit(sourceIdsJson, 2000); TelemetryJson = Limit(telemetryJson, 8000); ModelTag = Limit(modelTag, 100); PromptRevision = Limit(promptRevision, 50);
        DurationMs = Math.Clamp(durationMs, 0, 600_000); CreatedAtUtc = createdAtUtc;
    }
    public Guid Id { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid ProfileId { get; private set; }
    public Guid CameraId { get; private set; }
    public Guid SnapshotId { get; private set; }
    public PlantDoctorScanMode Mode { get; private set; }
    public PlantDoctorScanStatus Status { get; private set; }
    public double BlurVariance { get; private set; }
    public double Brightness { get; private set; }
    public double ChangeScore { get; private set; }
    public double? Confidence { get; private set; }
    public int ImageWidth { get; private set; }
    public int ImageHeight { get; private set; }
    public string ImageQualityCode { get; private set; } = string.Empty;
    public bool IsUncertain { get; private set; }
    public string Summary { get; private set; } = string.Empty;
    public string ObservationsJson { get; private set; } = "[]";
    public string RecommendationsJson { get; private set; } = "[]";
    public string SourceIdsJson { get; private set; } = "[]";
    public string TelemetryJson { get; private set; } = "[]";
    public string ModelTag { get; private set; } = string.Empty;
    public string PromptRevision { get; private set; } = string.Empty;
    public int DurationMs { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    private static string Limit(string? value, int max) { value ??= string.Empty; if (value.Length > max) throw new ArgumentException($"Value exceeds {max} characters."); return value; }
}
