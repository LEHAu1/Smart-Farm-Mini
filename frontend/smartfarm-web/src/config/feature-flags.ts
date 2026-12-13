/** Build-time feature gates for modules not approved in the public demo fallback. */
export function isPlantDoctorEnabled(value: string | undefined = import.meta.env.VITE_PLANT_DOCTOR_ENABLED): boolean {
  return value?.trim().toLowerCase() === 'true';
}

/** The immutable Release B build sets this explicitly so synthetic demo data is never presented as live telemetry. */
export function isDemoModeEnabled(value: string | undefined = import.meta.env.VITE_DEMO_MODE): boolean {
  return value?.trim().toLowerCase() === 'true';
}

/** Google Identity Services is external and must be explicitly enabled only for a verified client/origin pair. */
export function isGoogleAuthEnabled(
  enabled: string | undefined = import.meta.env.VITE_GOOGLE_AUTH_ENABLED,
  clientId: string | undefined = import.meta.env.VITE_GOOGLE_CLIENT_ID,
): boolean {
  return enabled?.trim().toLowerCase() === 'true' && Boolean(
    clientId?.trim() &&
    !clientId.includes('YOUR_GOOGLE_CLIENT_ID') &&
    clientId.endsWith('.apps.googleusercontent.com'),
  );
}

/** Production registration is opt-in; local Vite development keeps the existing flow. */
export function isPublicRegistrationEnabled(
  value: string | undefined = import.meta.env.VITE_PUBLIC_REGISTRATION_ENABLED,
  isDevelopmentBuild: boolean = import.meta.env.DEV,
): boolean {
  const parsed = value?.trim().toLowerCase();
  if (parsed === 'true') return true;
  if (parsed === 'false') return false;
  return isDevelopmentBuild;
}
