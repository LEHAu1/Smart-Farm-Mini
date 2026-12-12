import { describe, expect, it } from 'vitest';
import { resolveApiBaseUrl } from './api-base-url';

describe('resolveApiBaseUrl', () => {
  it('uses and normalizes an explicitly configured API URL', () => {
    expect(resolveApiBaseUrl({ configuredBaseUrl: 'http://127.0.0.1:5206/' }))
      .toBe('http://127.0.0.1:5206');
  });

  it('supports same-origin production routing through a reverse proxy', () => {
    expect(resolveApiBaseUrl({ configuredBaseUrl: '/' })).toBe('');
  });

  it('fails closed instead of falling back when Fresh E2E requires an explicit API URL', () => {
    expect(() => resolveApiBaseUrl({ requireConfiguredBaseUrl: true }))
      .toThrow('VITE_API_BASE_URL must be explicit');
  });

  it('preserves the documented local-development fallback outside Fresh E2E', () => {
    expect(resolveApiBaseUrl({})).toBe('http://localhost:5205');
  });
});
