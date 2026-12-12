using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Services;

public sealed class PlantDoctorService(IPlantDoctorRepository repository, ICameraService cameras,
    IPlantImageAnalyzer imageAnalyzer, IPlantKnowledgeRetriever knowledge, ILocalPlantModel model, TimeProvider clock,
    ILogger<PlantDoctorService>? logger = null) : IPlantDoctorService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan HistoryWindow = TimeSpan.FromDays(7);
    private const int MaximumActiveProfilesPerOwner = 20;
    private const string OllamaPromptRevision = "plant-doctor-v9";

    public async Task<IReadOnlyList<PlantProfileView>> GetProfilesAsync(Guid ownerId, CancellationToken ct)
    {
        RequireOwner(ownerId);
        return (await repository.GetProfilesAsync(ownerId, ct)).Select(Map).ToArray();
    }

    public async Task<PlantProfileView> CreateProfileAsync(Guid ownerId, PlantProfileInput input, Guid deviceId, CancellationToken ct)
    {
        RequireOwner(ownerId);
        if (!await repository.IsOwnedActiveDeviceAsync(deviceId, ownerId, ct)) throw new PlantDoctorServiceException("DEVICE_NOT_OWNED", "An active device owned by this account is required.", 404);
        var profile = new PlantProfile(ownerId, deviceId, input.Name, input.Species, input.Variety, input.CareNotes,
            input.PreferredTemperatureMinC, input.PreferredTemperatureMaxC, input.PreferredHumidityMinPercent,
            input.PreferredHumidityMaxPercent, clock.GetUtcNow());
        if (!await repository.TryAddProfileWithinQuotaAsync(profile, MaximumActiveProfilesPerOwner, ct))
            throw new PlantDoctorServiceException("PLANT_PROFILE_LIMIT", "This account has reached its active plant profile limit.", 429);
        return Map(profile);
    }

    public async Task<bool> DeleteProfileAsync(Guid ownerId, Guid profileId, CancellationToken ct)
    {
        RequireOwner(ownerId);
        var profile = await repository.GetProfileAsync(profileId, ownerId, ct);
        if (profile is null) return false;
        profile.SoftDelete(clock.GetUtcNow()); await repository.SaveProfileAsync(profile, ct); return true;
    }

    public async Task<PlantProfileView?> UpdateProfileAsync(Guid ownerId, Guid profileId, PlantProfileInput input, CancellationToken ct)
    {
        RequireOwner(ownerId);
        var profile = await repository.GetProfileAsync(profileId, ownerId, ct);
        if (profile is null) return null;
        profile.Update(input.Name, input.Species, input.Variety, input.CareNotes, input.PreferredTemperatureMinC,
            input.PreferredTemperatureMaxC, input.PreferredHumidityMinPercent, input.PreferredHumidityMaxPercent, clock.GetUtcNow());
        await repository.SaveProfileAsync(profile, ct);
        return Map(profile);
    }

    public async Task<PlantScanView> ScanAsync(Guid ownerId, Guid profileId, Guid cameraId, Guid snapshotId, PlantDoctorScanMode mode, CancellationToken ct)
    {
        RequireOwner(ownerId);
        if (!Enum.IsDefined(mode)) throw new PlantDoctorServiceException("INVALID_SCAN_MODE", "Scan mode is invalid.", 400);
        var profile = await RequireProfile(ownerId, profileId, ct);
        var snapshot = await cameras.GetSnapshotAsync(cameraId, snapshotId, ownerId, ct);
        if (snapshot is null || (await cameras.GetAsync(cameraId, ownerId, ct))?.AssociatedDeviceId != profile.DeviceId)
            throw new PlantDoctorServiceException("SNAPSHOT_NOT_OWNED", "Snapshot is not available for this plant profile.", 404);
        var image = await ReadImageAsync(snapshot.Value.StorageFileName, ct);
        var now = clock.GetUtcNow();
        var quality = imageAnalyzer.Analyze(image);
        var readings = await repository.GetRecentReadingsAsync(profile.DeviceId, now - HistoryWindow, 500, ct);
        var evidence = BuildEvidence(readings);
        var telemetryJson = JsonSerializer.Serialize(evidence, Json);
        var rules = EvaluateRules(profile, evidence, now);
        await RefreshAlertsAsync(profile, ownerId, rules, now, ct);
        var previous = await repository.GetRecentScansAsync(profileId, ownerId, 1, ct);
        var changeScore = 1d;
        var noChange = false;
        if (mode == PlantDoctorScanMode.Smart && previous.Count > 0 && previous[0].CameraId == cameraId)
        {
            var priorSnapshot = await cameras.GetSnapshotAsync(cameraId, previous[0].SnapshotId, ownerId, ct);
            if (priorSnapshot is not null)
            {
                var previousBytes = await ReadImageAsync(priorSnapshot.Value.StorageFileName, ct);
                changeScore = imageAnalyzer.Compare(previousBytes, image);
                noChange = changeScore < 0.025 && string.Equals(TelemetryFingerprint(previous[0].TelemetryJson), TelemetryFingerprint(telemetryJson), StringComparison.Ordinal);
            }
        }
        var timer = Stopwatch.StartNew();
        var status = quality.Quality == "Usable" ? PlantDoctorScanStatus.Complete : PlantDoctorScanStatus.RejectedQuality;
        var assessment = Uncertain("No reliable assessment was produced.");
        var sources = knowledge.Retrieve($"{profile.Species} {profile.Name} leaf symptoms watering light {string.Join(' ', evidence.Select(x => x.Type))}");
        if (noChange)
        {
            status = PlantDoctorScanStatus.NoChange;
            assessment = Uncertain("No meaningful image or telemetry change was detected. No new visual inference was run.");
        }
        else if (status == PlantDoctorScanStatus.Complete)
        {
            try
            {
                assessment = await model.AssessImageAsync(ProfileContext(profile), FormatTelemetry(evidence), sources, image, ct);
                ValidateEvidence(assessment, sources, evidence);
                if (assessment.Uncertain) status = PlantDoctorScanStatus.Uncertain;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (LocalModelUnavailableException ex)
            {
                // Adapter exceptions contain only fixed, sanitized reason strings; never log prompts, image data, or model output.
                logger?.LogWarning("Local Plant Doctor inference was rejected: {Reason}", ex.Message);
                status = PlantDoctorScanStatus.Uncertain;
                assessment = Uncertain("Local model was unavailable or its response failed validation. Treat this scan as inconclusive.");
            }
            catch (Exception ex)
            {
                logger?.LogWarning("Local Plant Doctor inference failed with {ExceptionType}.", ex.GetType().Name);
                status = PlantDoctorScanStatus.Uncertain;
                assessment = Uncertain("Local model was unavailable or its response failed validation. Treat this scan as inconclusive.");
            }
        }
        timer.Stop();
        var scan = new PlantDoctorScan(ownerId, profileId, cameraId, snapshotId, mode, status, quality.BlurVariance,
            quality.Brightness, changeScore, assessment.Confidence, quality.Width, quality.Height, quality.Quality,
            assessment.Uncertain, assessment.Summary,
            JsonSerializer.Serialize(assessment.Observations, Json), JsonSerializer.Serialize(assessment.Recommendations, Json),
            JsonSerializer.Serialize(assessment.SourceIds, Json), telemetryJson, model.ModelTag, OllamaPromptRevision,
            (int)Math.Min(timer.ElapsedMilliseconds, 600_000), now);
        await repository.AddScanAsync(scan, ct);
        return Map(scan, quality, assessment, evidence, knowledge.Resolve(assessment.SourceIds));
    }

    public async Task<IReadOnlyList<PlantScanView>> GetScansAsync(Guid ownerId, Guid profileId, CancellationToken ct)
    {
        RequireOwner(ownerId); _ = await RequireProfile(ownerId, profileId, ct);
        var scans = await repository.GetRecentScansAsync(profileId, ownerId, 20, ct);
        return scans.Select(s => new PlantScanView(s.Id, s.ProfileId, s.SnapshotId, s.Mode, s.Status,
            new PlantImageQuality(s.ImageWidth, s.ImageHeight, s.BlurVariance, s.Brightness, s.ImageQualityCode),
            s.ChangeScore, s.Confidence, s.IsUncertain, s.Summary, Deserialize<string[]>(s.ObservationsJson),
            Deserialize<string[]>(s.RecommendationsJson), knowledge.Resolve(Deserialize<string[]>(s.SourceIdsJson)), Deserialize<PlantTelemetryEvidence[]>(s.TelemetryJson), s.CreatedAtUtc, s.DurationMs)).ToArray();
    }

    public async Task<IReadOnlyList<PlantAlertView>> GetAlertsAsync(Guid ownerId, Guid profileId, CancellationToken ct)
    {
        RequireOwner(ownerId); _ = await RequireProfile(ownerId, profileId, ct);
        return (await repository.GetAlertsAsync(profileId, ownerId, 100, ct)).Select(a => new PlantAlertView(a.Id, a.RuleCode, a.Severity, a.Title, a.Evidence, a.ObservedAtUtc, a.ResolvedAtUtc)).ToArray();
    }

    public async Task<bool> ResolveAlertAsync(Guid ownerId, Guid alertId, CancellationToken ct)
    {
        RequireOwner(ownerId); var alert = await repository.GetAlertAsync(alertId, ownerId, ct);
        if (alert is null) return false;
        alert.Resolve(clock.GetUtcNow()); await repository.SaveAlertAsync(alert, ct); return true;
    }

    public async Task<PlantChatView> ChatAsync(Guid ownerId, Guid profileId, string message, CancellationToken ct)
    {
        RequireOwner(ownerId); var profile = await RequireProfile(ownerId, profileId, ct);
        if (string.IsNullOrWhiteSpace(message) || message.Trim().Length > 1500) throw new PlantDoctorServiceException("CHAT_VALIDATION_FAILED", "Message is required and limited to 1500 characters.", 400);
        var now = clock.GetUtcNow();
        var readings = await repository.GetRecentReadingsAsync(profile.DeviceId, now - HistoryWindow, 500, ct);
        var evidence = BuildEvidence(readings);
        var recentScans = await repository.GetRecentScansAsync(profileId, ownerId, 1, ct) ?? Array.Empty<PlantDoctorScan>();
        var latestScan = recentScans.FirstOrDefault();
        var previousVisualEvidence = latestScan is null
            ? string.Empty
            : string.Join(' ', new[] { latestScan.Summary }.Concat(Deserialize<string[]>(latestScan.ObservationsJson)));
        var sources = knowledge.Retrieve($"{profile.Species} {profile.Name} {previousVisualEvidence} {message}");
        PlantModelAssessment result;
        try
        {
            result = await model.ChatAsync(ChatProfileContext(profile, latestScan), FormatTelemetry(evidence), message.Trim(), sources, ct);
            ValidateEvidence(result, sources, evidence);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { result = Uncertain("Local model is unavailable or returned unsupported evidence. Please try later or consult a local plant diagnostic service."); }
        var answer = string.Join("\n", new[] { result.Summary }.Concat(result.Observations.Select(x => "• " + x)).Concat(result.Recommendations.Select(x => "• " + x)));
        var sourceIds = JsonSerializer.Serialize(result.SourceIds, Json);
        var user = new PlantDoctorChatMessage(ownerId, profileId, PlantDoctorChatRole.User, message.Trim(), "[]", false, now);
        var assistant = new PlantDoctorChatMessage(ownerId, profileId, PlantDoctorChatRole.Assistant, answer, sourceIds, result.Uncertain, now.AddTicks(1));
        await repository.AddChatMessagesAsync(user, assistant, ct);
        return new PlantChatView(assistant.Id, "assistant", answer, result.Uncertain, sources.Where(s => result.SourceIds.Contains(s.Id, StringComparer.Ordinal)).ToArray(), assistant.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<PlantChatView>> GetChatAsync(Guid ownerId, Guid profileId, CancellationToken ct)
    {
        RequireOwner(ownerId); _ = await RequireProfile(ownerId, profileId, ct);
        var messages = await repository.GetChatAsync(profileId, ownerId, 40, ct);
        return messages.OrderBy(x => x.CreatedAtUtc).Select(m => new PlantChatView(m.Id, m.Role.ToString().ToLowerInvariant(), m.Content, m.IsUncertain,
            knowledge.Resolve(Deserialize<string[]>(m.SourceIdsJson)), m.CreatedAtUtc)).ToArray();
    }

    private async Task RefreshAlertsAsync(PlantProfile profile, Guid ownerId, IReadOnlyDictionary<string, (PlantDoctorAlertSeverity Severity, string Title, string Evidence)> rules, DateTimeOffset now, CancellationToken ct)
    {
        var current = await repository.GetActiveAlertsAsync(profile.Id, ownerId, ct);
        foreach (var old in current.Where(x => !rules.ContainsKey(x.RuleCode))) { old.Resolve(now); await repository.SaveAlertAsync(old, ct); }
        var open = current.Select(x => x.RuleCode).ToHashSet(StringComparer.Ordinal);
        var additions = rules.Where(x => !open.Contains(x.Key)).Select(x => new PlantDoctorAlert(ownerId, profile.Id, x.Key, x.Value.Severity, x.Value.Title, x.Value.Evidence, now)).ToArray();
        await repository.AddAlertsAsync(additions, ct);
    }

    private static Dictionary<string, (PlantDoctorAlertSeverity Severity, string Title, string Evidence)> EvaluateRules(PlantProfile profile, IReadOnlyList<PlantTelemetryEvidence> evidence, DateTimeOffset now)
    {
        var rules = new Dictionary<string, (PlantDoctorAlertSeverity, string, string)>(StringComparer.Ordinal);
        var latest = evidence.GroupBy(x => x.Type).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RecordedAtUtc).First());
        if (latest.Count == 0 || now - latest.Values.Max(x => x.RecordedAtUtc) > TimeSpan.FromMinutes(20))
            rules["TELEMETRY_STALE"] = (PlantDoctorAlertSeverity.Information, "Cảm biến chưa cập nhật gần đây", "Không có bản ghi cảm biến trong 20 phút gần nhất.");
        if (latest.TryGetValue(SensorType.AirTemperature, out var temperature))
        {
            if (profile.PreferredTemperatureMinC is { } min && temperature.Value < min || profile.PreferredTemperatureMaxC is { } max && temperature.Value > max)
                rules["TEMPERATURE_OUTSIDE_PROFILE"] = (PlantDoctorAlertSeverity.Warning, "Nhiệt độ ngoài khoảng hồ sơ", $"{temperature.Value} {temperature.Unit} lúc {temperature.RecordedAtUtc:O}; khoảng hồ sơ đã nhập.");
        }
        if (latest.TryGetValue(SensorType.AirHumidity, out var humidity))
        {
            if (profile.PreferredHumidityMinPercent is { } min && humidity.Value < min || profile.PreferredHumidityMaxPercent is { } max && humidity.Value > max)
                rules["HUMIDITY_OUTSIDE_PROFILE"] = (PlantDoctorAlertSeverity.Warning, "Độ ẩm không khí ngoài khoảng hồ sơ", $"{humidity.Value} {humidity.Unit} lúc {humidity.RecordedAtUtc:O}; khoảng hồ sơ đã nhập.");
        }
        if (latest.TryGetValue(SensorType.WaterLevel, out var water) && water.Value == 0)
            rules["WATER_LEVEL_LOW"] = (PlantDoctorAlertSeverity.Warning, "Cảm biến báo thiếu nước", $"WaterLevel=0 {water.Unit} lúc {water.RecordedAtUtc:O}. Đây là trạng thái nhị phân từ telemetry; không kích hoạt điều khiển.");
        if (latest.ContainsKey(SensorType.SoilMoisture))
            rules["SOIL_CALIBRATION_UNKNOWN"] = (PlantDoctorAlertSeverity.Information, "Độ ẩm đất chưa được xác minh hiệu chuẩn", "Có số đo SoilMoisture nhưng nguồn lưu trữ không xác nhận trạng thái hiệu chuẩn; không diễn giải thành khuyến nghị tưới.");
        return rules;
    }

    private static IReadOnlyList<PlantTelemetryEvidence> BuildEvidence(IReadOnlyList<SensorReading> readings) => readings
        .GroupBy(x => x.SensorType).Select(g => g.OrderByDescending(x => x.RecordedAtUtc).ThenByDescending(x => x.Id).First())
        .OrderBy(x => x.SensorType).Select(x => new PlantTelemetryEvidence($"sensor:{(byte)x.SensorType}:{x.RecordedAtUtc.ToUnixTimeMilliseconds()}", x.SensorType, x.Value, x.Unit, x.RecordedAtUtc)).ToArray();
    private static string FormatTelemetry(IReadOnlyList<PlantTelemetryEvidence> evidence) => JsonSerializer.Serialize(evidence, Json);
    private static string TelemetryFingerprint(string telemetryJson)
    {
        var evidence = Deserialize<PlantTelemetryEvidence[]>(telemetryJson);
        return JsonSerializer.Serialize(evidence.OrderBy(x => x.Type).Select(x => new { x.Type, x.Value, x.Unit }), Json);
    }
    private static string ProfileContext(PlantProfile p) => $"Name={p.Name}; species={p.Species}; variety={p.Variety}; careNotes={p.CareNotes}; preferredTemperatureC={p.PreferredTemperatureMinC}..{p.PreferredTemperatureMaxC}; preferredHumidityPercent={p.PreferredHumidityMinPercent}..{p.PreferredHumidityMaxPercent}. Soil calibration is unverified; do not derive watering advice from SoilMoisture.";
    private static string ChatProfileContext(PlantProfile profile, PlantDoctorScan? latestScan)
    {
        var context = ProfileContext(profile);
        if (latestScan is null) return context;
        var observations = Deserialize<string[]>(latestScan.ObservationsJson).Take(3);
        return context + $"\nLatest prior visual scan (UTC {latestScan.CreatedAtUtc:O}; status={latestScan.Status}; uncertain={latestScan.IsUncertain}) is model-generated, unverified context, not an image attached to this chat. It records: {latestScan.Summary} {string.Join(" ", observations)}. Describe it only as a prior scan record; do not claim to see the image in this chat or treat the scan as a confirmed diagnosis.";
    }
    private static void ValidateEvidence(PlantModelAssessment assessment, IReadOnlyList<PlantKnowledgeChunk> sources, IReadOnlyList<PlantTelemetryEvidence> telemetry)
    {
        if (assessment.SourceIds.Any(id => sources.All(s => !string.Equals(s.Id, id, StringComparison.Ordinal))) || assessment.TelemetryEvidenceIds.Any(id => telemetry.All(t => !string.Equals(t.Id, id, StringComparison.Ordinal))))
            throw new InvalidDataException("Model cited evidence not provided to the request.");
        if (!assessment.Uncertain && assessment.SourceIds.Count == 0 && assessment.TelemetryEvidenceIds.Count == 0)
            throw new InvalidDataException("A non-uncertain assessment must cite supplied evidence.");
    }
    private async Task<byte[]> ReadImageAsync(string fileName, CancellationToken ct)
    {
        await using var stream = await cameras.OpenSnapshotAsync(fileName, ct);
        if (stream.CanSeek && stream.Length > 5_242_880) throw new InvalidDataException("Snapshot exceeds the image limit.");
        await using var output = new MemoryStream();
        var buffer = new byte[32 * 1024]; int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (output.Length + read > 5_242_880) throw new InvalidDataException("Snapshot exceeds the image limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return output.ToArray();
    }
    private async Task<PlantProfile> RequireProfile(Guid ownerId, Guid profileId, CancellationToken ct) =>
        await repository.GetProfileAsync(profileId, ownerId, ct) ?? throw new PlantDoctorServiceException("PROFILE_NOT_FOUND", "Plant profile was not found.", 404);
    private static PlantModelAssessment Uncertain(string summary) => new(summary, [], [], 0, true, [], []);
    private static T Deserialize<T>(string value) { try { return JsonSerializer.Deserialize<T>(value, Json)!; } catch (JsonException) { return Activator.CreateInstance<T>(); } }
    private static PlantProfileView Map(PlantProfile p) => new(p.Id, p.DeviceId, p.Name, p.Species, p.Variety, p.CareNotes, p.PreferredTemperatureMinC, p.PreferredTemperatureMaxC, p.PreferredHumidityMinPercent, p.PreferredHumidityMaxPercent, p.CreatedAtUtc);
    private static PlantScanView Map(PlantDoctorScan s, PlantImageQuality q, PlantModelAssessment a, IReadOnlyList<PlantTelemetryEvidence> telemetry, IReadOnlyList<PlantKnowledgeChunk> sources) => new(s.Id, s.ProfileId, s.SnapshotId, s.Mode, s.Status, q, s.ChangeScore, s.Confidence, s.IsUncertain, s.Summary, a.Observations, a.Recommendations, sources, telemetry, s.CreatedAtUtc, s.DurationMs);
    private static void RequireOwner(Guid ownerId) { if (ownerId == Guid.Empty) throw new PlantDoctorServiceException("UNAUTHENTICATED", "Authentication is required.", 401); }
}

public sealed class PlantDoctorServiceException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}
