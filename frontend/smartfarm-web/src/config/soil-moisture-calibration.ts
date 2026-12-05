export interface SoilMoistureCalibrationPolicy {
  enabled: boolean;
  effectiveAtUtc: string | null;
}

function parseTimezoneTimestamp(value: string | undefined): number | null {
  if (!value || !/(?:Z|[+-]\d{2}:\d{2})$/i.test(value)) return null;
  const parsed = Date.parse(value);
  return Number.isFinite(parsed) ? parsed : null;
}

export function resolveSoilMoistureCalibrationPolicy(
  calibratedFlag: string | undefined,
  effectiveAtUtc: string | undefined,
): SoilMoistureCalibrationPolicy {
  const effectiveAtMs = parseTimezoneTimestamp(effectiveAtUtc);
  if (calibratedFlag !== 'true' || effectiveAtMs === null) {
    return { enabled: false, effectiveAtUtc: null };
  }

  return {
    enabled: true,
    effectiveAtUtc: new Date(effectiveAtMs).toISOString(),
  };
}

export function hasSoilMoistureCalibrationProvenance(
  recordedAtUtc: string | undefined,
  policy: SoilMoistureCalibrationPolicy,
): boolean {
  if (!policy.enabled || !policy.effectiveAtUtc) return false;
  const recordedAtMs = parseTimezoneTimestamp(recordedAtUtc);
  return recordedAtMs !== null && recordedAtMs >= Date.parse(policy.effectiveAtUtc);
}
