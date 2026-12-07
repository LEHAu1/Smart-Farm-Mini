#pragma once

#include "command_protocol.h"

#include <cstdint>
#include <cstring>

// Portable safety state machine. It deliberately has no GPIO/Arduino output
// implementation. Physical output remains disabled until board wiring,
// polarity, and safe boot behavior are verified and a reviewed adapter exists.
namespace smartfarm::actuator {

constexpr uint32_t AbsoluteMaximumRuntimeMs = 10U * 60U * 1000U;
constexpr int64_t MaximumCommandAgeSeconds = 10 * 60;

enum class RelayPolarity : uint8_t { Unknown, ActiveHigh, ActiveLow };

struct HardwareConfiguration {
  bool enabled = false;
  bool boardAndWiringVerified = false;
  int relayPin = -1;
  RelayPolarity polarity = RelayPolarity::Unknown;
  uint32_t maximumRuntimeMs = 0;

  static bool isConservativeEsp32OutputPin(int pin) {
    // Allow only ordinary output-capable GPIOs that avoid ESP32 flash pins
    // (6-11), input-only pins (34+), boot-strap pins, UART0, and the current
    // firmware's sensor pins. Board-specific wiring must still be verified.
    switch (pin) {
      case 13:
      case 14:
      case 16:
      case 17:
      case 18:
      case 19:
      case 21:
      case 22:
      case 23:
      case 25:
      case 26:
      case 32:
      case 33:
        return true;
      default:
        return false;
    }
  }

  bool isValid() const {
    return enabled && boardAndWiringVerified &&
           isConservativeEsp32OutputPin(relayPin) &&
           polarity != RelayPolarity::Unknown && maximumRuntimeMs > 0 &&
           maximumRuntimeMs <= AbsoluteMaximumRuntimeMs;
  }
};

struct SafetyInputs {
  bool networkAvailable = false;
  bool waterAvailable = false;
  bool sensorsValid = false;
  bool trustedUtcAvailable = false;
};

struct Command {
  const char* commandId = nullptr;
  const char* action = nullptr;
  int64_t createdAtEpoch = 0;
};

// Implementations must persist a successful claim before returning true.
// If persistent storage is unavailable, claim() must return false.
class PersistentCommandStore {
 public:
  virtual ~PersistentCommandStore() = default;
  virtual bool isReady() const = 0;
  virtual bool isClaimed(const char* commandId) const = 0;
  enum class ClaimResult : uint8_t { Claimed, AlreadyClaimed, Unavailable };
  virtual ClaimResult claim(const char* commandId, int64_t expiresAtEpoch,
                            int64_t nowEpoch) = 0;
};

// Injected only. This repository intentionally supplies no GPIO adapter.
class Output {
 public:
  virtual ~Output() = default;
  virtual bool setEnergized(bool energized) = 0;
};

enum class Outcome : uint8_t {
  Disabled,
  InvalidConfiguration,
  RejectedInvalidCommand,
  RejectedExpired,
  RejectedDuplicate,
  DeduplicationUnavailable,
  RejectedInterlock,
  RejectedAlreadyRunning,
  Started,
  Stopped,
  Running,
  TimedOut,
  SafetyStopped,
  OutputFailure
};

class SafetyCore {
 public:
  SafetyCore(HardwareConfiguration configuration, Output& output,
             PersistentCommandStore& commandStore)
      : configuration_(configuration), output_(output), commandStore_(commandStore) {
    // Never call an output adapter until the board, wiring, pin, and polarity
    // have been explicitly verified. An unknown active-low adapter cannot infer
    // that a generic "false" write is electrically safe.
    if (configuration_.isValid()) {
      // Every configured construction/reboot begins in OFF. Never restore ON.
      outputReady_ = output_.setEnergized(false);
      offPending_ = !outputReady_;
    }
  }

  bool isRunning() const { return running_; }
  bool outputReady() const { return outputReady_; }

