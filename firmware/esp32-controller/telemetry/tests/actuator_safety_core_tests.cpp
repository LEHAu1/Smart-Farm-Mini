#include "../include/actuator_safety_core.h"
#include "../include/actuator_gpio_output.h"

#include <cassert>
#include <cstring>
#include <functional>
#include <string>
#include <unordered_set>
#include <vector>

using namespace smartfarm::actuator;

namespace {
constexpr char StartId[] = "e1fb09ea-22b6-4cbe-adc5-340ba31fac92";
constexpr char StopId[] = "9c72626c-f250-4edc-8055-22028d8197aa";
constexpr int64_t NowEpoch = 1796601600;

class FakeOutput final : public Output {
 public:
  bool setEnergized(bool energized) override {
    ++writes;
    if (onWrite) onWrite(energized);
    if ((energized && failEnergize) || (!energized && failDeenergize)) return false;
    state = energized;
    return writable;
  }
  bool state = false;
  bool writable = true;
  bool failEnergize = false;
  bool failDeenergize = false;
  int writes = 0;
  std::function<void(bool)> onWrite;
};

class FakeGpioDriver final : public GpioDriver {
 public:
  bool writeLatch(int pin, bool high) override {
    events.push_back({"write", pin, high});
    return writable;
  }
  bool configureOutput(int pin) override {
    events.push_back({"mode", pin, false});
    return writable;
  }
  struct Event { std::string kind; int pin; bool high; };
  std::vector<Event> events;
  bool writable = true;
};

class FakePersistentStore final : public PersistentCommandStore {
 public:
  bool isReady() const override { return available; }
  bool isClaimed(const char* id) const override {
    return id && ids.find(id) != ids.end();
  }
  ClaimResult claim(const char* id, int64_t expiresAt, int64_t now) override {
    if (!available || !id || expiresAt <= now) return ClaimResult::Unavailable;
    return ids.insert(id).second ? ClaimResult::Claimed : ClaimResult::AlreadyClaimed;
  }
  int64_t lastStopIntentEpoch() const override { return lastStopEpoch; }
  bool stopOccurredWithoutTrustedUtc() const override { return stoppedWithoutUtc; }
  bool recordStopIntent(int64_t stopEpoch) override {
    if (!available || !stopPersistAvailable) return false;
    if (stopEpoch <= 0) stoppedWithoutUtc = true;
    else if (stopEpoch > lastStopEpoch) lastStopEpoch = stopEpoch;
    return true;
  }
  bool available = true;
  bool stopPersistAvailable = true;
  bool stoppedWithoutUtc = false;
  int64_t lastStopEpoch = 0;
  std::unordered_set<std::string> ids;
};

HardwareConfiguration validConfig(uint32_t runtimeMs = 1000) {
  return {true, true, 26, RelayPolarity::ActiveHigh, runtimeMs};
}

SafetyInputs safeInputs() { return {true, true, true, true}; }

Command start(const char* id = StartId) {
  return {id, "START_PUMP", NowEpoch, NowEpoch + MaximumCommandAgeSeconds};
}

void testBootOffAndNoResumeAfterReconstruction() {
  FakeOutput output;
  FakePersistentStore store;
  {
    SafetyCore core(validConfig(), output, store);
    assert(!core.isRunning());
    assert(!output.state);
    assert(core.outputReady());
    assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
    assert(output.state);
  }
  SafetyCore afterReset(validConfig(), output, store);
  assert(!afterReset.isRunning());
  assert(!output.state);
}

void testStopHasPriorityAndIsIdempotent() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  const Command stopCommand{StopId, "STOP_PUMP", NowEpoch - 50000, NowEpoch - 40000};
  assert(core.process(stopCommand, NowEpoch, 150, {}) == Outcome::Stopped);
  assert(!core.isRunning() && !output.state);
  assert(core.process(stopCommand, NowEpoch, 151, {}) == Outcome::Stopped);
}

