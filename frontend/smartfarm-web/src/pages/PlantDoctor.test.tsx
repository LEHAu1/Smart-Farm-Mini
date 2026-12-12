// @vitest-environment jsdom
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import PlantDoctorPage from './PlantDoctor';

const { getMock, postMock } = vi.hoisted(() => ({ getMock: vi.fn(), postMock: vi.fn() }));
vi.mock('../services/api-client', () => ({ apiClient: { get: (...args: unknown[]) => getMock(...args), post: (...args: unknown[]) => postMock(...args), delete: vi.fn() } }));

describe('PlantDoctorPage', () => {
  beforeEach(() => {
    getMock.mockReset(); postMock.mockReset();
    getMock.mockImplementation((url: string) => {
      if (url === '/api/plant-doctor/profiles') return Promise.resolve({ data: [{ id: 'profile-1', deviceId: 'device-1', name: 'Basil', species: 'Ocimum basilicum' }] });
      if (url.startsWith('/api/plant-doctor/profiles/')) return Promise.resolve({ data: [] });
      if (url.startsWith('/api/Devices')) return Promise.resolve({ data: { items: [{ id: 'device-1', isActive: true, name: 'Demo', deviceCode: 'DEMO-1' }] } });
      if (url.startsWith('/api/cameras')) return Promise.resolve({ data: { items: [] } });
      return Promise.resolve({ data: [] });
    });
  });

  it('loads profile resources and exposes no irrigation actuator control', async () => {
    render(<PlantDoctorPage />);
    expect(await screen.findByRole('heading', { name: 'Plant Doctor' })).toBeTruthy();
    await waitFor(() => expect(getMock).toHaveBeenCalledTimes(3));
    fireEvent.change(screen.getByRole('combobox', { name: 'Hồ sơ cây' }), { target: { value: 'profile-1' } });
    expect(await screen.findByRole('button', { name: 'Quét thủ công' })).toBeTruthy();
    await waitFor(() => expect(getMock).toHaveBeenCalledTimes(6));
    expect((screen.getByRole('button', { name: 'Quét thủ công' }) as HTMLButtonElement).disabled).toBe(true);
    expect(screen.queryByRole('button', { name: /bật bơm|bật tưới|relay|actuator/i })).toBeNull();
    expect((screen.getByRole('button', { name: 'Gửi' }) as HTMLButtonElement).disabled).toBe(true);
    expect(postMock).not.toHaveBeenCalled();
  });
});
