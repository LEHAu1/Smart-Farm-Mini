#pragma once

#include "command_protocol.h"

#include <cstdint>
#include <cstring>

// Portable safety state machine. The optional GPIO adapter is isolated behind
// Output and remains disabled/Unknown until board wiring, polarity, and safe
// boot behavior are physically verified.
namespace smartfarm::actuator {

constexpr uint32_t AbsoluteMaximumRuntimeMs = 10U * 60U * 1000U;
constexpr int64_t MaximumCommandAgeSeconds = 10 * 60;

inline bool actionEqualsIgnoreCase(const char* actual, const char* expected) {
  if (!actual || !expected) return false;
  size_t index = 0;
  while (actual[index] && expected[index]) {
    const char left = actual[index] >= 'a' && actual[index] <= 'z'
                          ? static_cast<char>(actual[index] - 'a' + 'A')
                          : actual[index];
    if (left != expected[index]) return false;
    ++index;
  }
  return actual[index] == '\0' && expected[index] == '\0';
}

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
  int64_t expiresAtEpoch = 0;
};

// Implementations must persist a claim before returning Claimed and persist a
// stop intent before an OFF attempt. Storage failure must fail future STARTs.
class PersistentCommandStore {
 public:
  virtual ~PersistentCommandStore() = default;
  virtual bool isReady() const = 0;
  virtual bool isClaimed(const char* commandId) const = 0;
  enum class ClaimResult : uint8_t { Claimed, AlreadyClaimed, Unavailable };
  virtual ClaimResult claim(const char* commandId, int64_t expiresAtEpoch,
                            int64_t nowEpoch) = 0;
  virtual int64_t lastStopIntentEpoch() const = 0;
  virtual bool stopOccurredWithoutTrustedUtc() const = 0;
  virtual bool recordStopIntent(int64_t stopEpoch) = 0;
};

