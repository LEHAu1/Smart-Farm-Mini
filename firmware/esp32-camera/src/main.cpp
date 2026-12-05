#include <Arduino.h>
#include <cstdio>
#include <cstring>
#include <WebServer.h>
#include <WiFi.h>
#include "esp_camera.h"

#if __has_include("camera_secrets.h")
#include <camera_secrets.h>
#else
#include <camera_secrets.example.h>
#endif

namespace {
constexpr int kPwdn = 32;
constexpr int kReset = -1;
constexpr int kXclk = 0;
constexpr int kSiod = 26;
constexpr int kSioc = 27;
constexpr int kY2 = 5;
constexpr int kY3 = 18;
constexpr int kY4 = 19;
constexpr int kY5 = 21;
constexpr int kY6 = 36;
constexpr int kY7 = 39;
constexpr int kY8 = 34;
constexpr int kY9 = 35;
constexpr int kVsync = 25;
constexpr int kHref = 23;
constexpr int kPclk = 22;
constexpr uint32_t kWifiRetryMs = 10000;
constexpr uint32_t kCameraRetryMs = 15000;
constexpr size_t kMinimumTokenLength = 32;
constexpr size_t kMaximumJpegBytes = 256U * 1024U;
constexpr uint32_t kMaximumAllowedStreamSeconds = 120;
constexpr uint32_t kConfiguredStreamSeconds = CAMERA_MAX_STREAM_SECONDS < kMaximumAllowedStreamSeconds
    ? CAMERA_MAX_STREAM_SECONDS
    : kMaximumAllowedStreamSeconds;
constexpr uint8_t kFrameFailuresBeforeReinitialize = 3;

WebServer server(CAMERA_HTTP_PORT);
bool cameraReady = false;
uint8_t consecutiveFrameFailures = 0;
uint32_t lastWifiAttemptMs = 0;
uint32_t lastCameraAttemptMs = 0;

void noteFrameFailure() {
  if (consecutiveFrameFailures < kFrameFailuresBeforeReinitialize) {
    ++consecutiveFrameFailures;
  }
  if (consecutiveFrameFailures >= kFrameFailuresBeforeReinitialize && cameraReady) {
    Serial.println("Repeated frame capture failures; camera will be reinitialized.");
    esp_camera_deinit();
    cameraReady = false;
    consecutiveFrameFailures = 0;
    lastCameraAttemptMs = millis();
  }
}

void noteFrameSuccess() {
  consecutiveFrameFailures = 0;
}

bool isPlaceholder(const char* value) {
  return value == nullptr || value[0] == '\0' || strstr(value, "REPLACE_WITH_") != nullptr;
}

bool configurationIsValid() {
  return !isPlaceholder(WIFI_SSID) &&
         !isPlaceholder(WIFI_PASSWORD) &&
         !isPlaceholder(CAMERA_ACCESS_TOKEN) &&
         strlen(CAMERA_ACCESS_TOKEN) >= kMinimumTokenLength &&
         CAMERA_MAX_STREAM_SECONDS > 0;
}

bool constantTimeEquals(const char* actual, const char* expected) {
  if (actual == nullptr || expected == nullptr) return false;
  const size_t actualLength = strlen(actual);
  const size_t expectedLength = strlen(expected);
  size_t difference = actualLength ^ expectedLength;
  const size_t length = actualLength > expectedLength ? actualLength : expectedLength;
  for (size_t i = 0; i < length; ++i) {
    const unsigned char a = i < actualLength ? static_cast<unsigned char>(actual[i]) : 0;
    const unsigned char b = i < expectedLength ? static_cast<unsigned char>(expected[i]) : 0;
    difference |= static_cast<size_t>(a ^ b);
  }
  return difference == 0;
}

bool authorized() {
  String supplied = server.header("Authorization");
  const String prefix = "Bearer ";
  if (!supplied.startsWith(prefix)) return false;
  const String token = supplied.substring(prefix.length());
  return constantTimeEquals(token.c_str(), CAMERA_ACCESS_TOKEN);
}

void sendJsonError(int status, const char* message) {
  server.send(status, "application/json", String("{\"error\":\"") + message + "\"}");
}

bool cameraInitialize() {
  camera_config_t config = {};
  config.ledc_channel = LEDC_CHANNEL_0;
  config.ledc_timer = LEDC_TIMER_0;
  config.pin_d0 = kY2;
  config.pin_d1 = kY3;
  config.pin_d2 = kY4;
  config.pin_d3 = kY5;
  config.pin_d4 = kY6;
  config.pin_d5 = kY7;
  config.pin_d6 = kY8;
  config.pin_d7 = kY9;
  config.pin_xclk = kXclk;
  config.pin_pclk = kPclk;
  config.pin_vsync = kVsync;
  config.pin_href = kHref;
  config.pin_sccb_sda = kSiod;
  config.pin_sccb_scl = kSioc;
  config.pin_pwdn = kPwdn;
  config.pin_reset = kReset;
  config.xclk_freq_hz = 20000000;
  config.pixel_format = PIXFORMAT_JPEG;
  config.grab_mode = CAMERA_GRAB_LATEST;
  config.fb_location = psramFound() ? CAMERA_FB_IN_PSRAM : CAMERA_FB_IN_DRAM;
  config.frame_size = psramFound() ? FRAMESIZE_VGA : FRAMESIZE_QVGA;
  config.jpeg_quality = 12;
  config.fb_count = psramFound() ? 2 : 1;

  const esp_err_t result = esp_camera_init(&config);
  if (result != ESP_OK) {
    Serial.printf("Camera initialization failed (0x%x).\n", result);
    return false;
  }
  return true;
}

bool writeAll(WiFiClient& client, const uint8_t* data, size_t length) {
  size_t sent = 0;
  while (sent < length && client.connected()) {
    const size_t count = client.write(data + sent, length - sent);
    if (count == 0) return false;
    sent += count;
    yield();
  }
  return sent == length;
}

bool writeChunk(WiFiClient& client, const uint8_t* data, size_t length) {
  char sizeLine[18];
  const int sizeLineLength = snprintf(sizeLine, sizeof(sizeLine), "%x\r\n", static_cast<unsigned int>(length));
  if (sizeLineLength <= 0 || !client.connected()) return false;
  if (!writeAll(client, reinterpret_cast<const uint8_t*>(sizeLine), static_cast<size_t>(sizeLineLength))) return false;
  if (!writeAll(client, data, length)) return false;
  static const uint8_t ending[] = "\r\n";
  return writeAll(client, ending, sizeof(ending) - 1);
}

void handleHealth() {
  const int status = configurationIsValid() && cameraReady && WiFi.status() == WL_CONNECTED ? 200 : 503;
  const String body = String("{\"ready\":") + (status == 200 ? "true" : "false") +
      ",\"wifiConnected\":" + (WiFi.status() == WL_CONNECTED ? "true" : "false") +
      ",\"cameraReady\":" + (cameraReady ? "true" : "false") + "}";
  server.send(status, "application/json", body);
}

void handleSnapshot() {
  if (!authorized()) {
    server.sendHeader("WWW-Authenticate", "Bearer");
    sendJsonError(401, "unauthorized");
    return;
  }
  if (!cameraReady || WiFi.status() != WL_CONNECTED) {
    sendJsonError(503, "camera_unavailable");
    return;
  }

  camera_fb_t* frame = esp_camera_fb_get();
  if (frame == nullptr) {
    noteFrameFailure();
    sendJsonError(503, "frame_unavailable");
    return;
  }
  noteFrameSuccess();
  if (frame->len == 0 || frame->len > kMaximumJpegBytes) {
    esp_camera_fb_return(frame);
    sendJsonError(413, "frame_too_large");
    return;
  }
  server.sendHeader("Cache-Control", "no-store, max-age=0");
  server.setContentLength(frame->len);
  server.send(200, "image/jpeg", "");
  WiFiClient client = server.client();
  writeAll(client, frame->buf, frame->len);
  esp_camera_fb_return(frame);
}

void handleStream() {
  if (!authorized()) {
    server.sendHeader("WWW-Authenticate", "Bearer");
    sendJsonError(401, "unauthorized");
    return;
  }
  if (!cameraReady || WiFi.status() != WL_CONNECTED) {
    sendJsonError(503, "camera_unavailable");
    return;
  }
  WiFiClient client = server.client();
  client.setTimeout(2);
  static const char response[] =
      "HTTP/1.1 200 OK\r\n"
      "Content-Type: multipart/x-mixed-replace; boundary=frame\r\n"
      "Transfer-Encoding: chunked\r\n"
      "Cache-Control: no-store\r\n"
      "Connection: close\r\n\r\n";
  if (!writeAll(client, reinterpret_cast<const uint8_t*>(response), sizeof(response) - 1)) {
    client.stop();
    return;
  }

  const uint32_t startedAt = millis();
  while (client.connected() && WiFi.status() == WL_CONNECTED &&
         millis() - startedAt < kConfiguredStreamSeconds * 1000U) {
    camera_fb_t* frame = esp_camera_fb_get();
    if (frame == nullptr) {
      noteFrameFailure();
      if (!cameraReady) break;
      delay(50);
      continue;
    }
    noteFrameSuccess();
    if (frame->len == 0 || frame->len > kMaximumJpegBytes) {
      esp_camera_fb_return(frame);
      delay(30);
      continue;
    }
    static const char frameHeaders[] = "--frame\r\nContent-Type: image/jpeg\r\n";
    char lengthHeader[48];
    const int lengthHeaderSize = snprintf(lengthHeader, sizeof(lengthHeader), "Content-Length: %u\r\n\r\n", static_cast<unsigned int>(frame->len));
    bool okay = writeChunk(client, reinterpret_cast<const uint8_t*>(frameHeaders), sizeof(frameHeaders) - 1);
    if (okay && lengthHeaderSize > 0)
      okay = writeChunk(client, reinterpret_cast<const uint8_t*>(lengthHeader), static_cast<size_t>(lengthHeaderSize));
    if (okay) okay = writeChunk(client, frame->buf, frame->len);
    static const char separator[] = "\r\n";
    if (okay) okay = writeChunk(client, reinterpret_cast<const uint8_t*>(separator), sizeof(separator) - 1);
    esp_camera_fb_return(frame);
    if (!okay) break;
    delay(30);
  }

  if (client.connected()) {
    static const uint8_t finish[] = "0\r\n\r\n";
    writeAll(client, finish, sizeof(finish) - 1);
    client.stop();
  }
}

void handleNotFound() {
  sendJsonError(404, "not_found");
}

void connectWifi() {
  lastWifiAttemptMs = millis();
  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  Serial.println("Connecting to configured Wi-Fi.");
}

void setupRoutes() {
  const char* headerKeys[] = {"Authorization"};
  server.collectHeaders(headerKeys, 1);
  server.on("/health", HTTP_GET, handleHealth);
  server.on("/snapshot.jpg", HTTP_GET, handleSnapshot);
  server.on("/stream", HTTP_GET, handleStream);
  server.onNotFound(handleNotFound);
  server.begin();
  Serial.printf("Camera HTTP service listening on port %u.\n", CAMERA_HTTP_PORT);
}
}  // namespace

void setup() {
  Serial.begin(115200);
  delay(100);
  Serial.println("Smart Farm camera reference firmware starting.");
  if (!configurationIsValid()) {
    Serial.println("Camera configuration is incomplete; network and camera remain disabled.");
    return;
  }

  connectWifi();
  setupRoutes();
}

void loop() {
  if (!configurationIsValid()) {
    delay(1000);
    return;
  }
  server.handleClient();

  const uint32_t now = millis();
  if (WiFi.status() != WL_CONNECTED && now - lastWifiAttemptMs >= kWifiRetryMs) {
    connectWifi();
  }

  if (WiFi.status() == WL_CONNECTED && !cameraReady && now - lastCameraAttemptMs >= kCameraRetryMs) {
    lastCameraAttemptMs = now;
    cameraReady = cameraInitialize();
    if (cameraReady) Serial.println("Camera sensor initialized.");
  }

  delay(2);
}
