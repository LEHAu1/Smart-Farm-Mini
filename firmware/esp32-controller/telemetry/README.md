# ESP32 telemetry firmware

This PlatformIO project publishes telemetry for the assembled demo sensors to
`smartfarm/device/{DeviceCode}/telemetry` using QoS 1.

## Local configuration and build

1. Copy `include/config.example.h` to `include/config.h`.
2. Set Wi-Fi credentials, the registered device code, broker host and
   per-device MQTT credentials. Keep the local `config.h` private; Git ignores it.
   DeviceCode must match the Backend rule `[A-Za-z0-9_-]{1,50}` exactly; do not
   include spaces.
3. Keep TLS enabled. For EMQX Cloud, use the deployment endpoint on port 8883
   and download the CA certificate for that deployment from the EMQX Cloud
   console. Do not reuse the Backend username for the device. The firmware
   refuses TLS MQTT while the CA is a placeholder or UTC is unsynchronized,
   and retries time synchronization before connecting.
4. From this directory, run `pio run` to build for `esp32dev`.

## YL-69 relative calibration

The firmware averages eight GPIO34 ADC samples. It publishes a relative
`SoilMoisture` percentage only when both `SMARTFARM_SOIL_MOISTURE_DRY_ADC` and
`SMARTFARM_SOIL_MOISTURE_WET_ADC` are set to distinct, in-range measurements in
the local `config.h`. The tracked example uses equal invalid sentinels and
therefore does not publish a percentage. Measure the probe in dry soil and a
controlled moist-soil reference; do not use direct immersion in water. Record
several stable samples for each condition and obtain operator approval before
placing the measured endpoints in the ignored local config. Firmware flashing
requires separate approval.

For read-only sampling with an already-running telemetry firmware, open the
existing serial monitor at 115200 baud and record at least 30 consecutive
`YL-69 raw ADC diagnostic` values for each soil condition. Keep probe type,
insertion depth, soil and compaction comparable; do not touch the relay or pump.
Each serial value is already an average of eight ADC conversions; it is not an
electrical voltage measurement. Before sampling, verify that sensor AO cannot
exceed the ESP32 GPIO34 input range and that the module uses the intended
low-voltage rail. If wiring or voltage cannot be confirmed, stop and do not
connect AO to the ESP32.

The Dashboard keeps soil readings hidden behind the public, nonsecret
`VITE_SOIL_MOISTURE_CALIBRATED` setting. It defaults to false; set it to `true`
only after the probe has been physically calibrated and approved. With the flag
true, the Dashboard displays the latest persisted/realtime value, or
`Chưa có dữ liệu` until one arrives.

The project pins the PlatformIO ESP32 platform and library versions in
`platformio.ini`. Do not share or commit a populated `config.h`.

## Telemetry scope

- DHT11 readings publish as `AirTemperature` (`°C`) and `AirHumidity` (`%`).
- The two-wire float publishes `WaterLevel` as a binary value: `100%` means
  `waterPresent`, and `0%` means absent, using the configured contact mapping.
- YL-69 readings are omitted until distinct dry-soil and moist-soil ADC
  endpoints have been measured for this probe. Raw ADC values and direct-water
  immersion readings are not moisture percentages. The example configuration
  uses invalid equal sentinels; keep them that way until operator measurements
  are collected and explicitly approved. Either ADC polarity is supported.
- A bounded in-memory queue retries unacknowledged QoS 1 samples. Pending data
  is lost on power reset.
- With `TelemetryOnly=true` (the tracked example default), the firmware publishes
  telemetry only. It does not subscribe to command topics, publish ACKs, parse
  commands, or control the relay/pump. Do not treat this build as evidence that
  command delivery or actuator behavior is available.

## Host protocol helper tests

`tests/command_protocol_tests.cpp` exercises root-level JSON parsing, UTC expiry,
action allowlisting, and duplicate ACK retention without Arduino or hardware.
On a host with a C++17 compiler, compile and run it with:

```sh
c++ -std=c++17 tests/command_protocol_tests.cpp -o command_protocol_tests
./command_protocol_tests
```

Current verification: `pio run` succeeded on the Windows host after removing
PlatformIO's default `-std=gnu++11` flag and keeping `-std=gnu++17`. The host
protocol test was not run because no host C++ compiler is available in this
environment. This was a compile-only build; firmware was not uploaded and no
hardware or MQTT broker was contacted.