void testExpiredCommandRejected() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  Command expired{StartId, "START_PUMP", NowEpoch - MaximumCommandAgeSeconds - 1, NowEpoch - 1};
  assert(core.process(expired, NowEpoch, 100, safeInputs()) == Outcome::RejectedExpired);
  assert(!output.state && store.ids.empty());
}

void testRuntimeIsBoundedWithMonotonicTickAndWraparound() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(150), output, store);
  assert(core.process(start(), NowEpoch, 0xFFFFFF80U, safeInputs()) == Outcome::Started);
  assert(core.tick(NowEpoch, 0x00000015U, safeInputs()) == Outcome::Running);
  assert(core.tick(NowEpoch + 1, 0x00000016U, safeInputs()) == Outcome::TimedOut);
  assert(!output.state && !core.isRunning());
  const Command queuedStart{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP", NowEpoch,
                            NowEpoch + MaximumCommandAgeSeconds};
  assert(core.process(queuedStart, NowEpoch + 1, 0x00000016U, safeInputs()) ==
         Outcome::RejectedStaleBeforeLastStop);
  assert(!output.state);
}

void testWaterAndSensorInterlocksRejectAndStop() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  auto inputs = safeInputs();
  inputs.waterAvailable = false;
  assert(core.process(start(), NowEpoch, 100, inputs) == Outcome::RejectedInterlock);
  assert(!output.state);

  inputs = safeInputs();
  assert(core.process(start(), NowEpoch, 200, inputs) == Outcome::Started);
  inputs.sensorsValid = false;
  assert(core.tick(NowEpoch + 1, 201, inputs) == Outcome::SafetyStopped);
  assert(!output.state);
}

void testNetworkDisconnectFailsOff() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  auto disconnected = safeInputs();
  disconnected.networkAvailable = false;
  assert(core.tick(NowEpoch + 1, 101, disconnected) == Outcome::SafetyStopped);
  assert(!output.state);
}

void testDuplicateAndUnavailablePersistentStoreReject() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  const Command duplicate{StartId, "START_PUMP", NowEpoch,
                          NowEpoch + MaximumCommandAgeSeconds};
  assert(core.process(duplicate, NowEpoch, 101, safeInputs()) == Outcome::RejectedDuplicate);
  const Command secondStart{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP", NowEpoch,
                            NowEpoch + MaximumCommandAgeSeconds};
  assert(core.process(secondStart, NowEpoch, 102, safeInputs()) == Outcome::RejectedAlreadyRunning);
  assert(core.tick(NowEpoch + 1, 1100, safeInputs()) == Outcome::TimedOut);
  assert(core.process({"4b4f7f31-249e-4271-b478-67587d5ec5e1", "STOP_PUMP", NowEpoch,
                       NowEpoch + MaximumCommandAgeSeconds},
                      NowEpoch, 1101, safeInputs()) == Outcome::Stopped);

  FakePersistentStore unavailable;
  unavailable.available = false;
  FakeOutput secondOutput;
  SafetyCore second(validConfig(), secondOutput, unavailable);
  assert(second.process(start(), NowEpoch, 100, safeInputs()) == Outcome::DeduplicationUnavailable);
  assert(!secondOutput.state);
}

void testExplicitExpiryRejectsExpiredAndOverlongCommands() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  auto expired = start();
  expired.expiresAtEpoch = NowEpoch;
  assert(core.process(expired, NowEpoch, 100, safeInputs()) == Outcome::RejectedExpired);
  auto overlong = start();
  overlong.expiresAtEpoch = NowEpoch + MaximumCommandAgeSeconds + 1;
  assert(core.process(overlong, NowEpoch, 101, safeInputs()) == Outcome::RejectedExpired);
  assert(!output.state && store.ids.empty());
}

