using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Services;
using Xunit.Abstractions;

namespace SmartFarm.UnitTests.Integration;

/// <summary>Opt-in SQL LocalDB test; creates a fresh, uniquely named disposable database only.</summary>
public sealed class AuthSessionRevocationSqlTests(ITestOutputHelper output)
{
    [CameraSqlFact]
    public async Task RevokeAllSessions_IsScopedToOwnerAndIdempotent_OnDisposableDatabase()
    {
        var databaseName = "SmartFarmMini_SessionRevoke_" + Guid.NewGuid().ToString("N");
        output.WriteLine($"Disposable LocalDB fixture (retained): {databaseName}");
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
            MultipleActiveResultSets = true
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>().UseSqlServer(connectionString).Options;
        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var activeA = new RefreshToken(ownerId, "fixture-hash-a", Guid.NewGuid(), now.AddDays(1), now.AddMinutes(-2));
        var activeB = new RefreshToken(ownerId, "fixture-hash-b", Guid.NewGuid(), now.AddDays(2), now.AddMinutes(-1));
        var expired = new RefreshToken(ownerId, "fixture-hash-expired", Guid.NewGuid(), now.AddMinutes(-1), now.AddDays(-1));
        var otherOwner = new RefreshToken(otherOwnerId, "fixture-hash-other", Guid.NewGuid(), now.AddDays(1), now);

        await using (var setup = new SmartFarmDbContext(options))
        {
            await setup.Database.MigrateAsync();
            Assert.Equal(databaseName, await setup.Database.SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]").SingleAsync());
            setup.Users.AddRange(CreateUser(ownerId), CreateUser(otherOwnerId));
            setup.RefreshTokens.AddRange(activeA, activeB, expired, otherOwner);
            await setup.SaveChangesAsync();
        }

        var manager = CreateUserManager();
        await using (var context = new SmartFarmDbContext(options))
        {
            var service = new AuthService(manager.Object, context, Mock.Of<ITokenService>(),
                Mock.Of<IGoogleAuthService>(), Options.Create(new JwtSettings()));
            Assert.Equal(2, await service.RevokeAllSessionsAsync(ownerId));
            Assert.Equal(0, await service.RevokeAllSessionsAsync(ownerId));
        }

        await using (var verify = new SmartFarmDbContext(options))
        {
            var rows = await verify.RefreshTokens.AsNoTracking().ToDictionaryAsync(token => token.TokenHash);
            Assert.Equal("LOGOUT_ALL", rows["fixture-hash-a"].RevokeReason);
            Assert.Equal("LOGOUT_ALL", rows["fixture-hash-b"].RevokeReason);
            Assert.Null(rows["fixture-hash-expired"].RevokedAtUtc);
            Assert.Null(rows["fixture-hash-other"].RevokedAtUtc);
            Assert.Equal(0, await verify.RefreshTokens.CountAsync(token => token.UserId == ownerId &&
                token.RevokedAtUtc == null && token.ExpiresAtUtc > DateTimeOffset.UtcNow));
        }
    }

    private static AppUser CreateUser(Guid id) => new()
    {
        Id = id,
        UserName = id.ToString("N"),
        NormalizedUserName = id.ToString("N").ToUpperInvariant(),
        Email = id.ToString("N") + "@example.test",
        NormalizedEmail = id.ToString("N").ToUpperInvariant() + "@EXAMPLE.TEST",
        EmailConfirmed = true
    };

    private static Mock<UserManager<AppUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<AppUser>>();
        return new Mock<UserManager<AppUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }
}
