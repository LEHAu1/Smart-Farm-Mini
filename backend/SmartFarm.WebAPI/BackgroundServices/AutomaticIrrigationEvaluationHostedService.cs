using Microsoft.Extensions.DependencyInjection;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Services;

namespace SmartFarm.WebAPI.BackgroundServices;

public sealed class AutomaticIrrigationEvaluationHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AutomaticIrrigationOptions _options;
    private readonly ILogger<AutomaticIrrigationEvaluationHostedService> _logger;
    private DateTimeOffset _lastPurgeUtc = DateTimeOffset.MinValue;

    public AutomaticIrrigationEvaluationHostedService(IServiceScopeFactory scopeFactory,
        AutomaticIrrigationOptions options, ILogger<AutomaticIrrigationEvaluationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EvaluationEnabled)
        {
            _logger.LogInformation("Automatic irrigation evaluator is disabled; no rules will be evaluated.");
            return;
        }
        if (!_options.DryRun)
        {
            _logger.LogError("Automatic irrigation requires DryRun=true. Worker stopped fail-closed; no rules were evaluated.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(_options.EvaluationIntervalSeconds, 10, 3600));
        using var timer = new PeriodicTimer(interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var evaluator = scope.ServiceProvider.GetRequiredService<IAutomaticIrrigationEvaluationService>();
                var saved = await evaluator.EvaluateBatchAsync(stoppingToken);
                _logger.LogDebug("Automatic irrigation dry-run cycle completed; {SavedCount} evaluation records saved.", saved);
                var now = DateTimeOffset.UtcNow;
                if (now - _lastPurgeUtc >= TimeSpan.FromHours(24))
                {
                    var deleted = await evaluator.PurgeExpiredHistoryAsync(stoppingToken);
                    _lastPurgeUtc = now;
                    if (deleted > 0) _logger.LogInformation("Purged {Count} expired dry-run evaluation records.", deleted);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Automatic irrigation dry-run evaluation cycle failed; the next scheduled cycle will retry.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
