namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>
/// Opt-in retention for a single sanitized Phase 9 demo LocalDB. This is not a
/// general application retention policy and must remain disabled by default.
/// </summary>
public sealed class DemoRetentionOptions
{
    public const string SectionName = "DemoRetention";

    public bool Enabled { get; set; }
    public int InitialDelayMinutes { get; set; } = 5;
    public int IntervalMinutes { get; set; } = 360;
    public int BatchSize { get; set; } = 250;
    public int SensorReadingsDays { get; set; } = 30;
    public int AlertsDays { get; set; } = 90;
    public int RefreshTokensDays { get; set; } = 7;
    public int SystemLogsDays { get; set; } = 14;
    public int IrrigationHistoryDays { get; set; } = 90;
    public int PlantDoctorHistoryDays { get; set; } = 30;
    public int TemporarySnapshotHours { get; set; } = 24;

    public void Validate()
    {
        if (InitialDelayMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Demo retention initial delay must be between 1 minute and 24 hours.");
        if (IntervalMinutes is < 15 or > 1440)
            throw new InvalidOperationException("Demo retention interval must be between 15 minutes and 24 hours.");
        if (BatchSize is < 1 or > 1000)
            throw new InvalidOperationException("Demo retention batch size must be between 1 and 1000 rows per table.");

        ValidateDays(SensorReadingsDays, nameof(SensorReadingsDays));
        ValidateDays(AlertsDays, nameof(AlertsDays));
        ValidateDays(RefreshTokensDays, nameof(RefreshTokensDays));
        ValidateDays(SystemLogsDays, nameof(SystemLogsDays));
        ValidateDays(IrrigationHistoryDays, nameof(IrrigationHistoryDays));
        ValidateDays(PlantDoctorHistoryDays, nameof(PlantDoctorHistoryDays));
        if (TemporarySnapshotHours is < 1 or > 168)
            throw new InvalidOperationException("Temporary snapshot retention must be between 1 hour and 7 days.");
    }

    private static void ValidateDays(int days, string name)
    {
        if (days is < 1 or > 3650)
            throw new InvalidOperationException($"Demo retention {name} must be between 1 and 3650 days.");
    }
}
