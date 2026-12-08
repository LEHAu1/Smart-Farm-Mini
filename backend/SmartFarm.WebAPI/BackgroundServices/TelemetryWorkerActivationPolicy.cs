using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartFarm.Application.Common.Configurations;

namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>
/// Binds telemetry-only worker options without allowing malformed enable flags to
/// activate a writer. Development requires a separate global opt-in and a per-worker
/// opt-in; both are false unless explicitly configured.
/// </summary>
public static class TelemetryWorkerActivationPolicy
{
    public const string DevelopmentOptInKey = "RuntimeWorkers:EnableInDevelopment";

    public static void Configure(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.Configure<AlertEngineOptions>(options =>
        {
            var section = configuration.GetSection(AlertEngineOptions.SectionName);
            options.Enabled = ResolveEnabled(configuration, environment, AlertEngineOptions.SectionName);
            options.EvaluationIntervalSeconds = ReadInt(section["EvaluationIntervalSeconds"], options.EvaluationIntervalSeconds);
            options.LowWaterDebounceSeconds = ReadInt(section["LowWaterDebounceSeconds"], options.LowWaterDebounceSeconds);
            options.StaleAfterSeconds = ReadInt(section["StaleAfterSeconds"], options.StaleAfterSeconds);
            options.DevicePageSize = ReadInt(section["DevicePageSize"], options.DevicePageSize);
            options.MaxReadingsPerDevice = ReadInt(section["MaxReadingsPerDevice"], options.MaxReadingsPerDevice);
        });

        services.Configure<HourlySensorAggregationOptions>(options =>
        {
            var section = configuration.GetSection(HourlySensorAggregationOptions.SectionName);
            options.Enabled = ResolveEnabled(configuration, environment, HourlySensorAggregationOptions.SectionName);
            options.BackfillDays = ReadInt(section["BackfillDays"], options.BackfillDays);
            options.BatchHours = ReadInt(section["BatchHours"], options.BatchHours);
            options.LateArrivalWindowHours = ReadInt(section["LateArrivalWindowHours"], options.LateArrivalWindowHours);
            options.RecomputeIntervalMinutes = ReadInt(section["RecomputeIntervalMinutes"], options.RecomputeIntervalMinutes);
        });
    }

    public static bool ResolveEnabled(
        IConfiguration configuration,
        IHostEnvironment environment,
        string sectionName)
    {
        if (!TryReadEnabled(configuration[$"{sectionName}:Enabled"], out var workerEnabled) || !workerEnabled)
            return false;

        if (!environment.IsDevelopment())
            return true;

        return TryReadEnabled(configuration[DevelopmentOptInKey], out var developmentOptIn)
            && developmentOptIn;
    }

    private static bool TryReadEnabled(string? value, out bool enabled) =>
        bool.TryParse(value, out enabled);

    private static int ReadInt(string? value, int defaultValue) =>
        int.TryParse(value, out var parsed) ? parsed : defaultValue;
}
