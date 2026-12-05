using Microsoft.EntityFrameworkCore;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Integration;

/// <summary>Proves worker schema gates against the unique, opt-in LocalDB fixture only.</summary>
public sealed class TelemetryWorkerSchemaGuardSqlIntegrationTests : IClassFixture<SqlLeaseIntegrationDatabaseFixture>
{
    private readonly SqlLeaseIntegrationDatabaseFixture _fixture;

    public TelemetryWorkerSchemaGuardSqlIntegrationTests(SqlLeaseIntegrationDatabaseFixture fixture) => _fixture = fixture;

    [SqlLeaseFact]
    public async Task GuardChecksPhysicalIndexesEvenWhenMigrationHistoryIsComplete()
    {
        await using var context = new SmartFarmDbContext(_fixture.Options!);
        var guard = new TelemetryWorkerSchemaGuard(context);

        var aggregateReady = await guard.CheckAsync(TelemetryWorkerRuntimeState.AggregationWorker, CancellationToken.None);
        var alertsReady = await guard.CheckAsync(TelemetryWorkerRuntimeState.AlertWorker, CancellationToken.None);
        Assert.True(aggregateReady.IsCompatible);
        Assert.True(alertsReady.IsCompatible);

        // The fixture is uniquely named and freshly created by SqlLeaseIntegrationDatabaseFixture.
        // Removing a required index here proves that a complete migration history alone cannot
        // activate a worker against a physically incompatible database.
        await context.Database.ExecuteSqlRawAsync(
            "DROP INDEX [UX_Alerts_Active_DeviceId_AlertCode] ON [dbo].[Alerts];");

        await context.Database.ExecuteSqlRawAsync(@"
CREATE UNIQUE INDEX [UX_Alerts_Active_DeviceId_AlertCode]
ON [dbo].[Alerts] ([DeviceId], [AlertCode])
WHERE ([IsResolved] = 1 AND [DeviceId] <> '00000000-0000-0000-0000-000000000000');");

        var alertAfterWrongFilter = await guard.CheckAsync(
            TelemetryWorkerRuntimeState.AlertWorker, CancellationToken.None);
        Assert.False(alertAfterWrongFilter.IsCompatible);
        Assert.Contains("UX_Alerts_Active_DeviceId_AlertCode filtered unique key",
            alertAfterWrongFilter.MissingSchemaRequirements);

        await context.Database.ExecuteSqlRawAsync(
            "DROP INDEX [UX_Alerts_Active_DeviceId_AlertCode] ON [dbo].[Alerts];");

        var alertAfterIndexRemoval = await guard.CheckAsync(
            TelemetryWorkerRuntimeState.AlertWorker, CancellationToken.None);
        Assert.False(alertAfterIndexRemoval.IsCompatible);
        Assert.Contains("UX_Alerts_Active_DeviceId_AlertCode filtered unique key",
            alertAfterIndexRemoval.MissingSchemaRequirements);

        await context.Database.ExecuteSqlRawAsync(
            "DROP INDEX [IX_SensorAgg_Device_Type_Hour] ON [dbo].[SensorReadingAggregates];");

        var aggregationAfterIndexRemoval = await guard.CheckAsync(
            TelemetryWorkerRuntimeState.AggregationWorker, CancellationToken.None);
        Assert.False(aggregationAfterIndexRemoval.IsCompatible);
        Assert.Contains("IX_SensorAgg_Device_Type_Hour unique key",
            aggregationAfterIndexRemoval.MissingSchemaRequirements);
    }
}
