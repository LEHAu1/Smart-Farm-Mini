using Microsoft.EntityFrameworkCore;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.Persistence.Repositories
{
    /// <summary>
    /// Hiện thực hóa SensorReadingAggregate Repository sử dụng Entity Framework Core
    /// </summary>
    public class SensorReadingAggregateRepository : ISensorReadingAggregateRepository
    {
        private readonly SmartFarmDbContext _context;

        public SensorReadingAggregateRepository(SmartFarmDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task<IReadOnlyList<SensorReadingAggregate>> GetAggregatesAsync(
            Guid deviceId,
            SensorType? sensorType,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default)
        {
            var query = _context.SensorReadingAggregates
                .AsNoTracking()
                .Where(a => a.DeviceId == deviceId && a.HourBucket >= fromUtc && a.HourBucket < toUtc);

            if (sensorType.HasValue)
            {
                query = query.Where(a => a.SensorType == sensorType.Value);
            }

            return await query
                .OrderBy(a => a.HourBucket)
                .ToListAsync(cancellationToken);
        }

        public async Task<int> RecomputeHourlyAggregatesAsync(
            DateTimeOffset fromUtcInclusive,
            DateTimeOffset toUtcExclusive,
            CancellationToken cancellationToken = default)
        {
            if (fromUtcInclusive.Offset != TimeSpan.Zero || toUtcExclusive.Offset != TimeSpan.Zero ||
                fromUtcInclusive.Ticks % TimeSpan.TicksPerHour != 0 ||
                toUtcExclusive.Ticks % TimeSpan.TicksPerHour != 0 ||
                fromUtcInclusive >= toUtcExclusive || toUtcExclusive - fromUtcInclusive > TimeSpan.FromHours(24))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(toUtcExclusive),
                    "Aggregation intervals must be positive, UTC hour-aligned, and no longer than 24 hours.");
            }

            // MERGE + HOLDLOCK uses the existing unique (DeviceId, SensorType, HourBucket)
            // index as the serialization point. A repeat or concurrent worker updates the
            // same bucket instead of inserting a duplicate. Recomputing from raw rows also
            // incorporates late telemetry without depending on a moving watermark.
            // WaterLevel is binary state evidence: store the minimum as the required internal
            // AvgValue placeholder; the API deliberately serializes AvgValue as null.
            return await _context.Database.ExecuteSqlInterpolatedAsync($@"
MERGE dbo.SensorReadingAggregates WITH (HOLDLOCK) AS target
USING
(
    SELECT
        reading.DeviceId,
        reading.SensorType,
        DATEADD(hour, DATEDIFF(hour, CONVERT(datetime2, '19000101'), CONVERT(datetime2, SWITCHOFFSET(reading.RecordedAtUtc, '+00:00'))), CONVERT(datetime2, '19000101')) AS HourBucket,
        CASE WHEN reading.SensorType = 5 THEN MIN(reading.Value) ELSE AVG(reading.Value) END AS AvgValue,
        MIN(reading.Value) AS MinValue,
        MAX(reading.Value) AS MaxValue,
        COUNT(*) AS SampleCount,
        MAX(reading.Unit) AS Unit
    FROM dbo.SensorReadings AS reading
    WHERE reading.RecordedAtUtc >= {fromUtcInclusive}
      AND reading.RecordedAtUtc < {toUtcExclusive}
    GROUP BY
        reading.DeviceId,
        reading.SensorType,
        DATEADD(hour, DATEDIFF(hour, CONVERT(datetime2, '19000101'), CONVERT(datetime2, SWITCHOFFSET(reading.RecordedAtUtc, '+00:00'))), CONVERT(datetime2, '19000101'))
) AS source
ON target.DeviceId = source.DeviceId
   AND target.SensorType = source.SensorType
   AND target.HourBucket = TODATETIMEOFFSET(source.HourBucket, '+00:00')
WHEN MATCHED THEN UPDATE SET
    target.AvgValue = source.AvgValue,
    target.MinValue = source.MinValue,
    target.MaxValue = source.MaxValue,
    target.SampleCount = source.SampleCount,
    target.Unit = source.Unit,
    target.AggregatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED BY TARGET THEN INSERT
    (Id, DeviceId, SensorType, HourBucket, AvgValue, MinValue, MaxValue, SampleCount, Unit, AggregatedAtUtc)
VALUES
    (NEWID(), source.DeviceId, source.SensorType, TODATETIMEOFFSET(source.HourBucket, '+00:00'), source.AvgValue, source.MinValue, source.MaxValue, source.SampleCount, source.Unit, SYSUTCDATETIME());",
                cancellationToken);
        }

        public async Task AddAsync(SensorReadingAggregate aggregate, CancellationToken cancellationToken = default)
        {
            await _context.SensorReadingAggregates.AddAsync(aggregate, cancellationToken);
        }

        public async Task AddRangeAsync(IEnumerable<SensorReadingAggregate> aggregates, CancellationToken cancellationToken = default)
        {
            await _context.SensorReadingAggregates.AddRangeAsync(aggregates, cancellationToken);
        }

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
    }
}

