import { describe, expect, it } from 'vitest';
import { isDemoModeEnabled, isGoogleAuthEnabled, isPlantDoctorEnabled, isPublicRegistrationEnabled } from './feature-flags';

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

describe('Release B feature flags', () => {
  it.each([undefined, '', 'false', '1', 'yes'])('keeps demo labeling off unless explicitly enabled (%s)', (value) => {
    expect(isDemoModeEnabled(value)).toBe(false);
  });

  it('enables demo labeling only for explicit true', () => {
    expect(isDemoModeEnabled('true')).toBe(true);
    expect(isDemoModeEnabled(' True ')).toBe(true);
  });

  it('does not load Google Identity Services without explicit enablement and a real client ID', () => {
    const validClientId = 'demo.apps.googleusercontent.com';
    expect(isGoogleAuthEnabled(undefined, validClientId)).toBe(false);
    expect(isGoogleAuthEnabled('true', undefined)).toBe(false);
    expect(isGoogleAuthEnabled('true', 'YOUR_GOOGLE_CLIENT_ID.apps.googleusercontent.com')).toBe(false);
    expect(isGoogleAuthEnabled('true', validClientId)).toBe(true);
  });
});
