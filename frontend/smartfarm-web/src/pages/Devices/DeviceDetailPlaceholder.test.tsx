// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { Link, MemoryRouter, Route, Routes } from 'react-router-dom';
import DeviceDetailPlaceholder from './DeviceDetailPlaceholder';

const { getMock, onTelemetryMock, onDeviceStatusMock } = vi.hoisted(() => ({
  getMock: vi.fn(),
  onTelemetryMock: vi.fn(),
  onDeviceStatusMock: vi.fn(),
}));

vi.mock('../../services/api-client', () => ({ apiClient: { get: getMock } }));
vi.mock('../../hooks/useSensorHub', () => ({
  useSensorHub: () => ({ onTelemetry: onTelemetryMock, onDeviceStatus: onDeviceStatusMock }),
}));
vi.mock('../../contexts/LanguageContext', () => ({ useLanguage: () => ({ language: 'vi' }) }));

const devices = [
  { id: 'device-1', ownerId: 'owner-1', deviceCode: 'FARM-ESP32-001', name: 'Vườn A', isOnline: true, isActive: true, createdAtUtc: '2026-12-01T00:00:00Z', updatedAtUtc: '2026-12-01T00:00:00Z' },
  { id: 'device-2', ownerId: 'owner-1', deviceCode: 'FARM-ESP32-002', name: 'Vườn B', isOnline: false, isActive: true, createdAtUtc: '2026-12-01T00:00:00Z', updatedAtUtc: '2026-12-01T00:00:00Z' },
];

function telemetry(deviceId: string, values: Record<string, number | string>) {
  return { deviceId, ...values };
}

function renderDetail(initialEntry = '/devices/device-1') {
  return render(<MemoryRouter initialEntries={[initialEntry]}>
    <Routes>
      <Route path="/devices/:deviceId" element={<DeviceDetailPlaceholder />} />
      <Route path="/devices/:deviceId/sensors" element={<DeviceDetailPlaceholder />} />
    </Routes>
  </MemoryRouter>);
}

function renderSwitchableDetail() {
  return render(<MemoryRouter initialEntries={['/devices/device-1']}>
    <Link to="/devices/device-2" aria-label="Switch device">Switch device</Link>
    <Routes><Route path="/devices/:deviceId" element={<DeviceDetailPlaceholder />} /></Routes>
  </MemoryRouter>);
}

afterEach(() => { cleanup(); vi.unstubAllEnvs(); });
beforeEach(() => {
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'true');
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '2026-12-01T00:00:00Z');
  onTelemetryMock.mockReset().mockImplementation(() => () => undefined);
  onDeviceStatusMock.mockReset().mockImplementation(() => () => undefined);
  getMock.mockReset().mockImplementation((url: string) => {
    if (url === '/api/devices?pageSize=100') return Promise.resolve({ data: { items: devices } });
    if (url === '/api/devices/device-1/sensors/latest') return Promise.resolve({ data: telemetry('device-1', {
      airTemperature: 27.4, airHumidity: 72, soilMoisture: 43.5, waterLevel: 100, lastUpdatedAtUtc: '2026-12-03T10:00:00Z',
    }) });
    if (url === '/api/devices/device-2/sensors/latest') return Promise.resolve({ data: telemetry('device-2', {
      airTemperature: 20, airHumidity: 40, waterLevel: 0, lastUpdatedAtUtc: '2026-12-03T09:00:00Z',
    }) });
    return Promise.reject(new Error(`Unexpected GET ${url}`));
  });
});

