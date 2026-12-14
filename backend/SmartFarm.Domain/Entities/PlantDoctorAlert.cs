namespace SmartFarm.Domain.Entities;

public enum PlantDoctorAlertSeverity : byte { Information = 1, Warning = 2 }

/// <summary>Rule-derived informational alert. It has no control/actuator side effects.</summary>
public sealed class PlantDoctorAlert
{
    private PlantDoctorAlert() { }
    public PlantDoctorAlert(Guid ownerId, Guid profileId, string ruleCode, PlantDoctorAlertSeverity severity,
        string title, string evidence, DateTimeOffset observedAtUtc)
    {
        if (ownerId == Guid.Empty || profileId == Guid.Empty) throw new ArgumentException("Owner and profile are required.");
        if (observedAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must be UTC.");
        if (string.IsNullOrWhiteSpace(ruleCode) || ruleCode.Length > 60) throw new ArgumentException("Rule code is required.");
        Id = Guid.NewGuid(); OwnerId = ownerId; ProfileId = profileId; RuleCode = ruleCode; Severity = severity;
        Title = Required(title, 160); Evidence = Required(evidence, 1000); ObservedAtUtc = observedAtUtc;
    }
    public Guid Id { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid ProfileId { get; private set; }
    public string RuleCode { get; private set; } = string.Empty;
    public PlantDoctorAlertSeverity Severity { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Evidence { get; private set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; private set; }
    public DateTimeOffset? ResolvedAtUtc { get; private set; }
    public bool IsResolved => ResolvedAtUtc.HasValue;
    public void Resolve(DateTimeOffset nowUtc)
    {
        if (nowUtc.Offset != TimeSpan.Zero || nowUtc < ObservedAtUtc) throw new ArgumentException("Resolution timestamp must be UTC and not earlier than alert.");
        ResolvedAtUtc ??= nowUtc;
    }
    private static string Required(string? value, int max) { var text = value?.Trim(); if (string.IsNullOrWhiteSpace(text) || text.Length > max) throw new ArgumentException($"Text is required and limited to {max} characters."); return text; }
}
