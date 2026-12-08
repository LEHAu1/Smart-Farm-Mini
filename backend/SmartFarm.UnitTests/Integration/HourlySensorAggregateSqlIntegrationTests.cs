using Microsoft.EntityFrameworkCore;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Persistence.Repositories;

namespace SmartFarm.UnitTests.Integration;

/// <summary>
/// Exercises the real SQL Server upsert against the opt-in, uniquely named disposable
/// LocalDB fixture. It never uses application configuration or shared databases.
/// </summary>
public sealed class HourlySensorAggregateSqlIntegrationTests : IClassFixture<SqlLeaseIntegrationDatabaseFixture>
{
    private readonly SqlLeaseIntegrationDatabaseFixture _fixture;

    public HourlySensorAggregateSqlIntegrationTests(SqlLeaseIntegrationDatabaseFixture fixture) => _fixture = fixture;

    [SqlLeaseFact]
    public async Task Recompute_IsIdempotentConcurrentAndAbsorbsLateReadingsWithoutGapRows()
    {
        Assert.True(_fixture.Enabled);
        Assert.NotNull(_fixture.Options);

        // Fixed UTC buckets make the empty-hour assertion deterministic.
        var firstHour = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var ownerId = Guid.NewGuid();
        var device = new Device(ownerId, $"AGG-{Guid.NewGuid():N}"[..20], "Aggregate SQL test", firstHour);

        await using (var seed = CreateContext())
        {
            seed.Users.Add(new AppUser
            {
                Id = ownerId,
                UserName = $"agg-{Guid.NewGuid():N}",
                NormalizedUserName = $"AGG-{Guid.NewGuid():N}",
                Email = $"{Guid.NewGuid():N}@example.invalid",
                NormalizedEmail = $"{Guid.NewGuid():N}@EXAMPLE.INVALID",
                EmailConfirmed = true,
                AuthProvider = "Local",
                CreatedAtUtc = firstHour.AddMinutes(-1)
            });
            seed.Devices.Add(device);
            seed.SensorReadings.AddRange(
                Reading(device.Id, SensorType.AirTemperature, 10m, firstHour.AddMinutes(10)),
                Reading(device.Id, SensorType.AirTemperature, 20m, firstHour.AddMinutes(20)),
                Reading(device.Id, SensorType.AirTemperature, 70m, firstHour.AddHours(2).AddMinutes(5)),
                Reading(device.Id, SensorType.WaterLevel, 0m, firstHour.AddMinutes(15)),
                Reading(device.Id, SensorType.WaterLevel, 100m, firstHour.AddMinutes(45)));
            await seed.SaveChangesAsync();
        }

        var end = firstHour.AddHours(3);
        await using var contextA = CreateContext();
        await using var contextB = CreateContext();
        var repositoryA = new SensorReadingAggregateRepository(contextA);
        var repositoryB = new SensorReadingAggregateRepository(contextB);
        await Task.WhenAll(
            repositoryA.RecomputeHourlyAggregatesAsync(firstHour, end),
            repositoryB.RecomputeHourlyAggregatesAsync(firstHour, end));

        await using (var verify = CreateContext())
        {
            var rows = await verify.SensorReadingAggregates
                .Where(row => row.DeviceId == device.Id && row.SensorType == SensorType.AirTemperature)
                .OrderBy(row => row.HourBucket)
                .ToListAsync();
            Assert.Equal(2, rows.Count); // The empty middle hour is not fabricated.
            Assert.Equal(firstHour, rows[0].HourBucket);
            Assert.Equal(2, rows[0].SampleCount);
            Assert.Equal(15m, rows[0].AvgValue);
            Assert.Equal(10m, rows[0].MinValue);
            Assert.Equal(20m, rows[0].MaxValue);
            Assert.Equal(firstHour.AddHours(2), rows[1].HourBucket);

            var water = await verify.SensorReadingAggregates.SingleAsync(row =>
                row.DeviceId == device.Id && row.SensorType == SensorType.WaterLevel);
            Assert.Equal(0m, water.AvgValue); // Required DB placeholder, not a continuous-state average.
            Assert.Equal(0m, water.MinValue);
            Assert.Equal(100m, water.MaxValue);
        }

        // A new context simulates a worker restart. Recompute after a late reading arrives
        // in an already-materialized bucket; it updates the existing unique row.
        await using (var late = CreateContext())
        {
            late.SensorReadings.Add(Reading(device.Id, SensorType.AirTemperature, 30m, firstHour.AddMinutes(50)));
            await late.SaveChangesAsync();
        }
        await using (var restarted = CreateContext())
        {
            var repository = new SensorReadingAggregateRepository(restarted);
            await repository.RecomputeHourlyAggregatesAsync(firstHour, firstHour.AddHours(1));
        }

        await using var final = CreateContext();
        var finalRows = await final.SensorReadingAggregates
            .Where(row => row.DeviceId == device.Id && row.SensorType == SensorType.AirTemperature)
            .OrderBy(row => row.HourBucket)
            .ToListAsync();
        Assert.Equal(2, finalRows.Count);
        Assert.Equal(3, finalRows[0].SampleCount);
        Assert.Equal(20m, finalRows[0].AvgValue);
        Assert.Equal(30m, finalRows[0].MaxValue);
    }

    private SmartFarmDbContext CreateContext() => new(_fixture.Options!);

    private static SensorReading Reading(Guid deviceId, SensorType sensorType, decimal value, DateTimeOffset recordedAtUtc) =>
        new(deviceId, sensorType, value, sensorType == SensorType.AirTemperature ? "°C" : "%",
            recordedAtUtc, recordedAtUtc.AddSeconds(1), Guid.NewGuid());
}
