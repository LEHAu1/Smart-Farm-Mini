// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import HistoryPage from './index';

const api = vi.hoisted(() => ({ get: vi.fn() }));
vi.mock('../../services/api-client', () => ({ apiClient: api }));
vi.mock('../../contexts/LanguageContext', () => ({
  useLanguage: () => ({ language: 'vi', t: (_key: string, fallback: string) => fallback }),
}));

beforeEach(() => {
  api.get.mockImplementation(() => Promise.resolve({ data: { items: [], totalCount: 0 } }));
});
afterEach(() => { cleanup(); vi.clearAllMocks(); vi.unstubAllEnvs(); });
const historyCalls = () => api.get.mock.calls.filter(([url]) => url.startsWith('/api/irrigation-logs?'));

describe('History date-filter workflow', () => {
  it('sends UTC half-open local-day bounds, preserving same-day selection', async () => {
    vi.stubEnv('TZ', 'Asia/Ho_Chi_Minh');
    render(<HistoryPage />);
    await waitFor(() => expect(historyCalls()).toHaveLength(1));
    fireEvent.change(screen.getByLabelText('Từ ngày'), { target: { value: '2026-12-10' } });
    fireEvent.change(screen.getByLabelText('Đến ngày'), { target: { value: '2026-12-10' } });
    await waitFor(() => {
      const params = new URLSearchParams(historyCalls().at(-1)![0].split('?')[1]);
      expect(params.get('fromUtc')).toBe('2026-12-09T17:00:00.000Z');
      expect(params.get('toExclusiveUtc')).toBe('2026-12-10T17:00:00.000Z');
      expect(params.has('toUtc')).toBe(false);
    });
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('shows reversed-range error without issuing a request and recovers after reset', async () => {
    render(<HistoryPage />);
    await waitFor(() => expect(historyCalls()).toHaveLength(1));
    fireEvent.change(screen.getByLabelText('Từ ngày'), { target: { value: '2026-12-11' } });
    await waitFor(() => expect(historyCalls()).toHaveLength(2));
    fireEvent.change(screen.getByLabelText('Đến ngày'), { target: { value: '2026-12-10' } });
    expect(await screen.findByRole('alert')).toHaveProperty('textContent', 'Từ ngày phải trước hoặc bằng Đến ngày.');
    expect(historyCalls()).toHaveLength(2);
    fireEvent.click(screen.getByRole('button', { name: 'Đặt lại' }));
    await waitFor(() => expect(historyCalls()).toHaveLength(3));
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('does not restore stale results when a preceding request completes after invalid selection', async () => {
    let resolveHistory: (value: unknown) => void = () => undefined;
    api.get.mockImplementation((url: string) => url.startsWith('/api/irrigation-logs?')
      ? new Promise(resolve => { resolveHistory = resolve; })
      : Promise.resolve({ data: { items: [] } }));
    render(<HistoryPage />);
    fireEvent.change(screen.getByLabelText('Từ ngày'), { target: { value: '2026-12-11' } });
    fireEvent.change(screen.getByLabelText('Đến ngày'), { target: { value: '2026-12-10' } });
    await screen.findByRole('alert');
    await act(async () => { resolveHistory({ data: { items: [], totalCount: 99 } }); });
    expect(screen.getByText('0', { selector: 'strong' })).toBeTruthy();
    expect(screen.getByRole('alert')).toBeTruthy();
  });
});
