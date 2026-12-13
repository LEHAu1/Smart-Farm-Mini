interface ApiBaseUrlOptions {
  configuredBaseUrl?: string;
  requireConfiguredBaseUrl?: boolean;
  fallbackBaseUrl?: string;
}

export function resolveApiBaseUrl({
  configuredBaseUrl,
  requireConfiguredBaseUrl = false,
  fallbackBaseUrl = 'http://localhost:5205',
}: ApiBaseUrlOptions): string {
  const raw = configuredBaseUrl?.trim();
  // A single slash explicitly selects same-origin API and SignalR paths behind
  // the local/public reverse proxy. Unset values still retain the dev fallback.
  if (raw === '/') return '';

  const normalized = raw?.replace(/\/+$/, '');
  if (normalized) return normalized;

  if (requireConfiguredBaseUrl) {
    throw new Error('VITE_API_BASE_URL must be explicit in the Fresh E2E frontend.');
  }

  return fallbackBaseUrl;
}

export const API_BASE_URL = resolveApiBaseUrl({
  configuredBaseUrl: import.meta.env.VITE_API_BASE_URL,
  requireConfiguredBaseUrl: import.meta.env.VITE_E2E_MODE === 'true',
});
