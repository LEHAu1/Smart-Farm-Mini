using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Security;

public sealed class DemoRetentionPolicyTests
{
    [Theory]
    [InlineData("SmartFarmMini_Phase9_Demo_9C4F18A2", true)]
    [InlineData("smartfarmmini_phase9_demo_9c4f18a2", true)]
    [InlineData("SmartFarmMini_Phase9_Demo_6C12A4F9", false)]
    [InlineData("SmartFarmMiniDb", false)]
    [InlineData("SmartFarmMini_Phase9_Demo_123", false)]
    [InlineData("SmartFarmMini_Phase9_Demo_12345678", false)]
    [InlineData("SmartFarmMini_Phase9_Demo_9C4F18A2_extra", false)]
    [InlineData("prefix_SmartFarmMini_Phase9_Demo_9C4F18A2", false)]
    public void DatabaseGuard_OnlyAcceptsExactDemoDatabaseNames(string name, bool expected) =>
        Assert.Equal(expected, DemoRetentionPolicy.IsEligibleDatabase(name));

    [Theory]
    [InlineData(@"(localdb)\MSSQLLocalDB", true)]
    [InlineData(@"(localdb)\Other", false)]
    [InlineData("localhost", false)]
    [InlineData("", false)]
    public void DataSourceGuard_OnlyAcceptsThePinnedLocalDb(string source, bool expected) =>
        Assert.Equal(expected, DemoRetentionPolicy.IsEligibleLocalDbDataSource(source));

    [Theory]
    [InlineData(false, true, "SmartFarmMini_Phase9_Demo_6C12A4F9", true, false)]
    [InlineData(true, false, "SmartFarmMini_Phase9_Demo_6C12A4F9", true, false)]
    [InlineData(true, true, "SmartFarmMiniDb", true, false)]
    [InlineData(true, true, "SmartFarmMini_Phase9_Demo_6C12A4F9", false, false)]
    [InlineData(true, true, "SmartFarmMini_Phase9_Demo_9C4F18A2", true, true)]
    public void RuntimeGuard_FailsClosedUnlessEnabledProductionAndExactLocalDb(
        bool enabled,
        bool production,
        string database,
        bool localDb,
        bool expected)
    {
        var source = localDb ? @"(localdb)\MSSQLLocalDB" : "localhost";

        Assert.Equal(expected, DemoRetentionPolicy.IsEligibleRuntime(enabled, production, database, source));
    }

    [Fact]
    public void CreateRules_UsesUtcCutoffsAndConfiguredRetentionIntervals()
    {
        var now = new DateTimeOffset(2026, 12, 13, 6, 0, 0, TimeSpan.Zero);
        var options = new DemoRetentionOptions
        {
            SensorReadingsDays = 30,
            AlertsDays = 90,
            RefreshTokensDays = 7,
            SystemLogsDays = 14,
            IrrigationHistoryDays = 60,
            PlantDoctorHistoryDays = 20
        };

        var rules = DemoRetentionPolicy.CreateRules(now, options);

        Assert.Equal(9, rules.Count);
        Assert.All(rules, rule => Assert.Equal(TimeSpan.Zero, rule.CutoffUtc.Offset));
        Assert.Equal(now.AddDays(-30), Assert.Single(rules, x => x.TableName == "SensorReadings").CutoffUtc);
        Assert.Equal(now.AddDays(-90), Assert.Single(rules, x => x.TableName == "Alerts").CutoffUtc);
        Assert.Equal(now.AddDays(-7), Assert.Single(rules, x => x.TableName == "RefreshTokens").CutoffUtc);
        Assert.Equal(now.AddDays(-14), Assert.Single(rules, x => x.TableName == "SystemLogs").CutoffUtc);
        Assert.Equal(now.AddDays(-60), Assert.Single(rules, x => x.TableName == "IrrigationLogs").CutoffUtc);
        Assert.Equal(now.AddDays(-60), Assert.Single(rules, x => x.TableName == "IrrigationEvaluationHistory").CutoffUtc);
        Assert.All(rules.Where(x => x.TableName.StartsWith("PlantDoctor", StringComparison.Ordinal)),
            rule => Assert.Equal(now.AddDays(-20), rule.CutoffUtc));
    }

