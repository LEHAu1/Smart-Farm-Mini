#pragma once

#include "actuator_safety_core.h"

#ifdef ARDUINO
#include <Arduino.h>
#endif

namespace smartfarm::actuator {

// Small hardware seam used by tests and the Arduino adapter. No GPIO is touched
// unless the explicit hardware configuration passes every safety check.
class GpioDriver {
 public:
  virtual ~GpioDriver() = default;
  virtual bool writeLatch(int pin, bool high) = 0;
  virtual bool configureOutput(int pin) = 0;
};

class ConfigurableGpioOutput final : public Output {
 public:
  ConfigurableGpioOutput(HardwareConfiguration configuration, GpioDriver& driver)
      : configuration_(configuration), driver_(driver) {}

  bool setEnergized(bool energized) override {
    if (!configuration_.isValid()) return false;
    const bool activeLevel = configuration_.polarity == RelayPolarity::ActiveHigh;
    const bool level = energized ? activeLevel : !activeLevel;

    // Set the output latch to its verified inactive level before switching the
    // pin from input to output, preventing an intentional boot pulse.
    if (!ready_) {
      if (energized || !driver_.writeLatch(configuration_.relayPin, level) ||
          !driver_.configureOutput(configuration_.relayPin))
        return false;
      ready_ = true;
      return true;
    }

    return driver_.writeLatch(configuration_.relayPin, level);
  }

  bool ready() const { return ready_; }

 private:
  HardwareConfiguration configuration_;
  GpioDriver& driver_;
  bool ready_ = false;
};

#ifdef ARDUINO
class ArduinoGpioDriver final : public GpioDriver {
 public:
  bool writeLatch(int pin, bool high) override {
    if (!HardwareConfiguration::isConservativeEsp32OutputPin(pin)) return false;
    digitalWrite(pin, high ? HIGH : LOW);
    return true;
  }

  bool configureOutput(int pin) override {
    if (!HardwareConfiguration::isConservativeEsp32OutputPin(pin)) return false;
    pinMode(pin, OUTPUT);
    return true;
  }
};
#endif

}  // namespace smartfarm::actuator
