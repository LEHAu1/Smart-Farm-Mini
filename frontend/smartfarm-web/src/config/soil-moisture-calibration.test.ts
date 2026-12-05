import { describe, expect, it } from 'vitest';
import {
  hasSoilMoistureCalibrationProvenance,
  resolveSoilMoistureCalibrationPolicy,
} from './soil-moisture-calibration';

describe('soil moisture calibration provenance', () => {
  it.each([
    [undefined, undefined],
    ['false', '2026-12-01T00:00:00Z'],
    ['invalid', '2026-12-01T00:00:00Z'],
    ['true', undefined],
    ['true', 'not-a-timestamp'],
    ['true', '2026-12-01T00:00:00'],
  ])('fails closed for flag=%s and effectiveAt=%s', (flag, effectiveAt) => {
    expect(resolveSoilMoistureCalibrationPolicy(flag, effectiveAt).enabled).toBe(false);
  });

  it('accepts only readings at or after the explicitly timezone-qualified effective time', () => {
    const policy = resolveSoilMoistureCalibrationPolicy('true', '2026-12-01T00:00:00+07:00');
    expect(policy).toEqual({ enabled: true, effectiveAtUtc: '2026-11-30T17:00:00.000Z' });
    expect(hasSoilMoistureCalibrationProvenance('2026-11-30T16:59:59Z', policy)).toBe(false);
    expect(hasSoilMoistureCalibrationProvenance('2026-11-30T17:00:00Z', policy)).toBe(true);
    expect(hasSoilMoistureCalibrationProvenance(undefined, policy)).toBe(false);
  });
});
