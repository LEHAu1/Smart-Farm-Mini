namespace SmartFarm.Application.DTOs.Irrigation;

public sealed record StartManualIrrigationRequest(Guid IdempotencyKey, int DurationSeconds);

public sealed record StopManualIrrigationRequest(Guid IdempotencyKey);

public sealed record ManualIrrigationOperationDto(
    Guid SessionId,
    Guid DeviceId,
    Guid CommandId,
    string CommandAction,
    string CommandStatus,
    string SessionStatus,
    int RequestedDurationSeconds,
    DateTimeOffset CommandExpiresAtUtc,
    bool DeviceReportedCompleted,
    bool PhysicalCompletionVerified,
    string StatusMessage);

public sealed class ManualIrrigationException : Exception
{
    public ManualIrrigationException(string code, string message, int statusCode)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string Code { get; }
    public int StatusCode { get; }
}

public sealed class ManualIrrigationConcurrencyException : Exception
{
    public ManualIrrigationConcurrencyException(string message, Exception innerException) : base(message, innerException) { }
}
