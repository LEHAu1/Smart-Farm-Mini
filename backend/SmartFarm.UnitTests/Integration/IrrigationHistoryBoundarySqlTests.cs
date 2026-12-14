using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Persistence.Repositories;

namespace SmartFarm.UnitTests.Integration;

// Read-only acceptance against the existing disposable fixtures; no seeding, migrations or SaveChanges.
public sealed class IrrigationHistoryBoundarySqlTests
{
    private static SmartFarmDbContext Context()
    {
        var connection = Environment.GetEnvironmentVariable("SMARTFARM_HISTORY_TEST_CONNECTION")!;
        var settings = new SqlConnectionStringBuilder(connection);
        if (settings.DataSource != "(localdb)\\MSSQLLocalDB" ||
            !System.Text.RegularExpressions.Regex.IsMatch(settings.InitialCatalog, "^SmartFarmPhase7BrowserQA_20261211_[a-f0-9]{8}$"))
            throw new InvalidOperationException("Only the existing isolated history QA clone is allowed.");
        return new(new DbContextOptionsBuilder<SmartFarmDbContext>().UseSqlServer(connection).Options);
    }
    private static Guid Owner => Guid.Parse(Environment.GetEnvironmentVariable("SMARTFARM_HISTORY_TEST_OWNER")!);
    private static Guid Device => Guid.Parse(Environment.GetEnvironmentVariable("SMARTFARM_HISTORY_TEST_DEVICE")!);
    private static DateTimeOffset Utc(string value) => DateTimeOffset.Parse(value);

    [HistoryFixtureFact]
    public async Task SameDayUtcPlusSevenIncludesNoonRecord()
    {
        await using var db = Context();
        var page = await new IrrigationLogRepository(db).GetPagedAsync(Owner, Device, null, 1, 20,
            fromUtc: Utc("2026-12-09T17:00:00Z"), toExclusiveUtc: Utc("2026-12-10T17:00:00Z"));
        var log = Assert.Single(page.Items);
        Assert.Equal(IrrigationMode.Automatic, log.Mode); Assert.Equal(23, log.DurationSeconds);
    }

    [HistoryFixtureFact]
    public async Task MultipleLocalDaysIncludeBothExistingTerminalRecords()
    {
        await using var db = Context();
        var page = await new IrrigationLogRepository(db).GetPagedAsync(Owner, Device, null, 1, 20,
            fromUtc: Utc("2026-12-08T17:00:00Z"), toExclusiveUtc: Utc("2026-12-10T17:00:00Z"));
        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, x => Assert.Equal(IrrigationStatus.Stopped, x.Status));
    }

    [HistoryFixtureFact]
    public async Task ExactMidnightLowerIncludedUpperExcludedAndLegacyUpperRemainsInclusive()
    {
        await using var db = Context(); var repository = new IrrigationLogRepository(db);
        // The two existing05:00Z fixtures are successive local midnights in New York in December.
        var start = Utc("2026-12-09T05:00:00Z"); var end = Utc("2026-12-10T05:00:00Z");
        var halfOpen = await repository.GetPagedAsync(Owner, Device, null, 1, 20, fromUtc: start, toExclusiveUtc: end);
        Assert.Equal(IrrigationMode.Manual, Assert.Single(halfOpen.Items).Mode);
        var legacy = await repository.GetPagedAsync(Owner, Device, null, 1, 20, fromUtc: start, toUtc: end);
        Assert.Equal(2, legacy.TotalCount);
    }

    [HistoryFixtureFact]
    public async Task LegacyInclusivePointRangeStillIncludesExactTimestamp()
    {
        await using var db = Context(); var at = Utc("2026-12-10T05:00:00Z");
        var page = await new IrrigationLogRepository(db).GetPagedAsync(Owner, Device, null, 1, 20, fromUtc: at, toUtc: at);
        Assert.Equal(IrrigationMode.Automatic, Assert.Single(page.Items).Mode);
    }
}

public sealed class HistoryFixtureFactAttribute : FactAttribute
{
    public HistoryFixtureFactAttribute()
    {
        if (new[] { "SMARTFARM_HISTORY_TEST_CONNECTION", "SMARTFARM_HISTORY_TEST_OWNER", "SMARTFARM_HISTORY_TEST_DEVICE" }
            .Any(key => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key))))
            Skip = "Requires explicit existing disposable history-fixture configuration; never provisions a database.";
    }
}