void testMissingOrInvalidHardwareConfigFailsClosed() {
  FakePersistentStore store;
  FakeOutput output;
  SafetyCore disabled({}, output, store);
  assert(disabled.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Disabled);
  assert(!output.state);
  assert(output.writes == 0);

  auto unverified = validConfig();
  unverified.boardAndWiringVerified = false;
  FakeOutput unverifiedOutput;
  SafetyCore notVerified(unverified, unverifiedOutput, store);
  assert(notVerified.process({StopId, "START_PUMP", NowEpoch}, NowEpoch, 100, safeInputs()) ==
         Outcome::InvalidConfiguration);
  assert(!unverifiedOutput.state);
  assert(unverifiedOutput.writes == 0);

  auto invalidPolarity = validConfig();
  invalidPolarity.polarity = RelayPolarity::Unknown;
  FakeOutput invalidPolarityOutput;
  SafetyCore badPolarity(invalidPolarity, invalidPolarityOutput, store);
  assert(badPolarity.process(start(), NowEpoch, 100, safeInputs()) == Outcome::InvalidConfiguration);
  assert(!invalidPolarityOutput.state);
  assert(invalidPolarityOutput.writes == 0);

  auto inputOnlyPin = validConfig();
  inputOnlyPin.relayPin = 34;
  FakeOutput inputOnlyPinOutput;
  SafetyCore badPin(inputOnlyPin, inputOnlyPinOutput, store);
  assert(badPin.process(start(), NowEpoch, 100, safeInputs()) == Outcome::InvalidConfiguration);
  assert(!inputOnlyPinOutput.state);
  assert(inputOnlyPinOutput.writes == 0);

  const int rejectedPins[] = {6, 11, 12, 15, 27, 34};
  for (int pin : rejectedPins) {
    auto unsafePin = validConfig();
    unsafePin.relayPin = pin;
    FakeOutput unsafePinOutput;
    SafetyCore unsafePinCore(unsafePin, unsafePinOutput, store);
    assert(unsafePinCore.process(start(), NowEpoch, 100, safeInputs()) ==
           Outcome::InvalidConfiguration);
    assert(unsafePinOutput.writes == 0);
  }

  auto invalidStopConfig = validConfig();
  invalidStopConfig.polarity = RelayPolarity::Unknown;
  FakeOutput invalidStopOutput;
  SafetyCore invalidStopCore(invalidStopConfig, invalidStopOutput, store);
  assert(invalidStopCore.process({StopId, "STOP_PUMP", NowEpoch}, NowEpoch, 100,
                                 safeInputs()) == Outcome::OutputFailure);
  assert(invalidStopOutput.writes == 0);

  auto unbounded = validConfig(AbsoluteMaximumRuntimeMs + 1);
  FakeOutput unboundedOutput;
  SafetyCore badDuration(unbounded, unboundedOutput, store);
  assert(badDuration.process(start(), NowEpoch, 100, safeInputs()) == Outcome::InvalidConfiguration);
  assert(!unboundedOutput.state);
  assert(unboundedOutput.writes == 0);
}

void testOutputFailureFailsClosed() {
  FakeOutput output;
  output.writable = false;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(!core.outputReady());
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::OutputFailure);
  assert(!output.state);
}

void testFailedStopRemainsUnknownAndRetriesOff() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  assert(output.state && core.isRunning());

  output.failDeenergize = true;
  assert(core.process({StopId, "STOP_PUMP", NowEpoch}, NowEpoch, 150, safeInputs()) ==
         Outcome::OutputFailure);
  assert(output.state && core.isRunning());

  output.failDeenergize = false;
  assert(core.tick(NowEpoch + 1, 151, safeInputs()) == Outcome::SafetyStopped);
  assert(!output.state && !core.isRunning());
}

