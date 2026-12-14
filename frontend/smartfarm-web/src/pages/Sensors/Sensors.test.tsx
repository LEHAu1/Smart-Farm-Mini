// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import SensorsPage from './index';

const { getMock } = vi.hoisted(() => ({ getMock: vi.fn() }));
vi.mock('../../services/api-client', () => ({
  apiClient: { get: getMock, patch: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));
vi.mock('../../hooks/useSensorHub', () => ({
  useSensorHub: () => ({ isConnected: true, onTelemetry: () => () => undefined }),
}));

const device = {
  id: 'device-1', ownerId: 'user-1', deviceCode: 'FARM-ESP32-001', name: 'Vườn thử', description: null,
  isOnline: true, isActive: true, createdAtUtc: '2026-12-01T00:00:00Z',
  updatedAtUtc: '2026-12-01T00:00:00Z', lastSeenAtUtc: '2026-12-01T12:00:00Z',
};

afterEach(cleanup);
beforeEach(() => {
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'true');
  vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '2026-11-30T00:00:00Z');
  getMock.mockReset().mockImplementation((url: string) => {
    if (url === '/api/devices') return Promise.resolve({ data: { items: [device] } });
    if (url.endsWith('/sensors/latest')) return Promise.resolve({ data: { deviceId: 'device-1', soilMoisture: 30, airTemperature: 24, airHumidity: 60 } });
    if (url.endsWith('/sensors/history')) return Promise.resolve({ data: {
      deviceId: 'device-1', sensorType: 1, sensorTypeName: 'SoilMoisture', unit: '%',
      dataPoints: [{ value: 30, timestampUtc: '2026-12-01T12:00:00Z' }],
    } });
    if (url.endsWith('/sensors/aggregates')) return Promise.resolve({ data: [{
      id: 'bucket-1', deviceId: 'device-1', sensorType: 5, sensorTypeName: 'WaterLevel',
      hourBucket: new Date().toISOString(), avgValue: null, minValue: 0, maxValue: 100,
      sampleCount: 5, unit: 'state', aggregatedAtUtc: new Date().toISOString(),
    }] });
    return Promise.reject(new Error(`Unexpected GET ${url}`));
  });
});

describe('Sensors page', () => {
  it('offers navigation to add a device when none are registered', async () => {
    getMock.mockResolvedValueOnce({ data: { items: [] } });
    render(<MemoryRouter><SensorsPage /></MemoryRouter>);
    expect(await screen.findByText('Chưa có thiết bị nào')).toBeTruthy();
    expect((await screen.findByRole('link', { name: 'Đi tới trang Thiết bị để thêm' })).getAttribute('href')).toBe('/devices');
  });

  it('loads raw sensor history, supports accessible sensor/range controls, and requests aggregates for 30 days', async () => {
    render(<MemoryRouter><SensorsPage /></MemoryRouter>);
    const user = userEvent.setup();
    expect(await screen.findByRole('heading', { name: 'Thông số môi trường chi tiết' })).toBeTruthy();
    expect(await screen.findByRole('img', { name: 'Biểu đồ lịch sử cảm biến' })).toBeTruthy();
    expect(getMock).toHaveBeenCalledWith('/api/devices/device-1/sensors/history', expect.objectContaining({
      params: expect.objectContaining({ sensorType: 1 }),
    }));

    await user.click(screen.getByRole('button', { name: /Mực nước/ }));
    expect(screen.getByRole('button', { name: /Mực nước/ }).getAttribute('aria-pressed')).toBe('true');
    await user.click(screen.getByRole('button', { name: '30d' }));
    await waitFor(() => expect(getMock).toHaveBeenCalledWith('/api/devices/device-1/sensors/aggregates', expect.objectContaining({
      params: expect.objectContaining({ sensorType: 5 }),
    })));
    expect(await screen.findByText(/Có giờ ghi nhận cả hai trạng thái/)).toBeTruthy();
  });

  it('labels missing soil calibration and unsupported water temperature without inventing readings', async () => {
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'false');
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '');
    getMock.mockImplementation((url: string) => {
      if (url === '/api/devices') return Promise.resolve({ data: { items: [device] } });
      if (url.endsWith('/sensors/latest')) return Promise.resolve({ data: { deviceId: 'device-1', soilMoisture: null, waterTemperature: null } });
      if (url.endsWith('/sensors/history')) return Promise.resolve({ data: {
        deviceId: 'device-1', sensorType: 1, sensorTypeName: 'SoilMoisture', unit: '%', dataPoints: [],
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });

    render(<MemoryRouter><SensorsPage /></MemoryRouter>);
    expect(await screen.findAllByText('Chưa hiệu chuẩn')).not.toHaveLength(0);
    expect(screen.getByText('Chưa tích hợp')).toBeTruthy();
    expect(screen.getByText('Chưa hiệu chuẩn độ ẩm đất')).toBeTruthy();
    expect(screen.getByRole('button', { name: /Nhiệt độ nước/ }).hasAttribute('disabled')).toBe(true);
  });

  it('hides uncalibrated live and historical soil values even when raw data is zero', async () => {
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'false');
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '');
    getMock.mockImplementation((url: string) => {
      if (url === '/api/devices') return Promise.resolve({ data: { items: [device] } });
      if (url.endsWith('/sensors/latest')) return Promise.resolve({ data: { deviceId: 'device-1', soilMoisture: 0 } });
      if (url.endsWith('/sensors/history')) return Promise.resolve({ data: {
        deviceId: 'device-1', sensorType: 1, sensorTypeName: 'SoilMoisture', unit: '%',
        dataPoints: [{ value: 0, timestampUtc: new Date().toISOString() }],
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });

    render(<MemoryRouter><SensorsPage /></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Thông số môi trường chi tiết' })).toBeTruthy();
    expect(await screen.findByText('Chưa hiệu chuẩn')).toBeTruthy();
    expect(screen.queryByText('0.0 %')).toBeNull();
    expect(await screen.findByText('Chưa hiệu chuẩn độ ẩm đất')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'CSV' }).hasAttribute('disabled')).toBe(true);
  });

  it('renders only post-calibration history and tooltips when a valid calibration cutoff is configured', async () => {
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATED', 'true');
    vi.stubEnv('VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC', '2026-12-01T12:00:00Z');
    getMock.mockImplementation((url: string) => {
      if (url === '/api/devices') return Promise.resolve({ data: { items: [device] } });
      if (url.endsWith('/sensors/latest')) return Promise.resolve({ data: { deviceId: 'device-1', soilMoisture: 0 } });
      if (url.endsWith('/sensors/history')) return Promise.resolve({ data: {
        deviceId: 'device-1', sensorType: 1, sensorTypeName: 'SoilMoisture', unit: '%',
        dataPoints: [
          { value: 0, timestampUtc: '2026-12-01T11:59:00Z' },
          { value: 41, timestampUtc: '2026-12-01T12:01:00Z' },
        ],
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });

    render(<MemoryRouter><SensorsPage /></MemoryRouter>);
    expect(await screen.findByText(/Trung bình: 41\.0 %/)).toBeTruthy();
    expect(screen.queryByText('0.0 %')).toBeNull();
    expect(await screen.findByText(/Số mẫu: 1/)).toBeTruthy();
    expect(screen.getByRole('button', { name: 'CSV' }).hasAttribute('disabled')).toBe(false);
    const chart = screen.getByRole('img', { name: 'Biểu đồ lịch sử cảm biến' });
    expect(chart.querySelectorAll('circle')).toHaveLength(1);
    expect(chart.querySelector('circle title')?.textContent).toContain('41.0 %');
  });
});
