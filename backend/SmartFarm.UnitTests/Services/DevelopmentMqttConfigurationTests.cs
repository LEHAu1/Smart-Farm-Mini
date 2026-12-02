using System.Text.Json;

namespace SmartFarm.UnitTests.Services;

public sealed class DevelopmentMqttConfigurationTests
{
    [Fact]
    public void DevelopmentSettings_TargetThePhysicalTelemetryDeviceWithoutEnablingCommands()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FindDevelopmentSettingsPath()));
        var mqtt = document.RootElement.GetProperty("Mqtt");

        Assert.True(mqtt.GetProperty("Enabled").GetBoolean());
        Assert.Equal("w9d01192.ala.asia-southeast1.emqxsl.com", mqtt.GetProperty("Host").GetString());
        Assert.Equal(8883, mqtt.GetProperty("Port").GetInt32());
        Assert.True(mqtt.GetProperty("UseTls").GetBoolean());
        Assert.Equal("smartfarm_backend", mqtt.GetProperty("Username").GetString());
        Assert.Equal("smartfarm/device/FARM-ESP32-001/telemetry", mqtt.GetProperty("TelemetryTopicFilter").GetString());
        Assert.Equal("FARM-ESP32-001", mqtt.GetProperty("TelemetryDeviceCode").GetString());
        Assert.Equal(string.Empty, mqtt.GetProperty("AcknowledgementTopicFilter").GetString());
        Assert.False(mqtt.GetProperty("CommandCreationEnabled").GetBoolean());
        Assert.False(mqtt.GetProperty("CommandDispatchEnabled").GetBoolean());
        Assert.False(mqtt.TryGetProperty("Password", out _));
    }

    private static string FindDevelopmentSettingsPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "TestData", "appsettings.Development.json");
    }
}