void testGpioAdapterDefaultsFailClosedAndInitializesOffBeforeOutputMode() {
  FakeGpioDriver untouched;
  ConfigurableGpioOutput disabled({}, untouched);
  assert(!disabled.setEnergized(false));
  assert(untouched.events.empty());

  auto config = validConfig();
  FakeGpioDriver activeHighDriver;
  ConfigurableGpioOutput activeHigh(config, activeHighDriver);
  assert(activeHigh.setEnergized(false));
  assert(activeHighDriver.events.size() == 2);
  assert(activeHighDriver.events[0].kind == "write" && !activeHighDriver.events[0].high);
  assert(activeHighDriver.events[1].kind == "mode");
  assert(activeHigh.setEnergized(true));
  assert(activeHighDriver.events.back().high);

  config.polarity = RelayPolarity::ActiveLow;
  FakeGpioDriver activeLowDriver;
  ConfigurableGpioOutput activeLow(config, activeLowDriver);
  assert(activeLow.setEnergized(false));
  assert(activeLowDriver.events[0].high);
  assert(activeLow.setEnergized(true));
  assert(!activeLowDriver.events.back().high);

  config.polarity = RelayPolarity::Unknown;
  FakeGpioDriver unknownPolarityDriver;
  ConfigurableGpioOutput unknownPolarity(config, unknownPolarityDriver);
  assert(!unknownPolarity.setEnergized(false));
  assert(unknownPolarityDriver.events.empty());
}

void testParsedRequestDecisionPathUsesExpiryAndPersistentClaim() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  smartfarm::commands::CommandRequest request{};
  std::strcpy(request.commandId, StartId);
  std::strcpy(request.action, "START_PUMP");
  request.createdAtEpoch = NowEpoch;
  request.expiresAtEpoch = NowEpoch + MaximumCommandAgeSeconds;

  assert(processRequest(core, request, NowEpoch, 100, safeInputs()) == Outcome::Started);
  assert(output.state && core.isRunning());
  assert(processRequest(core, request, NowEpoch + 1, 101, safeInputs()) == Outcome::RejectedDuplicate);

  FakeOutput expiredOutput;
  FakePersistentStore expiredStore;
  SafetyCore expiredCore(validConfig(), expiredOutput, expiredStore);
  request.expiresAtEpoch = NowEpoch;
  assert(processRequest(expiredCore, request, NowEpoch, 200, safeInputs()) == Outcome::RejectedExpired);
  assert(!expiredOutput.state && expiredStore.ids.empty());
}

void testExpiredStopRequestStillReachesForceOffFirst() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);

  smartfarm::commands::CommandRequest expiredStop{};
  std::strcpy(expiredStop.commandId, StopId);
  std::strcpy(expiredStop.action, "stop_pump");
  expiredStop.createdAtEpoch = NowEpoch - 120;
  expiredStop.expiresAtEpoch = NowEpoch - 60;
  assert(processRequest(core, expiredStop, NowEpoch, 150, safeInputs()) == Outcome::Stopped);
  assert(!smartfarm::actuator::isWithinCommandWindow(expiredStop, NowEpoch));
  assert(!core.isRunning() && !output.state);

  FakeOutput noUtcOutput;
  FakePersistentStore noUtcStore;
  SafetyCore noUtcCore(validConfig(), noUtcOutput, noUtcStore);
  assert(noUtcCore.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  auto untrustedInputs = safeInputs();
  untrustedInputs.trustedUtcAvailable = false;
  assert(processRequest(noUtcCore, expiredStop, 0, 151, untrustedInputs) == Outcome::Stopped);
  assert(!smartfarm::actuator::isWithinCommandWindow(expiredStop, 0));
  assert(!noUtcCore.isRunning() && !noUtcOutput.state);
  assert(noUtcStore.stopOccurredWithoutTrustedUtc());
  const Command afterUnknownUtcStop{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP",
                                    NowEpoch, NowEpoch + MaximumCommandAgeSeconds};
  assert(noUtcCore.process(afterUnknownUtcStop, NowEpoch, 152, safeInputs()) ==
         Outcome::DeduplicationUnavailable);

  FakeOutput rebootOutput;
  SafetyCore afterUnknownStopReboot(validConfig(), rebootOutput, noUtcStore);
  assert(afterUnknownStopReboot.process(afterUnknownUtcStop, NowEpoch, 153, safeInputs()) ==
         Outcome::DeduplicationUnavailable);
  assert(!rebootOutput.state);
}

