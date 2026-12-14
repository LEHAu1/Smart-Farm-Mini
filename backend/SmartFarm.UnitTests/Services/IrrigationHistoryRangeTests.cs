using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;

namespace SmartFarm.UnitTests.Services;

public sealed class IrrigationHistoryRangeTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-12-09T17:00:00Z");

    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    public async Task InvalidExclusiveRangesDoNotQueryRepository(int endDays, bool bothBounds)
    {
        var logs = new Mock<IIrrigationLogRepository>(MockBehavior.Strict);
        var service = Service(logs);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetLogsPagedAsync(null, null, null, 1, 20,
            fromUtc: Start, toUtc: bothBounds ? Start.AddDays(1) : null, toExclusiveUtc: Start.AddDays(endDays)));
        logs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReversedLegacyRangeIsRejectedWithoutQuery()
    {
        var logs = new Mock<IIrrigationLogRepository>(MockBehavior.Strict);
        await Assert.ThrowsAsync<ArgumentException>(() => Service(logs).GetLogsPagedAsync(null, null, null, 1, 20,
            fromUtc: Start, toUtc: Start.AddDays(-1)));
        logs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExclusiveBoundIsForwardedWithoutDroppingOwnerOrDeviceScope()
    {
        var logs = new Mock<IIrrigationLogRepository>(MockBehavior.Strict);
        var owner = Guid.NewGuid(); var device = Guid.NewGuid(); var end = Start.AddDays(1);
        logs.Setup(x => x.GetPagedAsync(owner, device, null, 1, 20, Start, null, end, default))
            .ReturnsAsync(((IReadOnlyList<IrrigationLog>)Array.Empty<IrrigationLog>(), 0));
        var result = await Service(logs).GetLogsPagedAsync(owner, device, null, 1, 20,
            fromUtc: Start, toExclusiveUtc: end);
        Assert.Equal(0, result.TotalCount);
        logs.VerifyAll(); logs.VerifyNoOtherCalls();
    }

    private static IrrigationService Service(Mock<IIrrigationLogRepository> logs) => new(
        new Mock<IIrrigationRuleRepository>(MockBehavior.Strict).Object, logs.Object,
        new Mock<IDeviceRepository>(MockBehavior.Strict).Object, NullLogger<IrrigationService>.Instance);
}
