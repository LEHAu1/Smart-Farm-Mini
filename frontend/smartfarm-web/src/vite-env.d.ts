/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string
  readonly VITE_CONTROL_DISABLED?: string
  readonly VITE_PLANT_DOCTOR_ENABLED?: string
  readonly VITE_PUBLIC_REGISTRATION_ENABLED?: string
  readonly VITE_E2E_MODE?: string
  readonly VITE_SOIL_MOISTURE_CALIBRATED?: string
  readonly VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