void testPeriodicTimeoutRejectsQueuedStartCreatedBeforeOrAtStop() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(100), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);

  // This is the periodic main-loop watchdog path, independent of command arrival.
  assert(core.tick(NowEpoch + 1, 200, safeInputs()) == Outcome::TimedOut);
  smartfarm::commands::CommandRequest queued{};
  std::strcpy(queued.commandId, "4b4f7f31-249e-4271-b478-67587d5ec5e1");
  std::strcpy(queued.action, "START_PUMP");
  queued.createdAtEpoch = NowEpoch;
  queued.expiresAtEpoch = NowEpoch + MaximumCommandAgeSeconds;
  assert(processRequest(core, queued, NowEpoch + 2, 201, safeInputs()) ==
         Outcome::RejectedStaleBeforeLastStop);
  assert(store.lastStopIntentEpoch() == NowEpoch + 1);
  assert(!output.state && !core.isRunning());

  FakeOutput rebootOutput;
  SafetyCore afterReboot(validConfig(), rebootOutput, store);
  assert(afterReboot.process({queued.commandId, queued.action, queued.createdAtEpoch,
                              queued.expiresAtEpoch},
                             NowEpoch + 2, 202, safeInputs()) ==
         Outcome::RejectedStaleBeforeLastStop);
  assert(!rebootOutput.state);
}

void testStopWatermarkPersistenceFailureBlocksFurtherStart() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  store.stopPersistAvailable = false;
  assert(core.process({StopId, "STOP_PUMP", NowEpoch, NowEpoch + 60},
                      NowEpoch + 1, 150, safeInputs()) == Outcome::OutputFailure);
  const Command queued{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP",
                       NowEpoch + 2, NowEpoch + 2 + MaximumCommandAgeSeconds};
  assert(core.process(queued, NowEpoch + 2, 151, safeInputs()) ==
         Outcome::DeduplicationUnavailable);
  assert(!output.state);
}

void testStopIntentIsPersistedBeforeOutputOffAttempt() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);

  bool observedOff = false;
  output.onWrite = [&store, &observedOff](bool energized) {
    if (!energized) {
      observedOff = true;
      assert(store.lastStopIntentEpoch() >= NowEpoch + 1);
    }
  };
  assert(core.process({StopId, "STOP_PUMP", NowEpoch, NowEpoch + 60},
                      NowEpoch + 1, 150, safeInputs()) == Outcome::Stopped);
  assert(observedOff && !output.state);
}
}  // namespace

int main() {
  testBootOffAndNoResumeAfterReconstruction();
  testStopHasPriorityAndIsIdempotent();
  testExpiredCommandRejected();
  testRuntimeIsBoundedWithMonotonicTickAndWraparound();
  testWaterAndSensorInterlocksRejectAndStop();
  testNetworkDisconnectFailsOff();
  testDuplicateAndUnavailablePersistentStoreReject();
  testExplicitExpiryRejectsExpiredAndOverlongCommands();
  testMissingOrInvalidHardwareConfigFailsClosed();
  testOutputFailureFailsClosed();
  testFailedStopRemainsUnknownAndRetriesOff();
  testGpioAdapterDefaultsFailClosedAndInitializesOffBeforeOutputMode();
  testParsedRequestDecisionPathUsesExpiryAndPersistentClaim();
  testExpiredStopRequestStillReachesForceOffFirst();
  testPeriodicTimeoutRejectsQueuedStartCreatedBeforeOrAtStop();
  testStopWatermarkPersistenceFailureBlocksFurtherStart();
  testStopIntentIsPersistedBeforeOutputOffAttempt();
  return 0;
}