    [Fact]
    public void Rules_PreserveActiveSessionsAlertsAndIrrigationRuns()
    {
        var rules = DemoRetentionPolicy.CreateRules(DateTimeOffset.UtcNow, new DemoRetentionOptions());

        Assert.Contains("[RevokedAtUtc] IS NULL AND [ExpiresAtUtc] < @Cutoff",
            Assert.Single(rules, x => x.TableName == "RefreshTokens").Predicate);
        Assert.Contains("[IsResolved] = 1", Assert.Single(rules, x => x.TableName == "Alerts").Predicate);
        Assert.Contains("[CompletedAtUtc] IS NOT NULL", Assert.Single(rules, x => x.TableName == "IrrigationLogs").Predicate);
        Assert.Contains("[ResolvedAtUtc] IS NOT NULL", Assert.Single(rules, x => x.TableName == "PlantDoctorAlerts").Predicate);
    }

    [Fact]
    public void Rules_DoNotIncludeAccountsDevicesProfilesCommandsOrLongTermAggregates()
    {
        var rules = DemoRetentionPolicy.CreateRules(DateTimeOffset.UtcNow, new DemoRetentionOptions());
        var names = rules.Select(x => x.TableName).ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain("AspNetUsers", names);
        Assert.DoesNotContain("Devices", names);
        Assert.DoesNotContain("PlantProfiles", names);
        Assert.DoesNotContain("DeviceCommands", names);
        Assert.DoesNotContain("SensorReadingAggregates", names);
        Assert.DoesNotContain("CameraSnapshots", names);
    }

    [Fact]
    public void DeleteCommand_UsesParameterizedCutoffAndBoundedBatch()
    {
        var rule = Assert.Single(DemoRetentionPolicy.CreateRules(DateTimeOffset.UtcNow, new DemoRetentionOptions()),
            x => x.TableName == "SensorReadings");

        var sql = DemoRetentionPolicy.BuildDeleteCommand(rule);

        Assert.Equal("DELETE TOP (@BatchSize) FROM [dbo].[SensorReadings] WHERE [ReceivedAtUtc] < @Cutoff;", sql);
        Assert.DoesNotContain("30", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteCommand_RejectsUnlistedTableNames()
    {
        var rule = new DemoRetentionRule("DeviceCommands", "1=1", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => DemoRetentionPolicy.BuildDeleteCommand(rule));
    }

    [Fact]
    public void DeleteCommand_DoesNotInterpolateCallerSuppliedPredicate()
    {
        var rule = new DemoRetentionRule("SensorReadings", "1=1; DELETE FROM dbo.Devices", DateTimeOffset.UtcNow);

        var sql = DemoRetentionPolicy.BuildDeleteCommand(rule);

        Assert.Equal("DELETE TOP (@BatchSize) FROM [dbo].[SensorReadings] WHERE [ReceivedAtUtc] < @Cutoff;", sql);
        Assert.DoesNotContain("DELETE FROM dbo.Devices", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteCommand_RejectsNonUtcCutoff()
    {
        var localCutoff = new DateTimeOffset(2026, 12, 13, 13, 0, 0, TimeSpan.FromHours(7));
        var rule = new DemoRetentionRule("SensorReadings", "[ReceivedAtUtc] < @Cutoff", localCutoff);

        Assert.Throws<InvalidOperationException>(() => DemoRetentionPolicy.BuildDeleteCommand(rule));
    }

    [Fact]
    public void CreateRules_RejectsNonUtcTimeAndOutOfRangeBatch()
    {
        var local = new DateTimeOffset(2026, 12, 13, 13, 0, 0, TimeSpan.FromHours(7));
        Assert.Throws<ArgumentException>(() => DemoRetentionPolicy.CreateRules(local, new DemoRetentionOptions()));
        Assert.Throws<InvalidOperationException>(() => DemoRetentionPolicy.CreateRules(DateTimeOffset.UtcNow,
            new DemoRetentionOptions { BatchSize = 1001 }));
    }
}