  Outcome process(const Command& command, int64_t nowEpoch, uint32_t nowMs,
                  const SafetyInputs& inputs) {
    const Outcome safety = tick(nowMs, inputs);

    if (isStopAction(command.action)) {
      // STOP is idempotent and has priority over duplicate/expiry checks.
      return forceOff() ? Outcome::Stopped : Outcome::OutputFailure;
    }
    if (safety == Outcome::TimedOut || safety == Outcome::SafetyStopped)
      return Outcome::RejectedInterlock;
    if (safety == Outcome::OutputFailure) return Outcome::OutputFailure;

    if (!isStartAction(command.action) || !smartfarm::commands::isValidCommandId(command.commandId))
      return Outcome::RejectedInvalidCommand;
    if (!configuration_.enabled) return Outcome::Disabled;
    if (!configuration_.isValid()) return Outcome::InvalidConfiguration;
    if (!outputReady_) return Outcome::OutputFailure;
    if (safety == Outcome::SafetyStopped || !allInterlocksClear(inputs))
      return Outcome::RejectedInterlock;
    if (!inputs.trustedUtcAvailable || nowEpoch <= 0) return Outcome::RejectedExpired;

    const auto timestamp = smartfarm::commands::validateTimestamp(
        command.createdAtEpoch, nowEpoch, MaximumCommandAgeSeconds);
    if (timestamp != smartfarm::commands::TimestampValidity::Valid)
      return Outcome::RejectedExpired;
    if (!commandStore_.isReady()) return Outcome::DeduplicationUnavailable;
    if (commandStore_.isClaimed(command.commandId)) return Outcome::RejectedDuplicate;
    if (running_) return Outcome::RejectedAlreadyRunning;

    const int64_t expiresAt = command.createdAtEpoch + MaximumCommandAgeSeconds;
    const auto claim = commandStore_.claim(command.commandId, expiresAt, nowEpoch);
    if (claim == PersistentCommandStore::ClaimResult::AlreadyClaimed)
      return Outcome::RejectedDuplicate;
    if (claim == PersistentCommandStore::ClaimResult::Unavailable)
      return Outcome::DeduplicationUnavailable;

    if (!output_.setEnergized(true)) {
      // A failed write leaves the electrical state unknown. Treat it as
      // potentially energized and schedule OFF retries instead of forgetting it.
      running_ = true;
      startedAtMs_ = nowMs;
      offPending_ = true;
      outputReady_ = false;
      (void)forceOff();
      return Outcome::OutputFailure;
    }

    startedAtMs_ = nowMs;
    running_ = true;
    return Outcome::Started;
  }

  Outcome tick(uint32_t nowMs, const SafetyInputs& inputs) {
    if (offPending_)
      return forceOff() ? Outcome::SafetyStopped : Outcome::OutputFailure;

    if (!running_) {
      if (!configuration_.enabled) return Outcome::Disabled;
      if (!configuration_.isValid()) return Outcome::InvalidConfiguration;
      return outputReady_ ? Outcome::Running : Outcome::OutputFailure;
    }

    if (!allInterlocksClear(inputs))
      return forceOff() ? Outcome::SafetyStopped : Outcome::OutputFailure;

    // Unsigned subtraction is wrap-safe for a bounded duration below 2^31 ms.
    if (static_cast<uint32_t>(nowMs - startedAtMs_) >= configuration_.maximumRuntimeMs)
      return forceOff() ? Outcome::TimedOut : Outcome::OutputFailure;

    return Outcome::Running;
  }

 private:
  static bool isStartAction(const char* action) {
    return action && (std::strcmp(action, "START_PUMP") == 0 ||
                      std::strcmp(action, "PUMP_ON") == 0);
  }

  static bool isStopAction(const char* action) {
    return action && (std::strcmp(action, "STOP_PUMP") == 0 ||
                      std::strcmp(action, "PUMP_OFF") == 0 ||
                      std::strcmp(action, "EMERGENCY_STOP") == 0);
  }

  static bool allInterlocksClear(const SafetyInputs& inputs) {
    return inputs.networkAvailable && inputs.waterAvailable && inputs.sensorsValid &&
           inputs.trustedUtcAvailable;
  }

  bool forceOff() {
    // Do not claim STOP succeeded if the output identity/polarity is invalid.
    // No write is safe or meaningful until the operator verifies the circuit.
    if (!configuration_.isValid()) {
      outputReady_ = false;
      offPending_ = running_;
      return false;
    }
    if (!output_.setEnergized(false)) {
      outputReady_ = false;
      offPending_ = true;
      return false;
    }
    running_ = false;
    outputReady_ = true;
    offPending_ = false;
    return true;
  }

  HardwareConfiguration configuration_;
  Output& output_;
  PersistentCommandStore& commandStore_;
  uint32_t startedAtMs_ = 0;
  bool outputReady_ = false;
  bool running_ = false;
  bool offPending_ = false;
};

}  // namespace smartfarm::actuator
