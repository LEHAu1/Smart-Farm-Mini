namespace SmartFarm.Domain.Entities;

/// <summary>Owner-scoped plant identity and care context. Soil ranges are informational and require a calibrated sensor.</summary>
public sealed class PlantProfile
{
    private PlantProfile() { }

    public PlantProfile(Guid ownerId, Guid deviceId, string name, string species, string? variety,
        string? careNotes, decimal? preferredTemperatureMinC, decimal? preferredTemperatureMaxC,
        decimal? preferredHumidityMinPercent, decimal? preferredHumidityMaxPercent, DateTimeOffset nowUtc)
    {
        if (ownerId == Guid.Empty || deviceId == Guid.Empty) throw new ArgumentException("Owner and device are required.");
        ValidateUtc(nowUtc);
        Id = Guid.NewGuid(); OwnerId = ownerId; DeviceId = deviceId;
        Name = Required(name, 80, nameof(name)); Species = Required(species, 120, nameof(species));
        Variety = Optional(variety, 80); CareNotes = Optional(careNotes, 2000);
        ValidateRange(preferredTemperatureMinC, preferredTemperatureMaxC, -20, 60, "temperature");
        ValidateRange(preferredHumidityMinPercent, preferredHumidityMaxPercent, 0, 100, "humidity");
        PreferredTemperatureMinC = preferredTemperatureMinC; PreferredTemperatureMaxC = preferredTemperatureMaxC;
        PreferredHumidityMinPercent = preferredHumidityMinPercent; PreferredHumidityMaxPercent = preferredHumidityMaxPercent;
        CreatedAtUtc = UpdatedAtUtc = nowUtc;
    }

    public Guid Id { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid DeviceId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Species { get; private set; } = string.Empty;
    public string? Variety { get; private set; }
    public string? CareNotes { get; private set; }
    public decimal? PreferredTemperatureMinC { get; private set; }
    public decimal? PreferredTemperatureMaxC { get; private set; }
    public decimal? PreferredHumidityMinPercent { get; private set; }
    public decimal? PreferredHumidityMaxPercent { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }

    public void Update(string name, string species, string? variety, string? careNotes,
        decimal? temperatureMinC, decimal? temperatureMaxC, decimal? humidityMinPercent, decimal? humidityMaxPercent,
        DateTimeOffset nowUtc)
    {
        ValidateUtc(nowUtc);
        if (nowUtc < UpdatedAtUtc) throw new ArgumentException("Update time cannot move backwards.");
        ValidateRange(temperatureMinC, temperatureMaxC, -20, 60, "temperature");
        ValidateRange(humidityMinPercent, humidityMaxPercent, 0, 100, "humidity");
        Name = Required(name, 80, nameof(name)); Species = Required(species, 120, nameof(species));
        Variety = Optional(variety, 80); CareNotes = Optional(careNotes, 2000);
        PreferredTemperatureMinC = temperatureMinC; PreferredTemperatureMaxC = temperatureMaxC;
        PreferredHumidityMinPercent = humidityMinPercent; PreferredHumidityMaxPercent = humidityMaxPercent;
        UpdatedAtUtc = nowUtc;
    }

    public void SoftDelete(DateTimeOffset nowUtc)
    {
        ValidateUtc(nowUtc);
        if (nowUtc < UpdatedAtUtc) throw new ArgumentException("Update time cannot move backwards.");
        IsDeleted = true; UpdatedAtUtc = nowUtc;
    }

    private static string Required(string value, int max, string name)
    {
        var result = value?.Trim();
        if (string.IsNullOrWhiteSpace(result) || result.Length > max) throw new ArgumentException($"{name} is required and limited to {max} characters.", name);
        return result;
    }
    private static string? Optional(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var result = value.Trim();
        if (result.Length > max) throw new ArgumentException($"Text is limited to {max} characters.");
        return result;
    }
    private static void ValidateRange(decimal? min, decimal? max, decimal allowedMin, decimal allowedMax, string label)
    {
        if (min.HasValue != max.HasValue || (min.HasValue && (min < allowedMin || max > allowedMax || min >= max)))
            throw new ArgumentOutOfRangeException(label, $"Provide a valid {label} range or leave both values empty.");
    }
    private static void ValidateUtc(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must use UTC offset (+00:00).");
    }
}
