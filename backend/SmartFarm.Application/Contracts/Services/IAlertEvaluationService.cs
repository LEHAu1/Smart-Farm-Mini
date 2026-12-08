namespace SmartFarm.Application.Contracts.Services;

public interface IAlertEvaluationService
{
    /// <summary>Evaluates one bounded device page and returns the total device count.</summary>
    Task<int> EvaluatePageAsync(
        int pageNumber,
        int pageSize,
        int deviceOfflineAfterSeconds,
        CancellationToken cancellationToken = default);
}
