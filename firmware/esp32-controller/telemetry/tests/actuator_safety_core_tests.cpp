#include "../include/actuator_safety_core.h"

#include <cassert>
#include <cstring>
#include <string>
#include <unordered_set>

using namespace smartfarm::actuator;

namespace {
constexpr char StartId[] = "e1fb09ea-22b6-4cbe-adc5-340ba31fac92";
constexpr char StopId[] = "9c72626c-f250-4edc-8055-22028d8197aa";
constexpr int64_t NowEpoch = 1796601600;

class FakeOutput final : public Output {
 public:
  bool setEnergized(bool energized) override {
    ++writes;
    if ((energized && failEnergize) || (!energized && failDeenergize)) return false;
    state = energized;
    return writable;
  }
  bool state = false;
  bool writable = true;
  bool failEnergize = false;
  bool failDeenergize = false;
  int writes = 0;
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
  bool available = true;
  std::unordered_set<std::string> ids;
};

HardwareConfiguration validConfig(uint32_t runtimeMs = 1000) {
  return {true, true, 26, RelayPolarity::ActiveHigh, runtimeMs};
}

SafetyInputs safeInputs() { return {true, true, true, true}; }

Command start(const char* id = StartId) { return {id, "START_PUMP", NowEpoch}; }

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
  const Command stopCommand{StopId, "STOP_PUMP", NowEpoch - 50000};
  assert(core.process(stopCommand, NowEpoch, 150, {}) == Outcome::Stopped);
  assert(!core.isRunning() && !output.state);
  assert(core.process(stopCommand, NowEpoch, 151, {}) == Outcome::Stopped);
}

void testExpiredCommandRejected() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  Command expired{StartId, "START_PUMP", NowEpoch - MaximumCommandAgeSeconds - 1};
  assert(core.process(expired, NowEpoch, 100, safeInputs()) == Outcome::RejectedExpired);
  assert(!output.state && store.ids.empty());
}

void testRuntimeIsBoundedWithMonotonicTickAndWraparound() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(150), output, store);
  assert(core.process(start(), NowEpoch, 0xFFFFFF80U, safeInputs()) == Outcome::Started);
  assert(core.tick(0x00000015U, safeInputs()) == Outcome::Running);
  assert(core.tick(0x00000016U, safeInputs()) == Outcome::TimedOut);
  assert(!output.state && !core.isRunning());
  const Command queuedStart{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP", NowEpoch};
  assert(core.process(queuedStart, NowEpoch, 0x00000016U, safeInputs()) == Outcome::RejectedInterlock);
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
  assert(core.tick(201, inputs) == Outcome::SafetyStopped);
  assert(!output.state);
}

void testNetworkDisconnectFailsOff() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  auto disconnected = safeInputs();
  disconnected.networkAvailable = false;
  assert(core.tick(101, disconnected) == Outcome::SafetyStopped);
  assert(!output.state);
}

void testDuplicateAndUnavailablePersistentStoreReject() {
  FakeOutput output;
  FakePersistentStore store;
  SafetyCore core(validConfig(), output, store);
  assert(core.process(start(), NowEpoch, 100, safeInputs()) == Outcome::Started);
  const Command duplicate{StartId, "START_PUMP", NowEpoch};
  assert(core.process(duplicate, NowEpoch, 101, safeInputs()) == Outcome::RejectedDuplicate);
  const Command secondStart{"4b4f7f31-249e-4271-b478-67587d5ec5e1", "START_PUMP", NowEpoch};
  assert(core.process(secondStart, NowEpoch, 102, safeInputs()) == Outcome::RejectedAlreadyRunning);
  assert(core.tick(1100, safeInputs()) == Outcome::TimedOut);
  assert(core.process({"4b4f7f31-249e-4271-b478-67587d5ec5e1", "STOP_PUMP", NowEpoch},
                      NowEpoch, 1101, safeInputs()) == Outcome::Stopped);

  FakePersistentStore unavailable;
  unavailable.available = false;
  FakeOutput secondOutput;
  SafetyCore second(validConfig(), secondOutput, unavailable);
  assert(second.process(start(), NowEpoch, 100, safeInputs()) == Outcome::DeduplicationUnavailable);
  assert(!secondOutput.state);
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
  assert(core.tick(151, safeInputs()) == Outcome::SafetyStopped);
  assert(!output.state && !core.isRunning());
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
  testMissingOrInvalidHardwareConfigFailsClosed();
  testOutputFailureFailsClosed();
  testFailedStopRemainsUnknownAndRetriesOff();
  return 0;
}
