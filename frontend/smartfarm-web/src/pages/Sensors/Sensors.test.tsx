// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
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
  id: 'device-1',
  ownerId: 'user-1',
  deviceCode: 'FARM-ESP32-001',
  name: 'Vườn thử',
  description: null,
  isOnline: true,
  isActive: true,
  createdAtUtc: '2026-12-01T00:00:00Z',
  updatedAtUtc: '2026-12-01T00:00:00Z',
  lastSeenAtUtc: '2026-12-01T12:00:00Z',
};

afterEach(cleanup);
beforeEach(() => {
  getMock.mockReset().mockImplementation((url: string) => {
    if (url.startsWith('/api/devices') && !url.includes('/sensors/')) {
      return Promise.resolve({ data: { items: [device] } });
    }
    if (url.endsWith('/sensors/latest')) {
      return Promise.resolve({
        data: { deviceId: 'device-1', soilMoisture: 68.5, airTemperature: 26.4, airHumidity: 71.2 },
      });
    }
    if (url.endsWith('/sensors/history')) {
      return Promise.resolve({
        data: {
          deviceId: 'device-1',
          sensorType: 1,
          sensorTypeName: 'SoilMoisture',
          unit: '%',
          dataPoints: [{ value: 68.5, timestampUtc: '2026-12-01T12:00:00Z' }],
        },
      });
    }
    if (url.endsWith('/sensors/aggregates')) {
      return Promise.resolve({ data: [] });
    }
    return Promise.resolve({ data: {} });
  });
});

describe('Sensors page', () => {
  it('renders device selector and sensor telemetry cards when devices exist', async () => {
    render(
      <MemoryRouter>
        <SensorsPage />
      </MemoryRouter>
    );
    expect(await screen.findByText('68.5 %')).toBeTruthy();
    expect(await screen.findByText('26.4 °C')).toBeTruthy();
    expect(await screen.findByText('71.2 %')).toBeTruthy();
  });

  it('renders empty state when no devices are registered', async () => {
    getMock.mockResolvedValueOnce({ data: { items: [] } });
    render(
      <MemoryRouter>
        <SensorsPage />
      </MemoryRouter>
    );
    expect(await screen.findByText('Chưa có thiết bị nào')).toBeTruthy();
  });
});
