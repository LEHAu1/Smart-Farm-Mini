#pragma once

#include <Arduino.h>

namespace config {
// Copy to config.h. Replace all local placeholders before building.
constexpr char WifiSsid[] = "REPLACE_W";
constexpr char WifiPassword[] = "REPLACE_WITH_WIFI_PASSWORD";
constexpr char DeviceCode[] = "REPLACE_WITH_REGISTERED_DEVICE_CODE";

// Smart Farm Mini EMQX Cloud deployment for telemetry.
constexpr char MqttHost[] = "w9d01192.ala.asia-southeast1.emqxsl.com";
constexpr uint16_t MqttPort = 8883;
constexpr char MqttUsername[] = "REPLACE_WITH_MQTT_USERNAME";
constexpr char MqttPassword[] = "REPLACE_WITH_MQTT_PASSWORD";
constexpr bool MqttUseTls = true;
// Telemetry-only mode never subscribes to commands or publishes acknowledgements.
constexpr bool TelemetryOnly = true;
// Hardware integration is intentionally inert until the actual board, driver,
// relay wiring, polarity, and no-pulse boot sequence have been verified.
#define SMARTFARM_ACTUATOR_ENABLED 0
#define SMARTFARM_ACTUATOR_BOARD_WIRING_VERIFIED 0
#define SMARTFARM_ACTUATOR_RELAY_PIN -1
// 0 = Unknown, 1 = ActiveHigh, 2 = ActiveLow. Keep Unknown until measured.
#define SMARTFARM_ACTUATOR_RELAY_POLARITY 0
#define SMARTFARM_ACTUATOR_MAX_RUNTIME_MS 0
// DigiCert Global Root G2 validates the deployment certificate chain.
constexpr char MqttRootCa[] = R"PEM(
-----BEGIN CERTIFICATE-----
MIIDjjCCAnagAwIBAgIQAzrx5qcRqaC7KGSxHQn65TANBgkqhkiG9w0BAQsFADBh
MQswCQYDVQQGEwJVUzEVMBMGA1UEChMMRGlnaUNlcnQgSW5jMRkwFwYDVQQLExB3
d3cuZGlnaWNlcnQuY29tMSAwHgYDVQQDExdEaWdpQ2VydCBHbG9iYWwgUm9vdCBH
MjAeFw0xMzA4MDExMjAwMDBaFw0zODAxMTUxMjAwMDBaMGExCzAJBgNVBAYTAlVT
MRUwEwYDVQQKEwxEaWdpQ2VydCBJbmMxGTAXBgNVBAsTEHd3dy5kaWdpY2VydC5j
b20xIDAeBgNVBAMTF0RpZ2lDZXJ0IEdsb2JhbCBSb290IEcyMIIBIjANBgkqhkiG
9w0BAQEFAAOCAQ8AMIIBCgKCAQEAuzfNNNx7a8myaJCtSnX/RrohCgiN9RlUyfuI
2/Ou8jqJkTx65qsGGmvPrC3oXgkkRLpimn7Wo6h+4FR1IAWsULecYxpsMNzaHxmx
1x7e/dfgy5SDN67sH0NO3Xss0r0upS/kqbitOtSZpLYl6ZtrAGCSYP9PIUkY92eQ
q2EGnI/yuum06ZIya7XzV+hdG82MHauVBJVJ8zUtluNJbd134/tJS7SsVQepj5Wz
tCO7TG1F8PapspUwtP1MVYwnSlcUfIKdzXOS0xZKBgyMUNGPHgm+F6HmIcr9g+UQ
vIOlCsRnKPZzFBQ9RnbDhxSJITRNrw9FDKZJobq7nMWxM4MphQIDAQABo0IwQDAP
BgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwIBhjAdBgNVHQ4EFgQUTiJUIBiV
5uNu5g/6+rkS7QYXjzkwDQYJKoZIhvcNAQELBQADggEBAGBnKJRvDkhj6zHd6mcY
1Yl9PMWLSn/pvtsrF9+wX3N3KjITOYFnQoQj8kVnNeyIv/iPsGEMNKSuIEyExtv4
NeF22d+mQrvHRAiGfzZ0JFrabA0UWTW98kndth/Jsw1HKj2ZL7tcu7XUIOGZX1NG
Fdtom/DzMNU+MeKNhJ7jitralj41E6Vf8PlwUHBHQRFXGU7Aj64GxJUTFy8bJZ91
8rGOmaFvE7FBcf6IKshPECBV1/MUReXgRPTqh5Uykw7+U0b6LJ3/iyK5S9kJRaTe
pLiaWN0bfVKfjllDiIGknibVb63dDcY3fe0Dkhvld1927jyNxF1WW6LZZm6zNTfl
MrY=
-----END CERTIFICATE-----
)PEM";

constexpr uint8_t DhtDataPin = 4;
constexpr uint8_t FloatSwitchPin = 27;
constexpr bool FloatClosedMeansWaterPresent = false;
constexpr float WaterPresentPercent = 100.0F;
constexpr float WaterAbsentPercent = 0.0F;
constexpr uint32_t SampleIntervalMs = 10000;
constexpr uint32_t WifiRetryIntervalMs = 10000;
constexpr uint32_t MqttRetryIntervalMs = 5000;
constexpr uint8_t PendingQueueCapacity = 4;
}  // namespace config

// Replace both values only with stable measurements from this actual probe:
// one in dry soil and one in a controlled moist-soil reference. They are equal
// sentinels by default, so SoilMoisture telemetry remains disabled.
#define SMARTFARM_SOIL_MOISTURE_DRY_ADC 0xFFFF
#define SMARTFARM_SOIL_MOISTURE_WET_ADC 0xFFFF
