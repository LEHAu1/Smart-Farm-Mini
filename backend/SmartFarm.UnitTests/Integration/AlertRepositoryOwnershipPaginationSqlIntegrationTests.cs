using Microsoft.EntityFrameworkCore;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Persistence.Repositories;

namespace SmartFarm.UnitTests.Integration;

/// <summary>
/// Exercises alert owner scoping, filters, summary parity, and stable pagination
/// against the opt-in unique LocalDB fixture only.
/// </summary>
public sealed class AlertRepositoryOwnershipPaginationSqlIntegrationTests
    : IClassFixture<SqlLeaseIntegrationDatabaseFixture>
{
    private readonly SqlLeaseIntegrationDatabaseFixture _fixture;

    public AlertRepositoryOwnershipPaginationSqlIntegrationTests(
        SqlLeaseIntegrationDatabaseFixture fixture) => _fixture = fixture;

    [SqlLeaseFact]
    public async Task OwnerScopeFiltersSummaryAndTwoPagesAreConsistent()
    {
        Assert.True(_fixture.Enabled, "Enable only the unique SQL lease integration fixture.");
        Assert.NotNull(_fixture.DatabaseName);

        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var ownerA = Guid.NewGuid();
        var ownerB = Guid.NewGuid();
        var deviceA = CreateDevice(ownerA, "A");
        var deviceB = CreateDevice(ownerB, "B");
        var ownerAAlerts = Enumerable.Range(0, 18)
            .Select(index => new Alert(
                deviceA.Id,
                $"OWNER_A_{index:D2}",
                $"Owner A alert {index:D2}",
                "Isolated pagination fixture alert.",
                index == 3 ? AlertSeverity.Warning : (AlertSeverity)(index % 3 + 1),
                now.AddMinutes(index / 3)))
            .ToArray();
        var ownerBAlerts = Enumerable.Range(0, 4)
            .Select(index => new Alert(
                deviceB.Id,
                index == 0 ? "OWNER_A_03" : $"OWNER_B_{index:D2}",
                $"Owner B alert {index:D2}",
                "Isolated ownership fixture alert.",
                AlertSeverity.Critical,
                now.AddMinutes(index)))
            .ToArray();

        await using (var seed = CreateContext())
        {
            seed.Users.AddRange(CreateUser(ownerA, "owner-a"), CreateUser(ownerB, "owner-b"));
            seed.Devices.AddRange(deviceA, deviceB);
            seed.Alerts.AddRange(ownerAAlerts);
            seed.Alerts.AddRange(ownerBAlerts);
            await seed.SaveChangesAsync();
        }

        await using var context = CreateContext();
        var repository = new AlertRepository(context);
        var firstPage = await repository.GetPagedAsync(
            ownerA, null, null, null, null,
            new PaginationParams { PageIndex = 1, PageSize = 15 });
        var secondPage = await repository.GetPagedAsync(
            ownerA, null, null, null, null,
            new PaginationParams { PageIndex = 2, PageSize = 15 });

        Assert.Equal(18, firstPage.TotalCount);
        Assert.Equal(18, secondPage.TotalCount);
        Assert.Equal(15, firstPage.Items.Count);
        Assert.Equal(3, secondPage.Items.Count);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.True(firstPage.HasNextPage);
        Assert.True(secondPage.HasPreviousPage);
        Assert.All(firstPage.Items.Concat(secondPage.Items), alert =>
            Assert.Equal(deviceA.Id, alert.DeviceId));

        // The page concatenation must match the repository's deterministic sort and
        // contain every eligible record once, even where CreatedAtUtc values tie.
        var expectedOwnerAIds = await context.Alerts.AsNoTracking()
            .Where(alert => alert.DeviceId == deviceA.Id)
            .OrderByDescending(alert => alert.CreatedAtUtc)
            .ThenByDescending(alert => alert.Id)
            .Select(alert => alert.Id)
            .ToListAsync();
        var pagedIds = firstPage.Items.Concat(secondPage.Items).Select(alert => alert.Id).ToArray();
        Assert.Equal(expectedOwnerAIds, pagedIds);
        Assert.Equal(18, pagedIds.Distinct().Count());

        var ownerASummary = await repository.GetSummaryAsync(ownerA, null, null, null, null);
        Assert.Equal(18, ownerASummary.Total);
        Assert.Equal(6, ownerASummary.Critical);
        Assert.Equal(7, ownerASummary.Warning);
        Assert.Equal(5, ownerASummary.Info);
        Assert.Equal(18, ownerASummary.Unresolved);

        // Passing the other owner's device ID must not bypass owner scope in either query.
        var crossOwnerPage = await repository.GetPagedAsync(
            ownerA, deviceB.Id, null, null, null,
            new PaginationParams { PageIndex = 1, PageSize = 15 });
        var crossOwnerSummary = await repository.GetSummaryAsync(ownerA, deviceB.Id, null, null, null);
        Assert.Empty(crossOwnerPage.Items);
        Assert.Equal(0, crossOwnerPage.TotalCount);
        Assert.Equal(0, crossOwnerSummary.Total);

        // Even a matching alert code on the other owner's device stays invisible.
        var crossOwnerFilteredPage = await repository.GetPagedAsync(
            ownerA, deviceB.Id, "OWNER_A_03", AlertSeverity.Warning, false,
            new PaginationParams { PageIndex = 1, PageSize = 15 });
        var crossOwnerFilteredSummary = await repository.GetSummaryAsync(
            ownerA, deviceB.Id, "OWNER_A_03", AlertSeverity.Warning, false);
        Assert.Empty(crossOwnerFilteredPage.Items);
        Assert.Equal(0, crossOwnerFilteredPage.TotalCount);
        Assert.Equal(0, crossOwnerFilteredSummary.Total);

        var filteredOwnerAPage = await repository.GetPagedAsync(
            ownerA, deviceA.Id, "OWNER_A_03", AlertSeverity.Warning, false,
            new PaginationParams { PageIndex = 1, PageSize = 15 });
        var filteredOwnerASummary = await repository.GetSummaryAsync(
            ownerA, deviceA.Id, "OWNER_A_03", AlertSeverity.Warning, false);
        Assert.Single(filteredOwnerAPage.Items);
        Assert.Equal(1, filteredOwnerAPage.TotalCount);
        Assert.Equal(1, filteredOwnerASummary.Total);
        Assert.Equal(1, filteredOwnerASummary.Warning);
        Assert.Equal(1, filteredOwnerASummary.Unresolved);
    }

    private Device CreateDevice(Guid ownerId, string ownerTag) => new(
        ownerId,
        $"ALERT-{ownerTag}-{Guid.NewGuid():N}"[..20],
        $"Alert pagination {ownerTag}",
        new DateTimeOffset(2026, 12, 5, 11, 0, 0, TimeSpan.Zero));

    private static AppUser CreateUser(Guid id, string tag)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var userName = $"alert-{tag}-{suffix}";
        var email = $"alert-{tag}-{suffix}@example.invalid";
        return new AppUser
        {
            Id = id,
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            AuthProvider = "Local",
            CreatedAtUtc = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero)
        };
    }

    private SmartFarmDbContext CreateContext() =>
        new(_fixture.Options ?? throw new InvalidOperationException("SQL fixture is not enabled."));
}
