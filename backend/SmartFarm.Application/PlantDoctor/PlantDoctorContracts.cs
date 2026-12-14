using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.PlantDoctor;

public sealed class LocalModelUnavailableException(string message) : Exception(message);

public sealed record PlantProfileInput(string Name, string Species, string? Variety, string? CareNotes,
    decimal? PreferredTemperatureMinC, decimal? PreferredTemperatureMaxC,
    decimal? PreferredHumidityMinPercent, decimal? PreferredHumidityMaxPercent);
public sealed record PlantProfileView(Guid Id, Guid DeviceId, string Name, string Species, string? Variety,
    string? CareNotes, decimal? PreferredTemperatureMinC, decimal? PreferredTemperatureMaxC,
    decimal? PreferredHumidityMinPercent, decimal? PreferredHumidityMaxPercent, DateTimeOffset CreatedAtUtc);
public sealed record PlantTelemetryEvidence(string Id, SensorType Type, decimal Value, string Unit, DateTimeOffset RecordedAtUtc);
public sealed record PlantImageQuality(int Width, int Height, double BlurVariance, double Brightness, string Quality);
public sealed record PlantKnowledgeChunk(string Id, string Title, string Text, string Url);
public sealed record PlantModelAssessment(string Summary, IReadOnlyList<string> Observations, IReadOnlyList<string> Recommendations,
    double Confidence, bool Uncertain, IReadOnlyList<string> SourceIds, IReadOnlyList<string> TelemetryEvidenceIds);
public sealed record PlantScanView(Guid Id, Guid ProfileId, Guid SnapshotId, PlantDoctorScanMode Mode,
    PlantDoctorScanStatus Status, PlantImageQuality ImageQuality, double ChangeScore, double? Confidence,
    bool Uncertain, string Summary, IReadOnlyList<string> Observations, IReadOnlyList<string> Recommendations,
    IReadOnlyList<PlantKnowledgeChunk> Sources, IReadOnlyList<PlantTelemetryEvidence> Telemetry, DateTimeOffset CreatedAtUtc,
    int DurationMs);
public sealed record PlantAlertView(Guid Id, string RuleCode, PlantDoctorAlertSeverity Severity, string Title,
    string Evidence, DateTimeOffset ObservedAtUtc, DateTimeOffset? ResolvedAtUtc);
public sealed record PlantChatInput(string Message);
public sealed record PlantChatView(Guid Id, string Role, string Content, bool Uncertain, IReadOnlyList<PlantKnowledgeChunk> Sources, DateTimeOffset CreatedAtUtc);

public interface IPlantDoctorRepository
{
    Task<bool> IsOwnedActiveDeviceAsync(Guid deviceId, Guid ownerId, CancellationToken ct);
    Task<bool> TryAddProfileWithinQuotaAsync(PlantProfile profile, int maximumActiveProfiles, CancellationToken ct);
    Task<PlantProfile?> GetProfileAsync(Guid profileId, Guid ownerId, CancellationToken ct);
    Task<IReadOnlyList<PlantProfile>> GetProfilesAsync(Guid ownerId, CancellationToken ct);
    Task SaveProfileAsync(PlantProfile profile, CancellationToken ct);
    Task<IReadOnlyList<SensorReading>> GetRecentReadingsAsync(Guid deviceId, DateTimeOffset sinceUtc, int take, CancellationToken ct);
    Task<IReadOnlyList<PlantDoctorScan>> GetRecentScansAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct);
    Task AddScanAsync(PlantDoctorScan scan, CancellationToken ct);
    Task<IReadOnlyList<PlantDoctorAlert>> GetAlertsAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct);
    Task<IReadOnlyList<PlantDoctorAlert>> GetActiveAlertsAsync(Guid profileId, Guid ownerId, CancellationToken ct);
    Task AddAlertsAsync(IReadOnlyList<PlantDoctorAlert> alerts, CancellationToken ct);
    Task<PlantDoctorAlert?> GetAlertAsync(Guid alertId, Guid ownerId, CancellationToken ct);
    Task SaveAlertAsync(PlantDoctorAlert alert, CancellationToken ct);
    Task<IReadOnlyList<PlantDoctorChatMessage>> GetChatAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct);
    Task AddChatMessagesAsync(PlantDoctorChatMessage user, PlantDoctorChatMessage assistant, CancellationToken ct);
}

public interface IPlantImageAnalyzer
{
    PlantImageQuality Analyze(ReadOnlySpan<byte> imageBytes);
    double Compare(ReadOnlySpan<byte> previousImage, ReadOnlySpan<byte> currentImage);
}

public interface IPlantKnowledgeRetriever
{
    IReadOnlyList<PlantKnowledgeChunk> Retrieve(string query, int take = 4);
    IReadOnlyList<PlantKnowledgeChunk> Resolve(IReadOnlyCollection<string> sourceIds);
}

public interface ILocalPlantModel
{
    string ModelTag { get; }
    Task<PlantModelAssessment> AssessImageAsync(string profileContext, string telemetryContext,
        IReadOnlyList<PlantKnowledgeChunk> sources, ReadOnlyMemory<byte> jpeg, CancellationToken ct);
    Task<PlantModelAssessment> ChatAsync(string profileContext, string telemetryContext, string userMessage,
        IReadOnlyList<PlantKnowledgeChunk> sources, CancellationToken ct);
}

public interface IPlantDoctorService
{
    Task<IReadOnlyList<PlantProfileView>> GetProfilesAsync(Guid ownerId, CancellationToken ct);
    Task<PlantProfileView> CreateProfileAsync(Guid ownerId, PlantProfileInput input, Guid deviceId, CancellationToken ct);
    Task<PlantProfileView?> UpdateProfileAsync(Guid ownerId, Guid profileId, PlantProfileInput input, CancellationToken ct);
    Task<bool> DeleteProfileAsync(Guid ownerId, Guid profileId, CancellationToken ct);
    Task<PlantScanView> ScanAsync(Guid ownerId, Guid profileId, Guid cameraId, Guid snapshotId, PlantDoctorScanMode mode, CancellationToken ct);
    Task<IReadOnlyList<PlantScanView>> GetScansAsync(Guid ownerId, Guid profileId, CancellationToken ct);
    Task<IReadOnlyList<PlantAlertView>> GetAlertsAsync(Guid ownerId, Guid profileId, CancellationToken ct);
    Task<bool> ResolveAlertAsync(Guid ownerId, Guid alertId, CancellationToken ct);
    Task<PlantChatView> ChatAsync(Guid ownerId, Guid profileId, string message, CancellationToken ct);
    Task<IReadOnlyList<PlantChatView>> GetChatAsync(Guid ownerId, Guid profileId, CancellationToken ct);
}
