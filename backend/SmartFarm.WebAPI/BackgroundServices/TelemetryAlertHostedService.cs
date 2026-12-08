using Microsoft.Extensions.Options;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Infrastructure.Mqtt;

namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>
/// Opt-in, bounded alert evaluation. This worker only reads telemetry and updates alert
/// records; it has no MQTT publisher or command service dependency.
/// </summary>
public sealed class TelemetryAlertHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AlertEngineOptions _options;
    private readonly MqttBrokerSettings _mqttSettings;
    private readonly TelemetryWorkerRuntimeState _runtimeState;
    private readonly ILogger<TelemetryAlertHostedService> _logger;

    public TelemetryAlertHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<AlertEngineOptions> options,
        IOptions<MqttBrokerSettings> mqttSettings,
        TelemetryWorkerRuntimeState runtimeState,
        ILogger<TelemetryAlertHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _mqttSettings = mqttSettings.Value;
        _runtimeState = runtimeState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "Disabled");
            _logger.LogInformation("Telemetry alert evaluation is disabled.");
            return;
        }

        _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "CheckingSchema");
        TelemetryWorkerSchemaCheck schemaCheck;
        try
        {
            await using var schemaScope = _scopeFactory.CreateAsyncScope();
            var schemaGuard = schemaScope.ServiceProvider.GetRequiredService<ITelemetryWorkerSchemaGuard>();
            schemaCheck = await schemaGuard.CheckAsync(TelemetryWorkerRuntimeState.AlertWorker, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "Stopped");
            return;
        }
        catch
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "SchemaCheckFailed");
            _logger.LogWarning("Telemetry alert evaluation remains inactive because schema compatibility could not be verified.");
            return;
        }

        if (!schemaCheck.IsCompatible)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "BlockedBySchema");
            _logger.LogWarning(
                "Telemetry alert evaluation remains inactive; {MissingMigrationCount} required migration records and {MissingSchemaRequirementCount} schema requirements are missing.",
                schemaCheck.MissingMigrations.Count,
                schemaCheck.MissingSchemaRequirements.Count);
            return;
        }

        _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "Enabled");

        var interval = TimeSpan.FromSeconds(_options.SafeEvaluationIntervalSeconds);
        var pageNumber = 1;
        _logger.LogInformation(
            "Telemetry alert evaluation enabled with {IntervalSeconds}s interval and {PageSize} devices per scan.",
            interval.TotalSeconds, _options.SafeDevicePageSize);

        while (!stoppingToken.IsCancellationRequested)
        {
            var cycleSucceeded = false;
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var evaluator = scope.ServiceProvider.GetRequiredService<IAlertEvaluationService>();
                var totalDevices = await evaluator.EvaluatePageAsync(
                    pageNumber,
                    _options.SafeDevicePageSize,
                    _mqttSettings.DeviceOfflineAfterSeconds,
                    stoppingToken);

                var pageCount = Math.Max(1,
                    (int)Math.Ceiling(totalDevices / (double)_options.SafeDevicePageSize));
                pageNumber = pageNumber >= pageCount ? 1 : pageNumber + 1;
                cycleSucceeded = true;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "RuntimeError");
                _logger.LogError("Telemetry alert evaluation cycle failed; exception details are omitted.");
            }

            if (cycleSucceeded && !stoppingToken.IsCancellationRequested)
                _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AlertWorker, "Enabled");

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
