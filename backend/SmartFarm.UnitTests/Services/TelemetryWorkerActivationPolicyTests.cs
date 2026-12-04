using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Services;

public sealed class TelemetryWorkerActivationPolicyTests
{
    [Fact]
    public void DevelopmentWorkersDefaultOffWhenSettingsAreMissing()
    {
        var result = Configure(new Dictionary<string, string?>(), Environments.Development);

        Assert.False(result.Alerts.Enabled);
        Assert.False(result.Aggregation.Enabled);
    }

    [Fact]
    public void DevelopmentRequiresGlobalOptInAndEachWorkerCanBeEnabledIndependently()
    {
        var result = Configure(new Dictionary<string, string?>
        {
            [TelemetryWorkerActivationPolicy.DevelopmentOptInKey] = "true",
            ["AlertEngine:Enabled"] = "true",
            ["SensorAggregation:Enabled"] = "false"
        }, Environments.Development);

        Assert.True(result.Alerts.Enabled);
        Assert.False(result.Aggregation.Enabled);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("false")]
    [InlineData(null)]
    public void InvalidOrMissingDevelopmentOptInKeepsWorkersDisabled(string? optIn)
    {
        var result = Configure(new Dictionary<string, string?>
        {
            [TelemetryWorkerActivationPolicy.DevelopmentOptInKey] = optIn,
            ["AlertEngine:Enabled"] = "true",
            ["SensorAggregation:Enabled"] = "true"
        }, Environments.Development);

        Assert.False(result.Alerts.Enabled);
        Assert.False(result.Aggregation.Enabled);
    }

    [Fact]
    public void InvalidWorkerFlagFailsClosedWithoutDisablingTheOtherWorker()
    {
        var result = Configure(new Dictionary<string, string?>
        {
            [TelemetryWorkerActivationPolicy.DevelopmentOptInKey] = "true",
            ["AlertEngine:Enabled"] = "yes",
            ["SensorAggregation:Enabled"] = "true"
        }, Environments.Development);

        Assert.False(result.Alerts.Enabled);
        Assert.True(result.Aggregation.Enabled);
    }

    [Fact]
    public void NonDevelopmentRequiresOnlyTheWorkerSpecificOptIn()
    {
        var result = Configure(new Dictionary<string, string?>
        {
            ["AlertEngine:Enabled"] = "true",
            ["SensorAggregation:Enabled"] = "false"
        }, Environments.Production);

        Assert.True(result.Alerts.Enabled);
        Assert.False(result.Aggregation.Enabled);
    }

    [Fact]
    public void MalformedTuningValuesUseSafeDefaults()
    {
        var result = Configure(new Dictionary<string, string?>
        {
            [TelemetryWorkerActivationPolicy.DevelopmentOptInKey] = "true",
            ["AlertEngine:Enabled"] = "true",
            ["AlertEngine:EvaluationIntervalSeconds"] = "bad",
            ["SensorAggregation:Enabled"] = "true",
            ["SensorAggregation:BatchHours"] = "bad"
        }, Environments.Development);

        Assert.True(result.Alerts.Enabled);
        Assert.Equal(30, result.Alerts.EvaluationIntervalSeconds);
        Assert.True(result.Aggregation.Enabled);
        Assert.Equal(24, result.Aggregation.BatchHours);
    }

    [Fact]
    public void EnablingTelemetryWorkersDoesNotTurnOnCommandOrAckConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [TelemetryWorkerActivationPolicy.DevelopmentOptInKey] = "true",
            ["AlertEngine:Enabled"] = "true",
            ["SensorAggregation:Enabled"] = "true",
            ["CommandQueue:CommandCreationEnabled"] = "false",
            ["Mqtt:CommandDispatchEnabled"] = "false",
            ["Mqtt:AcknowledgementTopicFilter"] = ""
        }).Build();
        var services = new ServiceCollection();
        services.Configure<DeviceCommandQueueOptions>(configuration.GetSection("CommandQueue"));
        services.Configure<MqttBrokerSettings>(configuration.GetSection("Mqtt"));
        var environment = CreateEnvironment(Environments.Development);

        TelemetryWorkerActivationPolicy.Configure(services, configuration, environment.Object);
        using var provider = services.BuildServiceProvider();

        Assert.True(provider.GetRequiredService<IOptions<AlertEngineOptions>>().Value.Enabled);
        Assert.True(provider.GetRequiredService<IOptions<HourlySensorAggregationOptions>>().Value.Enabled);
        Assert.False(provider.GetRequiredService<IOptions<DeviceCommandQueueOptions>>().Value.CommandCreationEnabled);
        var mqtt = provider.GetRequiredService<IOptions<MqttBrokerSettings>>().Value;
        Assert.False(mqtt.CommandDispatchEnabled);
        Assert.Equal(string.Empty, mqtt.AcknowledgementTopicFilter);
    }

    private static (AlertEngineOptions Alerts, HourlySensorAggregationOptions Aggregation) Configure(
        IDictionary<string, string?> values,
        string environmentName)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        TelemetryWorkerActivationPolicy.Configure(services, configuration, CreateEnvironment(environmentName).Object);
        using var provider = services.BuildServiceProvider();
        return (
            provider.GetRequiredService<IOptions<AlertEngineOptions>>().Value,
            provider.GetRequiredService<IOptions<HourlySensorAggregationOptions>>().Value);
    }

    private static Mock<IHostEnvironment> CreateEnvironment(string environmentName)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.EnvironmentName).Returns(environmentName);
        return environment;
    }
}
