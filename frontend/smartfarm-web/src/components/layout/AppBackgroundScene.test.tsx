// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { LanguageProvider } from '../../contexts/LanguageContext';
import { ThemeProvider } from '../../contexts/ThemeContext';
import AuthLayout from '../../layouts/AuthLayout';
import LoginPage from '../../pages/Login';

const { renderSceneMock, supportMock } = vi.hoisted(() => ({
  renderSceneMock: vi.fn(),
  supportMock: vi.fn(),
}));

vi.mock('../threeui/sylva-living-world/SylvaLivingWorldScene', () => ({
  SylvaLivingWorldScene: () => renderSceneMock(),
}));

vi.mock('../../utils/background-support', () => ({
  evaluateBackgroundSupport: () => supportMock(),
}));

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
  renderSceneMock.mockReset();
  supportMock.mockReset();
});

describe('AuthLayout scene resilience', () => {
  it('keeps the login form and static background when the decorative scene throws', async () => {
    supportMock.mockReturnValue({ supported: true });
    renderSceneMock.mockImplementation(() => {
      throw new Error('simulated Sylva render failure');
    });
    const sceneWarning = vi.spyOn(console, 'warn').mockImplementation(() => undefined);

    render(
      <ThemeProvider>
        <LanguageProvider>
          <MemoryRouter initialEntries={['/login?bg=sequoia-mist']}>
            <LoginPage />
          </MemoryRouter>
        </LanguageProvider>
      </ThemeProvider>,
    );

    expect(await screen.findByRole('button', { name: /^Đăng nhập$/ })).toBeTruthy();
    expect(await screen.findByTestId('app-background-fallback')).toBeTruthy();
    await waitFor(() => expect(sceneWarning).toHaveBeenCalled());
    expect(screen.getByLabelText('Email')).toBeTruthy();

    const user = userEvent.setup();
    await user.click(screen.getByRole('button', { name: /^Đăng nhập$/ }));
    expect(screen.getByText('Vui lòng nhập email hoặc tên đăng nhập.')).toBeTruthy();
    expect(screen.getByText('Vui lòng nhập mật khẩu.')).toBeTruthy();
  });

  it('keeps the login form and static background when WebGL scene rendering is unavailable', () => {
    supportMock.mockReturnValue({ supported: false, reason: 'no_webgl' });

    render(
      <ThemeProvider>
        <LanguageProvider>
          <MemoryRouter initialEntries={['/login']}>
            <AuthLayout title="Đăng nhập" plantSlot={<div aria-hidden="true" />}>
              <form aria-label="Login form">
                <label htmlFor="login-email">Email</label>
                <input id="login-email" name="email" />
              </form>
            </AuthLayout>
          </MemoryRouter>
        </LanguageProvider>
      </ThemeProvider>,
    );

    expect(screen.getByRole('form', { name: 'Login form' })).toBeTruthy();
    expect(screen.getByTestId('app-background-fallback')).toBeTruthy();
    expect(renderSceneMock).not.toHaveBeenCalled();
  });
});