describe('Device detail telemetry', () => {
  it('shows a loading state until the device list and readings resolve', async () => {
    let resolveDevices!: (value: { data: { items: typeof devices } }) => void;
    getMock.mockReturnValueOnce(new Promise((resolve) => { resolveDevices = resolve; }));
    renderDetail();

    expect(screen.getByRole('main').getAttribute('aria-busy')).toBe('true');
    expect(screen.getByText('Đang tải thiết bị…')).toBeTruthy();

    await act(async () => resolveDevices({ data: { items: devices } }));
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
  });

  it('loads readings for the route device and renders sensor availability correctly', async () => {
    renderDetail('/devices/device-1/sensors');
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    expect(screen.getByText('72.0 %')).toBeTruthy();
    expect(screen.getByText('Chưa có dữ liệu')).toBeTruthy();
    expect(screen.queryByText('43.5 %')).toBeNull();
    expect(screen.getByText('Đủ nước')).toBeTruthy();
    expect(screen.getByText('Chưa tích hợp')).toBeTruthy();
    expect(screen.getByText(/Cập nhật lần cuối/).textContent).toContain('2026');
    expect(getMock).toHaveBeenCalledWith('/api/devices/device-1/sensors/latest');
  });

  it('shows a real empty state without fabricating measurements', async () => {
    getMock.mockImplementation((url: string) => url === '/api/devices?pageSize=100'
      ? Promise.resolve({ data: { items: devices } })
      : Promise.resolve({ data: { deviceId: 'device-1', lastUpdatedAtUtc: null } }));
    renderDetail();
    expect(await screen.findAllByText('Chưa có dữ liệu')).toHaveLength(4);
    expect(screen.getByText('Thiết bị chưa có dữ liệu cảm biến được lưu.')).toBeTruthy();
  });

  it('keeps the page and shows an error when the latest-reading request fails', async () => {
    getMock.mockImplementation((url: string) => url === '/api/devices?pageSize=100'
      ? Promise.resolve({ data: { items: devices } })
      : Promise.reject(new Error('HTTP 500')));
    renderDetail();
    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(await screen.findByRole('heading', { name: /Vườn A/ })).toBeTruthy();
  });

  it('keeps the last saved reading visible when a manual refresh fails', async () => {
    let latestCalls = 0;
    getMock.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=100') return Promise.resolve({ data: { items: devices } });
      latestCalls += 1;
      return latestCalls === 1
        ? Promise.resolve({ data: telemetry('device-1', { airTemperature: 27.4, lastUpdatedAtUtc: '2026-12-03T10:00:00Z' }) })
        : Promise.reject(new Error('HTTP 503'));
    });
    renderDetail();

    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Làm mới số đo' }));
    expect(await screen.findByText('Không thể làm mới dữ liệu cảm biến.')).toBeTruthy();
    expect(screen.getByText('27.4 °C')).toBeTruthy();
  });

  it('does not request or display telemetry for a device outside the owned device list', async () => {
    getMock.mockImplementation((url: string) => url === '/api/devices?pageSize=100'
      ? Promise.resolve({ data: { items: [devices[1]] } })
      : Promise.reject(new Error('must not fetch')));
    renderDetail();
    expect(await screen.findByRole('status')).toBeTruthy();
    expect(getMock).toHaveBeenCalledTimes(1);
  });

  it('discards an API response whose device identity does not match the route', async () => {
    getMock.mockImplementation((url: string) => url === '/api/devices?pageSize=100'
      ? Promise.resolve({ data: { items: devices } })
      : Promise.resolve({ data: telemetry('device-2', { airTemperature: 99 }) }));
    renderDetail();

    expect((await screen.findAllByText('Chưa có dữ liệu')).length).toBeGreaterThan(0);
    expect(screen.queryByText('99.0 °C')).toBeNull();
  });

  it('updates only from matching-device SignalR telemetry and keeps the saved timestamp', async () => {
    renderDetail();
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    const handler = onTelemetryMock.mock.calls[0][0] as (value: Record<string, unknown>) => void;
    act(() => handler(telemetry('device-2', { airTemperature: 99 })));
    expect(screen.queryByText('99.0 °C')).toBeNull();
    act(() => handler(telemetry('device-1', { airTemperature: 28.1, lastUpdatedAtUtc: '2026-12-03T10:01:00Z' })));
    expect(await screen.findByText('28.1 °C')).toBeTruthy();
    const exactTimestamp = new Date('2026-12-03T10:01:00Z').toLocaleString('vi-VN');
    expect(screen.getByText((_, element) =>
      element?.textContent === `Cập nhật lần cuối: ${exactTimestamp}`,
    )).toBeTruthy();
  });

  it('restores persisted readings after the page is rendered again', async () => {
    const first = renderDetail();
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    first.unmount();
    renderDetail();
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    expect(getMock).toHaveBeenCalledWith('/api/devices/device-1/sensors/latest');
  });

  it('loads the newly selected device and does not carry the previous device readings over', async () => {
    renderSwitchableDetail();
    expect(await screen.findByText('27.4 °C')).toBeTruthy();
    fireEvent.click(screen.getByRole('link', { name: 'Switch device' }));
    expect(await screen.findByText('20.0 °C')).toBeTruthy();
    expect(screen.getByText('Thiếu nước')).toBeTruthy();
    expect(screen.queryByText('27.4 °C')).toBeNull();
    expect(getMock).toHaveBeenCalledWith('/api/devices/device-2/sensors/latest');
  });

  it('labels offline values as stale and supports retry', async () => {
    getMock.mockImplementationOnce(() => Promise.resolve({ data: { items: [{ ...devices[1], lastSeenAtUtc: '2026-12-03T08:00:00Z' }] } }));
    getMock.mockImplementationOnce(() => Promise.reject(new Error('temporary')));
    renderDetail('/devices/device-2');
    expect(await screen.findByText(/Ngoại tuyến · số đo/)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Làm mới số đo' }));
    expect(await screen.findByText('20.0 °C')).toBeTruthy();
  });
});
