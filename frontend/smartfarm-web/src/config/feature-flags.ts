/** Build-time feature gates for modules not approved in the public demo fallback. */
export function isPlantDoctorEnabled(value: string | undefined = import.meta.env.VITE_PLANT_DOCTOR_ENABLED): boolean {
  return value?.trim().toLowerCase() === 'true';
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
