// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import Navigation from './Navigation';

describe('Navigation release feature gates', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllEnvs();
  });

  it('hides Plant Doctor navigation when the release flag is absent', () => {
    vi.stubEnv('VITE_PLANT_DOCTOR_ENABLED', '');
    render(<MemoryRouter><Navigation /></MemoryRouter>);
    expect(screen.queryByRole('link', { name: /plant doctor/i })).toBeNull();
    expect(screen.getByRole('link', { name: /dashboard|tổng quan/i })).toBeTruthy();
  });

  it('shows Plant Doctor only with explicit opt-in', () => {
    vi.stubEnv('VITE_PLANT_DOCTOR_ENABLED', 'true');
    render(<MemoryRouter><Navigation /></MemoryRouter>);
    expect(screen.getByRole('link', { name: /plant doctor/i })).toBeTruthy();
  });
});
