/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string
  readonly VITE_CONTROL_DISABLED?: string
  readonly VITE_E2E_MODE?: string
  readonly VITE_SOIL_MOISTURE_CALIBRATED?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
