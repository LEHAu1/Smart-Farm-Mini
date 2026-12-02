#include "../include/soil_moisture_calibration.h"

#include <cassert>
#include <cmath>

using smartfarm::sensors::SoilCalibration;
using smartfarm::sensors::adcToRelativeMoisturePercent;
using smartfarm::sensors::averageAdcSamples;
using smartfarm::sensors::isValidSoilCalibration;

int main() {
  float percent = -1.0F;

  const SoilCalibration decreasingAdc{4095, 1400};
  assert(isValidSoilCalibration(decreasingAdc));
  assert(adcToRelativeMoisturePercent(4095, decreasingAdc, percent));
  assert(percent == 0.0F);
  assert(adcToRelativeMoisturePercent(1400, decreasingAdc, percent));
  assert(percent == 100.0F);
  assert(adcToRelativeMoisturePercent(2747, decreasingAdc, percent));
  assert(std::fabs(percent - 50.0F) < 0.1F);
  const SoilCalibration decreasingWithMargin{3500, 1500};
  assert(adcToRelativeMoisturePercent(4095, decreasingWithMargin, percent));
  assert(percent == 0.0F);
  assert(adcToRelativeMoisturePercent(1000, decreasingWithMargin, percent));
  assert(percent == 100.0F);

  const SoilCalibration increasingAdc{1400, 4095};
  assert(adcToRelativeMoisturePercent(1400, increasingAdc, percent));
  assert(percent == 0.0F);
  assert(adcToRelativeMoisturePercent(4095, increasingAdc, percent));
  assert(percent == 100.0F);
  assert(adcToRelativeMoisturePercent(2000, increasingAdc, percent));
  assert(percent > 0.0F && percent < 100.0F);
  const SoilCalibration increasingWithMargin{1500, 3500};
  assert(adcToRelativeMoisturePercent(1000, increasingWithMargin, percent));
  assert(percent == 0.0F);
  assert(adcToRelativeMoisturePercent(4095, increasingWithMargin, percent));
  assert(percent == 100.0F);

  assert(!isValidSoilCalibration({1000, 1000}));
  assert(!isValidSoilCalibration({4096, 1400}));
  assert(!adcToRelativeMoisturePercent(2000, {0xFFFF, 0xFFFF}, percent));
  assert(!adcToRelativeMoisturePercent(4096, increasingAdc, percent));

  const uint16_t noisySamples[] = {1998, 2001, 2000, 2002, 1999, 2000, 2001, 1999};
  uint16_t average = 0;
  assert(averageAdcSamples(noisySamples, 8, average));
  assert(average == 2000);
  assert(!averageAdcSamples(noisySamples, 0, average));
  assert(!averageAdcSamples(nullptr, 8, average));
  const uint16_t invalidSample[] = {2048, 4096};
  assert(!averageAdcSamples(invalidSample, 2, average));

  return 0;
}
