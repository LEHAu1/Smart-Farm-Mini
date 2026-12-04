using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Contracts.Persistence
{
    /// <summary>
    /// Giao diện kho lưu trữ dữ liệu cảm biến tổng hợp theo giờ (SensorReadingAggregate Repository)
    /// </summary>
    public interface ISensorReadingAggregateRepository
    {
        /// <summary>Reads buckets in the half-open UTC interval [fromUtc, toUtc).</summary>
        Task<IReadOnlyList<SensorReadingAggregate>> GetAggregatesAsync(
            Guid deviceId,
            SensorType? sensorType,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Rebuilds aggregates from raw readings for a bounded, UTC hour-aligned interval.
        /// Repeated calls are safe and update existing buckets, including late arrivals.
        /// Implementations must make this operation atomic for concurrent workers.
        /// </summary>
        Task<int> RecomputeHourlyAggregatesAsync(
            DateTimeOffset fromUtcInclusive,
            DateTimeOffset toUtcExclusive,
            CancellationToken cancellationToken = default);

        Task AddAsync(SensorReadingAggregate aggregate, CancellationToken cancellationToken = default);
        Task AddRangeAsync(IEnumerable<SensorReadingAggregate> aggregates, CancellationToken cancellationToken = default);
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}

