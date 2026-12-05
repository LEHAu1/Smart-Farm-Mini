// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import AlertsPage from './index';

const { getMock, patchMock } = vi.hoisted(() => ({ getMock: vi.fn(), patchMock: vi.fn() }));
vi.mock('../../services/api-client', () => ({
  apiClient: { get: getMock, patch: patchMock, post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

const unresolvedAlert = {
  id: 'alert-1', deviceId: 'device-1', alertCode: 'LOW_WATER_LEVEL', title: 'Mực nước thấp',
  message: 'Bình chứa sắp cạn.', severity: 3, severityName: 'Critical', isResolved: false,
  createdAtUtc: '2026-12-01T10:00:00Z', resolvedAtUtc: null,
};

afterEach(cleanup);
beforeEach(() => {
  getMock.mockReset().mockImplementation((url: string) => {
    if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 1, critical: 1, warning: 0, info: 0, unresolved: 1 } });
    if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
    if (url === '/api/alerts') return Promise.resolve({ data: { items: [unresolvedAlert], totalCount: 1, pageIndex: 1, pageSize: 15, totalPages: 1 } });
    return Promise.reject(new Error(`Unexpected GET ${url}`));
  });
  patchMock.mockReset();
});

describe('Alerts page', () => {
  it('loads summary and alerts using the pageIndex contract', async () => {
    render(<AlertsPage />);
    expect(await screen.findByRole('heading', { name: 'Mực nước thấp' })).toBeTruthy();
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: { pageIndex: 1, pageSize: 15 },
    })));
    expect(await screen.findByText('Chưa xử lý')).toBeTruthy();
  });

  it('labels a manual acknowledgement without claiming the condition recovered', async () => {
    let acknowledged = false;
    getMock.mockImplementation((url: string) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 1, critical: 1, warning: 0, info: 0, unresolved: acknowledged ? 0 : 1 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
      if (url === '/api/alerts') return Promise.resolve({ data: {
        items: [acknowledged ? {
          ...unresolvedAlert, isResolved: true, resolutionType: 'ManualAcknowledgement',
          resolvedAtUtc: '2026-12-01T11:00:00Z', conditionRecoveredAtUtc: null,
        } : unresolvedAlert],
        totalCount: 1, pageIndex: 1, pageSize: 15, totalPages: 1,
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    patchMock.mockImplementation(async () => {
      acknowledged = true;
      return { data: {
      ...unresolvedAlert, isResolved: true, resolutionType: 'ManualAcknowledgement',
      resolvedAtUtc: '2026-12-01T11:00:00Z', conditionRecoveredAtUtc: null,
      } };
    });
    render(<AlertsPage />);
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'Đánh dấu đã xử lý' }));
    expect(await screen.findByText(/không đồng nghĩa điều kiện đã hồi phục/i)).toBeTruthy();
    expect(await screen.findByText(/Đã xác nhận thủ công/)).toBeTruthy();
    expect(screen.queryByText(/Điều kiện hồi phục lúc/)).toBeNull();
  });

  it('shows the separately observed recovery time after a manual acknowledgement', async () => {
    getMock.mockImplementation((url: string) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 1, critical: 1, warning: 0, info: 0, unresolved: 0 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
      if (url === '/api/alerts') return Promise.resolve({ data: { items: [{
        ...unresolvedAlert, isResolved: true, resolutionType: 'ManualAcknowledgement',
        resolvedAtUtc: '2026-12-01T11:00:00Z', conditionRecoveredAtUtc: '2026-12-01T12:00:00Z',
      }], totalCount: 1, pageIndex: 1, pageSize: 15, totalPages: 1 } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    render(<AlertsPage />);
    expect(await screen.findByText(/Đã xác nhận thủ công/)).toBeTruthy();
    expect(screen.getByText(/Điều kiện hồi phục lúc/)).toBeTruthy();
  });

  it('distinguishes a list-loading error from an empty result and retries successfully', async () => {
    let listAttempts = 0;
    getMock.mockImplementation((url: string) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 0, critical: 0, warning: 0, info: 0, unresolved: 0 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
      if (url === '/api/alerts') {
        listAttempts += 1;
        return listAttempts === 1
          ? Promise.reject(new Error('Network unavailable'))
          : Promise.resolve({ data: { items: [unresolvedAlert], totalCount: 1, pageIndex: 1, pageSize: 15, totalPages: 1 } });
      }
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    render(<AlertsPage />);
    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.queryByText('Không có cảnh báo phù hợp bộ lọc.')).toBeNull();
    const user = userEvent.setup();
    await user.click(screen.getByRole('button', { name: 'Thử lại' }));
    expect(await screen.findByRole('heading', { name: 'Mực nước thấp' })).toBeTruthy();
    expect(listAttempts).toBe(2);
  });

  it('sends selected filters with the correct backend parameter names', async () => {
    render(<AlertsPage />);
    const user = userEvent.setup();
    await screen.findByText('Mực nước thấp');
    await user.selectOptions(screen.getByRole('combobox', { name: 'Mức độ cảnh báo' }), '3');
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: { pageIndex: 1, pageSize: 15, severity: '3' },
    })));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Trạng thái giải quyết' }), 'false');
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: { pageIndex: 1, pageSize: 15, severity: '3', isResolved: 'false' },
    })));
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts/summary', expect.objectContaining({
      params: { severity: '3', isResolved: 'false' },
    })));
  });

  it('filters by alert code accessibly, sends only alertCode when selected, and resets pagination', async () => {
    getMock.mockImplementation((url: string, config?: { params?: { pageIndex?: number } }) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 20, critical: 20, warning: 0, info: 0, unresolved: 20 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
      if (url === '/api/alerts') return Promise.resolve({ data: {
        items: [unresolvedAlert], totalCount: 20, pageIndex: config?.params?.pageIndex ?? 1, pageSize: 15, totalPages: 2,
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    render(<AlertsPage />);
    const user = userEvent.setup();
    await screen.findByText('Mực nước thấp');
    await user.click(screen.getByRole('button', { name: 'Trang sau' }));
    expect(await screen.findByText('2 / 2')).toBeTruthy();
    await user.selectOptions(screen.getByRole('combobox', { name: 'Loại cảnh báo' }), 'LOW_WATER_LEVEL');
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: { pageIndex: 1, pageSize: 15, alertCode: 'LOW_WATER_LEVEL' },
    })));
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts/summary', expect.objectContaining({
      params: { alertCode: 'LOW_WATER_LEVEL' },
    })));
    expect((screen.getByRole('combobox', { name: 'Loại cảnh báo' }) as HTMLSelectElement).value).toBe('LOW_WATER_LEVEL');
    expect(await screen.findByText('1 / 2')).toBeTruthy();
  });

  it('sends the active filters to both the list and summary endpoints', async () => {
    getMock.mockImplementation((url: string) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 1, critical: 1, warning: 0, info: 0, unresolved: 0 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'Test Garden' }] } });
      if (url === '/api/alerts') return Promise.resolve({ data: { items: [], totalCount: 0, pageIndex: 1, pageSize: 15, totalPages: 1 } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    render(<AlertsPage />);
    const user = userEvent.setup();
    await screen.findByRole('option', { name: 'Test Garden' });
    await user.selectOptions(screen.getByRole('combobox', { name: 'Thiết bị' }), 'device-1');
    await user.selectOptions(screen.getByRole('combobox', { name: 'Loại cảnh báo' }), 'LOW_WATER_LEVEL');
    await user.selectOptions(screen.getByRole('combobox', { name: 'Mức độ cảnh báo' }), '3');
    await user.selectOptions(screen.getByRole('combobox', { name: 'Trạng thái giải quyết' }), 'false');

    const expectedFilters = {
      deviceId: 'device-1',
      alertCode: 'LOW_WATER_LEVEL',
      severity: '3',
      isResolved: 'false',
    };
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts/summary', expect.objectContaining({ params: expectedFilters })));
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: { pageIndex: 1, pageSize: 15, ...expectedFilters },
    })));
  });

  it('reloads the filtered summary after manually acknowledging an alert', async () => {
    patchMock.mockResolvedValue({ data: {
      ...unresolvedAlert, isResolved: true, resolutionType: 'ManualAcknowledgement',
      resolvedAtUtc: '2026-12-01T11:00:00Z', conditionRecoveredAtUtc: null,
    } });
    render(<AlertsPage />);
    const user = userEvent.setup();
    await user.selectOptions(screen.getByRole('combobox', { name: 'Trạng thái giải quyết' }), 'false');
    await user.click(await screen.findByRole('button', { name: 'Đánh dấu đã xử lý' }));
    await waitFor(() => {
      const unresolvedSummaryRequests = getMock.mock.calls.filter(([url, config]) =>
        url === '/api/alerts/summary' && config?.params?.isResolved === 'false');
      expect(unresolvedSummaryRequests.length).toBeGreaterThanOrEqual(2);
    });
  });

  it('moves back when acknowledging the only unresolved alert on a later page', async () => {
    getMock.mockImplementation((url: string, config?: { params?: { pageIndex?: number } }) => {
      if (url === '/api/alerts/summary') return Promise.resolve({ data: { total: 16, critical: 16, warning: 0, info: 0, unresolved: 16 } });
      if (url === '/api/devices') return Promise.resolve({ data: { items: [] } });
      if (url === '/api/alerts') {
        const pageIndex = config?.params?.pageIndex ?? 1;
        return Promise.resolve({ data: {
          items: pageIndex === 2 ? [unresolvedAlert] : [],
          totalCount: 16, pageIndex, pageSize: 15, totalPages: 2,
        } });
      }
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });
    patchMock.mockResolvedValue({ data: {
      ...unresolvedAlert, isResolved: true, resolutionType: 'ManualAcknowledgement',
      resolvedAtUtc: '2026-12-01T11:00:00Z', conditionRecoveredAtUtc: null,
    } });
    render(<AlertsPage />);
    const user = userEvent.setup();
    await user.selectOptions(screen.getByRole('combobox', { name: 'Trạng thái giải quyết' }), 'false');
    await user.click(screen.getByRole('button', { name: 'Trang sau' }));
    expect(await screen.findByText('2 / 2')).toBeTruthy();
    await user.click(await screen.findByRole('button', { name: 'Đánh dấu đã xử lý' }));
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/alerts', expect.objectContaining({
      params: expect.objectContaining({ pageIndex: 1, isResolved: 'false' }),
    })));
    expect(await screen.findByText('1 / 2')).toBeTruthy();
  });
});
