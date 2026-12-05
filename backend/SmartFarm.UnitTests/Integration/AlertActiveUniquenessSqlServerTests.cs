using Microsoft.EntityFrameworkCore;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Persistence.Repositories;

namespace SmartFarm.UnitTests.Integration;

/// <summary>Opt-in concurrency proof against the fixture's unique disposable LocalDB.</summary>
public sealed class AlertActiveUniquenessSqlServerTests : IClassFixture<SqlLeaseIntegrationDatabaseFixture>
{
    private readonly SqlLeaseIntegrationDatabaseFixture _fixture;

    public AlertActiveUniquenessSqlServerTests(SqlLeaseIntegrationDatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void ModelSnapshot_HasNoPendingChanges()
    {
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=AlertModelOnly;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var context = new SmartFarmDbContext(options);

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [SqlLeaseFact]
    public async Task ConcurrentInstances_CreateOnlyOneActiveAlert_AndRestartReadsWinner()
    {
        Assert.True(_fixture.Enabled, "Enable only the unique SQL lease integration fixture.");
        var (deviceId, ownerId) = await SeedDeviceAsync();

        await using var contextA = CreateContext();
        await using var contextB = CreateContext();
        var repoA = new AlertRepository(contextA);
        var repoB = new AlertRepository(contextB);
        var now = DateTimeOffset.UtcNow;
        var alertA = NewAlert(deviceId, now, "instance A");
        var alertB = NewAlert(deviceId, now.AddMilliseconds(1), "instance B");

        var results = await Task.WhenAll(
            repoA.AddActiveIfMissingAsync(alertA),
            repoB.AddActiveIfMissingAsync(alertB));

        Assert.Equal(results[0].Id, results[1].Id);
        await using var verify = CreateContext(); // New context simulates restart/reconnect.
        var active = await verify.Alerts.Where(alert => alert.DeviceId == deviceId && !alert.IsResolved).ToListAsync();
        Assert.Single(active);
        Assert.Equal("LOW_WATER_LEVEL", active[0].AlertCode);
        Assert.NotEqual(Guid.Empty, ownerId);
    }

    private async Task<(Guid DeviceId, Guid OwnerId)> SeedDeviceAsync()
    {
        await using var context = CreateContext();
        var now = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AppUser
        {
            Id = userId,
            UserName = $"alert-{suffix}",
            NormalizedUserName = $"ALERT-{suffix}".ToUpperInvariant(),
            Email = $"alert-{suffix}@example.invalid",
            NormalizedEmail = $"ALERT-{suffix}@EXAMPLE.INVALID".ToUpperInvariant(),
            EmailConfirmed = true,
            AuthProvider = "Local",
            CreatedAtUtc = now
        });
        var device = new Device(userId, $"ALERT-{suffix}"[..20], "Alert integration test", now);
        context.Devices.Add(device);
        await context.SaveChangesAsync();
        return (device.Id, userId);
    }

    private Alert NewAlert(Guid deviceId, DateTimeOffset now, string message) =>
        new(deviceId, "LOW_WATER_LEVEL", "Low water", message, AlertSeverity.Critical, now);

    private SmartFarmDbContext CreateContext() =>
        new(_fixture.Options ?? throw new InvalidOperationException("SQL fixture is not enabled."));
}
