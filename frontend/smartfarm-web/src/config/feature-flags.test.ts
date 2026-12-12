import { describe, expect, it } from 'vitest';
import { isPlantDoctorEnabled, isPublicRegistrationEnabled } from './feature-flags';

describe('Plant Doctor release feature gate', () => {
  it.each([undefined, '', 'false', 'Truee', '1', 'yes'])('disables by default or for invalid value %s', (value) => {
    expect(isPlantDoctorEnabled(value)).toBe(false);
  });

  it('enables only for explicit true', () => {
    expect(isPlantDoctorEnabled('true')).toBe(true);
    expect(isPlantDoctorEnabled(' True ')).toBe(true);
  });

  it('keeps public registration closed in production unless explicitly enabled', () => {
    expect(isPublicRegistrationEnabled(undefined, false)).toBe(false);
    expect(isPublicRegistrationEnabled('false', true)).toBe(false);
    expect(isPublicRegistrationEnabled('true', false)).toBe(true);
    expect(isPublicRegistrationEnabled(undefined, true)).toBe(true);
  });
});
