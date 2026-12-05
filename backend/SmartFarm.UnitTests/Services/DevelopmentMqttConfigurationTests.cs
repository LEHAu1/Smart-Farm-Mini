using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Infrastructure;
using SmartFarm.Infrastructure.Mqtt;
using System.Text.Json;

namespace SmartFarm.UnitTests.Services;

public sealed class DevelopmentMqttConfigurationTests
{
    [Fact]
    public void DevelopmentSettings_KeepTelemetryEnabledAndCommandPathsDisabled()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FindDevelopmentSettingsPath()));
        var root = document.RootElement;
        var mqtt = root.GetProperty("Mqtt");
        var commandQueue = root.GetProperty("CommandQueue");

        Assert.True(mqtt.GetProperty("Enabled").GetBoolean());
        Assert.Equal("w9d01192.ala.asia-southeast1.emqxsl.com", mqtt.GetProperty("Host").GetString());
        Assert.Equal(8883, mqtt.GetProperty("Port").GetInt32());
        Assert.True(mqtt.GetProperty("UseTls").GetBoolean());
        Assert.Equal("smartfarm_backend", mqtt.GetProperty("Username").GetString());
        Assert.Equal("smartfarm/device/FARM-ESP32-001/telemetry", mqtt.GetProperty("TelemetryTopicFilter").GetString());
        Assert.Equal("FARM-ESP32-001", mqtt.GetProperty("TelemetryDeviceCode").GetString());
        Assert.Equal(string.Empty, mqtt.GetProperty("AcknowledgementTopicFilter").GetString());
        Assert.False(mqtt.GetProperty("CommandDispatchEnabled").GetBoolean());
        Assert.False(mqtt.TryGetProperty("CommandCreationEnabled", out _));
        Assert.False(commandQueue.GetProperty("CommandCreationEnabled").GetBoolean());
        Assert.Equal(10, commandQueue.GetProperty("PendingCommandExpiryMinutes").GetInt32());
        Assert.False(mqtt.TryGetProperty("Password", out _));

        var workers = root.GetProperty("RuntimeWorkers");
        Assert.False(workers.GetProperty("EnableInDevelopment").GetBoolean());
        Assert.False(root.GetProperty("SensorAggregation").GetProperty("Enabled").GetBoolean());
        Assert.False(root.GetProperty("AlertEngine").GetProperty("Enabled").GetBoolean());
    }

    [Fact]
    public void NormalDevelopmentLaunchProfiles_PinCommandPathsAndAckSubscriptionOff()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FindLaunchSettingsPath()));
        foreach (var profileName in new[] { "http", "https" })
        {
            var environment = document.RootElement.GetProperty("profiles")
                .GetProperty(profileName).GetProperty("environmentVariables");
            Assert.Equal("false", environment.GetProperty("CommandQueue__CommandCreationEnabled").GetString());
            Assert.Equal("false", environment.GetProperty("Mqtt__CommandDispatchEnabled").GetString());
            Assert.Equal(string.Empty, environment.GetProperty("Mqtt__AcknowledgementTopicFilter").GetString());
        }
    }

    [Fact]
    public void MonitoringLaunchProfile_OptsIntoWorkersButKeepsCommandPathsDisabled()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FindLaunchSettingsPath()));
        var environment = document.RootElement.GetProperty("profiles")
            .GetProperty("http-monitoring").GetProperty("environmentVariables");

        Assert.Equal("Development", environment.GetProperty("ASPNETCORE_ENVIRONMENT").GetString());
        Assert.Equal("true", environment.GetProperty("RuntimeWorkers__EnableInDevelopment").GetString());
        Assert.Equal("true", environment.GetProperty("SensorAggregation__Enabled").GetString());
        Assert.Equal("true", environment.GetProperty("AlertEngine__Enabled").GetString());
        Assert.Equal("false", environment.GetProperty("CommandQueue__CommandCreationEnabled").GetString());
        Assert.Equal("false", environment.GetProperty("Mqtt__CommandDispatchEnabled").GetString());
        Assert.Equal(string.Empty, environment.GetProperty("Mqtt__AcknowledgementTopicFilter").GetString());
    }

    [Fact]
    public void InfrastructureBinding_UsesCommandQueueSectionAndDevelopmentSafetyValues()
    {
        var configuration = CreateConfiguration(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=127.0.0.1;Database=NeverOpened;Integrated Security=True",
            },
            includeDevelopmentSettings: true);

        var (queue, mqtt) = ResolveOptions(configuration);

        Assert.False(queue.CommandCreationEnabled);
        Assert.Equal(10, queue.PendingCommandExpiryMinutes);
        Assert.False(mqtt.CommandDispatchEnabled);
        Assert.Equal(string.Empty, mqtt.AcknowledgementTopicFilter);
        Assert.Equal("smartfarm/device/FARM-ESP32-001/telemetry", mqtt.TelemetryTopicFilter);
        Assert.Null(mqtt.Password);
    }

    [Fact]
    public void MissingOrInvalidSafetySettings_FailClosedAndIgnoreLegacyMqttCreationKey()
    {
        var configuration = CreateConfiguration(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=127.0.0.1;Database=NeverOpened;Integrated Security=True",
            ["Mqtt:CommandCreationEnabled"] = "true",
            ["Mqtt:CommandDispatchEnabled"] = "invalid",
            ["CommandQueue:CommandCreationEnabled"] = "invalid",
        });

        var (queue, mqtt) = ResolveOptions(configuration);

        Assert.False(queue.CommandCreationEnabled);
        Assert.False(mqtt.CommandDispatchEnabled);
        Assert.Equal(string.Empty, mqtt.AcknowledgementTopicFilter);
    }

    [Fact]
    public void HigherPrioritySafetyOverrides_RemainDisabled()
    {
        var lowerPriority = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=127.0.0.1;Database=NeverOpened;Integrated Security=True",
            ["CommandQueue:CommandCreationEnabled"] = "true",
            ["Mqtt:CommandDispatchEnabled"] = "true",
            ["Mqtt:AcknowledgementTopicFilter"] = "smartfarm/device/+/ack",
        };
        var finalSafetyLayer = new Dictionary<string, string?>
        {
            ["CommandQueue:CommandCreationEnabled"] = "false",
            ["Mqtt:CommandDispatchEnabled"] = "false",
            ["Mqtt:AcknowledgementTopicFilter"] = "",
        };
        var configuration = CreateConfiguration(lowerPriority, finalSafetyLayer);

        var (queue, mqtt) = ResolveOptions(configuration);

        Assert.False(queue.CommandCreationEnabled);
        Assert.False(mqtt.CommandDispatchEnabled);
        Assert.Equal(string.Empty, mqtt.AcknowledgementTopicFilter);
    }

    private static IConfiguration CreateConfiguration(
        IDictionary<string, string?> firstLayer,
        IDictionary<string, string?>? secondLayer = null,
        bool includeDevelopmentSettings = false)
    {
        var builder = new ConfigurationBuilder();
        if (includeDevelopmentSettings)
            builder.AddJsonFile(FindDevelopmentSettingsPath(), optional: false, reloadOnChange: false);
        builder.AddInMemoryCollection(firstLayer);
        if (secondLayer is not null)
            builder.AddInMemoryCollection(secondLayer);
        return builder.Build();
    }

    private static (DeviceCommandQueueOptions Queue, MqttBrokerSettings Mqtt) ResolveOptions(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(configuration);
        using var provider = services.BuildServiceProvider();
        return (
            provider.GetRequiredService<DeviceCommandQueueOptions>(),
            provider.GetRequiredService<IOptions<MqttBrokerSettings>>().Value);
    }

    private static string FindDevelopmentSettingsPath() =>
        Path.Combine(AppContext.BaseDirectory, "TestData", "appsettings.Development.json");

    private static string FindLaunchSettingsPath() =>
        Path.Combine(AppContext.BaseDirectory, "TestData", "launchSettings.json");
}