// Injected through the configurable adapter; the firmware build locks physical
// output off until wiring, polarity, and boot behavior are approved.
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
  RejectedStaleBeforeLastStop,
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

  static bool isStopAction(const char* action) {
    return actionEqualsIgnoreCase(action, "STOP_PUMP") ||
           actionEqualsIgnoreCase(action, "PUMP_OFF") ||
           actionEqualsIgnoreCase(action, "EMERGENCY_STOP");
  }

  Outcome process(const Command& command, int64_t nowEpoch, uint32_t nowMs,
                  const SafetyInputs& inputs) {
    refreshPersistedStopState();
    const Outcome safety = tick(nowEpoch, nowMs, inputs);

    if (isStopAction(command.action)) {
      // STOP is idempotent and has priority over duplicate/expiry checks.
      const bool watermarkReady = recordStopIntent(nowEpoch);
      const bool offConfirmed = forceOff();
      return watermarkReady && offConfirmed ? Outcome::Stopped : Outcome::OutputFailure;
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
    if (!stopStatePersistenceReady_ || stopOccurredWithoutTrustedUtc_)
      return Outcome::DeduplicationUnavailable;
    if (command.expiresAtEpoch <= nowEpoch || command.expiresAtEpoch <= command.createdAtEpoch ||
        command.expiresAtEpoch - command.createdAtEpoch > MaximumCommandAgeSeconds)
      return Outcome::RejectedExpired;

    const auto timestamp = smartfarm::commands::validateTimestamp(
        command.createdAtEpoch, nowEpoch, MaximumCommandAgeSeconds);
    if (timestamp != smartfarm::commands::TimestampValidity::Valid)
      return Outcome::RejectedExpired;
    if (lastStoppedAtEpoch_ > 0 && command.createdAtEpoch <= lastStoppedAtEpoch_)
      return Outcome::RejectedStaleBeforeLastStop;
    if (!commandStore_.isReady()) return Outcome::DeduplicationUnavailable;
    if (commandStore_.isClaimed(command.commandId)) return Outcome::RejectedDuplicate;
    if (running_) return Outcome::RejectedAlreadyRunning;

    const auto claim = commandStore_.claim(command.commandId, command.expiresAtEpoch, nowEpoch);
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
      (void)recordStopIntent(nowEpoch);
      (void)forceOff();
      return Outcome::OutputFailure;
    }

    startedAtMs_ = nowMs;
    running_ = true;
    return Outcome::Started;
  }

  Outcome tick(int64_t nowEpoch, uint32_t nowMs, const SafetyInputs& inputs) {
    refreshPersistedStopState();
    if (offPending_) {
      const bool watermarkReady = recordStopIntent(nowEpoch);
      const bool offConfirmed = forceOff();
      return watermarkReady && offConfirmed ? Outcome::SafetyStopped : Outcome::OutputFailure;
    }

    if (!running_) {
      if (!configuration_.enabled) return Outcome::Disabled;
      if (!configuration_.isValid()) return Outcome::InvalidConfiguration;
      return outputReady_ ? Outcome::Running : Outcome::OutputFailure;
    }

    if (!allInterlocksClear(inputs)) {
      const bool watermarkReady = recordStopIntent(nowEpoch);
      const bool offConfirmed = forceOff();
      return watermarkReady && offConfirmed ? Outcome::SafetyStopped : Outcome::OutputFailure;
    }

    // Unsigned subtraction is wrap-safe for a bounded duration below 2^31 ms.
    if (static_cast<uint32_t>(nowMs - startedAtMs_) >= configuration_.maximumRuntimeMs) {
      const bool watermarkReady = recordStopIntent(nowEpoch);
      const bool offConfirmed = forceOff();
      return watermarkReady && offConfirmed ? Outcome::TimedOut : Outcome::OutputFailure;
    }

    return Outcome::Running;
  }

  // Compatibility overload for tests/callers without a trusted wall clock.
  // Runtime code uses the timestamped overload so a timeout invalidates queued
  // START messages created before or at that stop.
  Outcome tick(uint32_t nowMs, const SafetyInputs& inputs) {
    return tick(0, nowMs, inputs);
  }

 private:
  static bool isStartAction(const char* action) {
    return actionEqualsIgnoreCase(action, "START_PUMP") ||
           actionEqualsIgnoreCase(action, "PUMP_ON");
  }

  static bool allInterlocksClear(const SafetyInputs& inputs) {
    return inputs.networkAvailable && inputs.waterAvailable && inputs.sensorsValid &&
           inputs.trustedUtcAvailable;
  }

  void recordStopIntentLocally(int64_t nowEpoch) {
    if (nowEpoch > lastStoppedAtEpoch_) lastStoppedAtEpoch_ = nowEpoch;
  }

  void refreshPersistedStopState() {
    if (!commandStore_.isReady()) return;
    const int64_t persistedStop = commandStore_.lastStopIntentEpoch();
    if (persistedStop > lastStoppedAtEpoch_) lastStoppedAtEpoch_ = persistedStop;
    stopOccurredWithoutTrustedUtc_ =
        stopOccurredWithoutTrustedUtc_ || commandStore_.stopOccurredWithoutTrustedUtc();
  }

  bool recordStopIntent(int64_t nowEpoch) {
    recordStopIntentLocally(nowEpoch);
    if (!commandStore_.isReady() || !commandStore_.recordStopIntent(nowEpoch)) {
      stopStatePersistenceReady_ = false;
      return false;
    }
    if (nowEpoch <= 0) stopOccurredWithoutTrustedUtc_ = true;
    return true;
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
  int64_t lastStoppedAtEpoch_ = 0;
  bool stopStatePersistenceReady_ = true;
  bool stopOccurredWithoutTrustedUtc_ = false;
  bool outputReady_ = false;
  bool running_ = false;
  bool offPending_ = false;
};

// Shared command-decision path used by the runtime handler and portable tests.
// It deliberately does not publish an ACK; callers may only persist/report the
// returned outcome after their own durable-deduplication checks.
inline bool isWithinCommandWindow(const smartfarm::commands::CommandRequest& request,
                                 int64_t nowEpoch) {
  if (request.createdAtEpoch <= 0 || request.expiresAtEpoch <= nowEpoch ||
      request.expiresAtEpoch <= request.createdAtEpoch ||
      request.expiresAtEpoch - request.createdAtEpoch > MaximumCommandAgeSeconds)
    return false;
  return smartfarm::commands::validateTimestamp(
             request.createdAtEpoch, nowEpoch, MaximumCommandAgeSeconds) ==
         smartfarm::commands::TimestampValidity::Valid;
}

inline Outcome processRequest(SafetyCore& core,
                              const smartfarm::commands::CommandRequest& request,
                              int64_t nowEpoch, uint32_t nowMs,
                              const SafetyInputs& inputs) {
  if (SafetyCore::isStopAction(request.action)) {
    // An expired STOP still reaches the core's force-off path before command
    // identity/expiry checks; fail-safe stop outranks all start validation.
    return core.process(
        {request.commandId, request.action, request.createdAtEpoch, request.expiresAtEpoch},
        nowEpoch, nowMs, inputs);
  }
  if (!smartfarm::commands::isValidCommandId(request.commandId) ||
      !smartfarm::commands::isSupportedAction(request.action))
    return Outcome::RejectedInvalidCommand;
  if (!isWithinCommandWindow(request, nowEpoch))
    return Outcome::RejectedExpired;

  return core.process(
      {request.commandId, request.action, request.createdAtEpoch, request.expiresAtEpoch},
      nowEpoch, nowMs, inputs);
}

}  // namespace smartfarm::actuator
