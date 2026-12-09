// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import IrrigationPage from './index'

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), patch: vi.fn() }))

vi.mock('../../contexts/LanguageContext', () => ({
  useLanguage: () => ({ language: 'vi', t: (_key: string, fallback: string) => fallback }),
}))
vi.mock('../../hooks/useSensorHub', () => ({
  useSensorHub: () => ({ onDeviceStatus: () => () => undefined }),
}))
vi.mock('../../services/api-client', () => ({ apiClient: api }))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
  vi.unstubAllEnvs()
})

describe('IrrigationPage telemetry-only mode', () => {
  it('keeps irrigation status and rules visible while hiding all mutation controls', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') {
        return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      }
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [] })
      return Promise.resolve({ data: {} })
    })

    render(
      <MemoryRouter>
        <IrrigationPage />
      </MemoryRouter>
    )

    expect((await screen.findByRole('status')).textContent).toContain('Chế độ demo chỉ xem telemetry')
    await waitFor(() => expect(api.get).toHaveBeenCalledTimes(3))
    expect(screen.getByText('Bơm nước thủ công')).toBeTruthy()
    expect(screen.getByText('Quy tắc tự động')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Bật máy bơm' })).toBeNull()
    expect(screen.queryByRole('button', { name: /DỪNG KHẨN CẤP/ })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Thêm quy tắc' })).toBeNull()
    expect(api.post).not.toHaveBeenCalled()
    expect(api.patch).not.toHaveBeenCalled()
  })
})
