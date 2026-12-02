#pragma once

#include <cstddef>
#include <cstdint>

namespace smartfarm::sensors {

constexpr uint16_t SoilAdcMaximum = 4095;

struct SoilCalibration {
  uint16_t dryAdc;
  uint16_t wetAdc;
};

inline bool isValidSoilCalibration(const SoilCalibration& calibration) {
  return calibration.dryAdc <= SoilAdcMaximum &&
         calibration.wetAdc <= SoilAdcMaximum &&
         calibration.dryAdc != calibration.wetAdc;
}

inline bool averageAdcSamples(const uint16_t* samples, size_t count,
                              uint16_t& average) {
  if (samples == nullptr || count == 0) return false;

  uint32_t total = 0;
  for (size_t index = 0; index < count; ++index) {
    if (samples[index] > SoilAdcMaximum) return false;
    total += samples[index];
  }

  average = static_cast<uint16_t>((total + count / 2) / count);
  return true;
}

inline bool adcToRelativeMoisturePercent(uint16_t rawAdc,
                                         const SoilCalibration& calibration,
                                         float& percent) {
  if (!isValidSoilCalibration(calibration) || rawAdc > SoilAdcMaximum)
    return false;

  const float span = static_cast<float>(calibration.wetAdc) -
                     static_cast<float>(calibration.dryAdc);
  const float calculated =
      (static_cast<float>(rawAdc) - static_cast<float>(calibration.dryAdc)) *
      100.0F / span;
  percent = calculated < 0.0F ? 0.0F :
            calculated > 100.0F ? 100.0F : calculated;
  return true;
}

}  // namespace smartfarm::sensors
