/**
 * Fail closed for local/demo builds: device controls are only enabled when an
 * operator explicitly sets VITE_CONTROL_DISABLED=false.
 */
export function areDeviceControlsDisabled(): boolean {
  return import.meta.env.VITE_CONTROL_DISABLED !== 'false'
}
