namespace SmartFarm.Application.Contracts.Services;

public sealed record AutomaticIrrigationRuleCursorPosition(DateTimeOffset UpdatedAtUtc, Guid RuleId);

/// <summary>Process-local round-robin cursor shared by scoped evaluation services.</summary>
public sealed class AutomaticIrrigationRuleCursor
{
    private readonly object _sync = new();
    private AutomaticIrrigationRuleCursorPosition? _position;

    public AutomaticIrrigationRuleCursorPosition? Read()
    {
        lock (_sync) return _position;
    }

    public void Advance(AutomaticIrrigationRuleCursorPosition position)
    {
        ArgumentNullException.ThrowIfNull(position);
        lock (_sync) _position = position;
    }
}
