// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import DashboardPage from './index';

const { getMock, onTelemetryMock } = vi.hoisted(() => ({ getMock: vi.fn(), onTelemetryMock: vi.fn() }));

vi.mock('../../services/api-client', () => ({
  apiClient: { get: getMock },
}));

vi.mock('../../hooks/useSensorHub', () => ({
  useSensorHub: () => ({
    isConnected: true,
    connectionStatus: 'connected',
    transport: 'Unknown',
    onTelemetry: onTelemetryMock,
    onDeviceStatus: () => () => undefined,
  }),
}));

vi.mock('../../contexts/LanguageContext', () => ({
  useLanguage: () => ({ language: 'vi', t: (_key: string, fallback: string) => fallback }),
}));

afterEach(() => {
  cleanup();
  vi.unstubAllEnvs();
});

beforeEach(() => {
  vi.stubEnv('VITE_DEMO_MODE', 'false');
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'false');
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '');
  onTelemetryMock.mockReset().mockImplementation(() => () => undefined);
  getMock.mockReset().mockImplementation((url: string) => {
    if (url === '/api/Dashboard/summary') {
      return Promise.resolve({
        data: {
          devices: { totalDevices: 1, onlineDevices: 0, offlineDevices: 1, activeIrrigatingDevices: 0 },
          sensors: { averageAirTemperature: 26.4, averageAirHumidity: 71.2, averageWaterLevel: 100 },
          isAnyPumpRunning: false,
          recentAlerts: [],
          recentIrrigationLogs: [],
        },
      });
    }
    if (url === '/api/Dashboard/system-health') return Promise.resolve({ data: null });
    if (url === '/api/devices?pageSize=50') return Promise.resolve({ data: { items: [{
      id: 'device-1',
      name: 'ESP32 demo',
      deviceCode: 'FARM-E2E-001',
      isOnline: false,
      lastSeenAtUtc: '2026-11-27T10:10:00Z',
    }] } });
    if (url === '/api/devices/device-1/sensors/latest') {
      return Promise.resolve({
        data: {
          deviceId: 'device-1',
          airTemperature: 26.4,
          airHumidity: 71.2,
          waterLevel: 100,
          lastUpdatedAtUtc: '2026-11-27T10:15:00Z',
        },
      });
    }
    return Promise.reject(new Error(`Unexpected GET ${url}`));
  });
});

function renderDashboard() {
  render(
    <MemoryRouter>
      <DashboardPage />
    </MemoryRouter>,
  );
}

describe('Dashboard telemetry clarity', () => {
  it('restores the latest reading timestamp and marks offline values as stale', async () => {
    renderDashboard();

    expect(await screen.findByText(/Cập nhật lần cuối/)).toBeTruthy();
    expect(screen.getByRole('status').textContent).toContain('có thể vẫn hiển thị số đo gần nhất');
    expect(screen.getByRole('status').textContent).toContain('FARM-E2E-001');
    expect(getMock).toHaveBeenCalledWith('/api/devices/device-1/sensors/latest');
  });

  it('shows measurement time separately when an offline device has no last-contact timestamp', async () => {
    const defaultGet = getMock.getMockImplementation();
    getMock.mockImplementation((url: string) => url === '/api/devices?pageSize=50'
      ? Promise.resolve({ data: { items: [{
        id: 'device-1', name: 'ESP32 demo', deviceCode: 'FARM-E2E-001', isOnline: false, lastSeenAtUtc: null,
      }] } })
      : defaultGet?.(url));

    renderDashboard();

    expect(await screen.findByText(/Số đo cuối/)).toBeTruthy();
    expect(screen.getByText(/Chưa có mốc liên hệ cuối/)).toBeTruthy();
  });

  it('labels saved demo readings and does not infer MQTT status from SignalR', async () => {
    vi.stubEnv('VITE_DEMO_MODE', 'true');
    renderDashboard();

    expect(await screen.findByText('CHẾ ĐỘ DEMO RELEASE B')).toBeTruthy();
    expect(screen.getByText(/Số đo minh họa đã lưu, không phải telemetry ESP32 trực tiếp/)).toBeTruthy();
    expect(screen.getByText('MQTT CHƯA XÁC ĐỊNH')).toBeTruthy();
    expect(screen.getByText('Connected')).toBeTruthy();
    expect(screen.getByText('Số đo cảm biến đã lưu')).toBeTruthy();
    expect(screen.queryByText('TELEMETRY MQTT ĐANG TẮT')).toBeNull();
  });

  it('does not show a negotiation label while SignalR is connected', async () => {
    renderDashboard();

    expect(await screen.findByText('Không công khai')).toBeTruthy();
    expect(screen.queryByText('Negotiating…')).toBeNull();
  });

  it('distinguishes unsupported sensors and presents WaterLevel as binary', async () => {
    renderDashboard();

    expect(await screen.findAllByText('Chưa tích hợp')).toHaveLength(1);
    expect(screen.getByText('Chưa hiệu chuẩn')).toBeTruthy();
    expect(screen.getByText('Đủ nước')).toBeTruthy();
    expect(screen.queryByText('100.0 %')).toBeNull();
  });

  it('shows no data after calibration until SoilMoisture is reported', async () => {
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'true');
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '2026-11-27T10:00:00Z');
    renderDashboard();

    expect(await screen.findByText('Chưa có dữ liệu')).toBeTruthy();
  });

  it('does not treat the shared telemetry timestamp as soil-specific calibration provenance', async () => {
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'true');
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '2026-11-27T10:00:00Z');
    renderDashboard();
    const onTelemetry = onTelemetryMock.mock.calls[0]?.[0] as
      | ((telemetry: { deviceId: string; soilMoisture: number; lastUpdatedAtUtc: string }) => void)
      | undefined;
    expect(onTelemetry).toBeTypeOf('function');

    act(() => onTelemetry?.({
      deviceId: 'device-1',
      soilMoisture: 43.26,
      lastUpdatedAtUtc: '2026-11-27T10:16:00Z',
    }));

    expect(await screen.findAllByText('Chưa có dữ liệu')).not.toHaveLength(0);
    expect(screen.queryByText('43.3 %')).toBeNull();
  });

  it('hides quick irrigation in the fail-closed telemetry-only mode', async () => {
    renderDashboard();

    expect(screen.queryByRole('link', { name: 'Bật tưới nhanh' })).toBeNull();
    expect(screen.getByRole('link', { name: 'Xem cảm biến chi tiết' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Chi tiết tưới →' })).toBeTruthy();
    expect(screen.queryByRole('link', { name: 'Điều khiển →' })).toBeNull();
  });
});
