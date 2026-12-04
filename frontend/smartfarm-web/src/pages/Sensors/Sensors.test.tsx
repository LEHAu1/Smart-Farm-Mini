// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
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
  it('loads raw sensor history, supports accessible sensor/range controls, and requests aggregates for 30 days', async () => {
    render(<SensorsPage />);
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
    getMock.mockImplementation((url: string) => {
      if (url === '/api/devices') return Promise.resolve({ data: { items: [device] } });
      if (url.endsWith('/sensors/latest')) return Promise.resolve({ data: { deviceId: 'device-1', soilMoisture: null, waterTemperature: null } });
      if (url.endsWith('/sensors/history')) return Promise.resolve({ data: {
        deviceId: 'device-1', sensorType: 1, sensorTypeName: 'SoilMoisture', unit: '%', dataPoints: [],
      } });
      return Promise.reject(new Error(`Unexpected GET ${url}`));
    });

    render(<SensorsPage />);
    expect(await screen.findAllByText('Chưa hiệu chuẩn')).not.toHaveLength(0);
    expect(screen.getByText('Chưa tích hợp')).toBeTruthy();
    expect(screen.getByText('Chưa hiệu chuẩn độ ẩm đất')).toBeTruthy();
    expect(screen.getByRole('button', { name: /Nhiệt độ nước/ }).hasAttribute('disabled')).toBe(true);
  });
});
