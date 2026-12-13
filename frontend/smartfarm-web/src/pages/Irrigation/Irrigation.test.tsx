// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import IrrigationPage from './index'

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), patch: vi.fn(), put: vi.fn(), delete: vi.fn() }))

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
  vi.restoreAllMocks()
  vi.unstubAllEnvs()
})

describe('IrrigationPage telemetry-only mode', () => {
  it('keeps irrigation status and rules visible while hiding all mutation controls', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') {
        return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      }
      if (url === '/api/irrigation-logs') return Promise.resolve({ data: { items: [] } })
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [] })
      if (url.endsWith('/irrigation-evaluations')) return Promise.resolve({ data: { items: [], totalCount: 0, pageIndex: 1, pageSize: 10, totalPages: 0, hasPreviousPage: false, hasNextPage: false } })
      return Promise.resolve({ data: {} })
    })

    render(
      <MemoryRouter>
        <IrrigationPage />
      </MemoryRouter>
    )

    expect((await screen.findByTestId('irrigation-dry-run-notice')).textContent).toContain('Không tạo lệnh thiết bị')
    await waitFor(() => expect(api.get).toHaveBeenCalledTimes(5))
    expect(screen.getByText('Bơm nước thủ công')).toBeTruthy()
    expect(screen.getByText('Quy tắc tự động')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Yêu cầu bắt đầu tưới/ })).toBeNull()
    expect(screen.queryByRole('button', { name: /Yêu cầu dừng tưới/ })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Thêm quy tắc' })).toBeNull()
    expect(api.post).not.toHaveBeenCalled()
    expect(api.patch).not.toHaveBeenCalled()
    expect(screen.getByRole('heading', { name: 'Lịch sử đánh giá mô phỏng' })).toBeTruthy()
  })

  it('renders evaluation history as dry-run evidence and keeps rule configuration available in monitoring mode', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') {
        return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      }
      if (url === '/api/irrigation-logs') return Promise.resolve({ data: { items: [] } })
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [{
        id: 'rule-1', deviceId: 'device-1', name: 'Dry test', moistureThreshold: 30, targetMoisture: 50,
        minIntervalMinutes: 60, maxDurationSeconds: 45, isEnabled: true,
        createdAtUtc: '2026-12-08T10:00:00Z', updatedAtUtc: '2026-12-08T10:00:00Z',
      }] })
      if (url.endsWith('/irrigation-evaluations')) return Promise.resolve({ data: {
        items: [{ id: 'eval-1', ruleId: 'rule-1', deviceId: 'device-1', evaluatedAtUtc: '2026-12-08T10:00:00Z',
          decision: 'Blocked', reasonCodes: ['SOIL_MOISTURE_UNCALIBRATED'], isDryRun: true,
          soilMoisture: null, soilMoistureAtUtc: null, waterLevel: 100, waterLevelAtUtc: '2026-12-08T10:00:00Z', commandCreated: false }],
        totalCount: 1, pageIndex: 1, pageSize: 10, totalPages: 1, hasPreviousPage: false, hasNextPage: false,
      } })
      return Promise.resolve({ data: {} })
    })

    render(<MemoryRouter><IrrigationPage /></MemoryRouter>)

    expect(await screen.findByText(/SOIL_MOISTURE_UNCALIBRATED/)).toBeTruthy()
    expect(screen.getAllByText('DRY-RUN').length).toBeGreaterThan(0)
    expect(screen.getByText('Không tạo command')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Thêm quy tắc mô phỏng' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Sửa' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Disable dry-run Dry test' })).toBeTruthy()
    expect(screen.getByRole('note').textContent).toContain('không chứng minh evaluator worker đang chạy')
    expect(screen.queryByRole('button', { name: /Yêu cầu bắt đầu tưới/ })).toBeNull()
    expect(api.post).not.toHaveBeenCalled()
  })

  it('updates a rule through the existing owner-scoped update endpoint', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      if (url === '/api/irrigation-logs') return Promise.resolve({ data: { items: [] } })
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [{
        id: 'rule-1', deviceId: 'device-1', name: 'Dry test', moistureThreshold: 30, targetMoisture: 50,
        minIntervalMinutes: 60, maxDurationSeconds: 45, isEnabled: false,
        createdAtUtc: '2026-12-08T10:00:00Z', updatedAtUtc: '2026-12-08T10:00:00Z',
      }] })
      if (url.endsWith('/irrigation-evaluations')) return Promise.resolve({ data: { items: [], totalCount: 0, pageIndex: 1, pageSize: 10, totalPages: 0, hasPreviousPage: false, hasNextPage: false } })
      return Promise.resolve({ data: {} })
    })
    api.put.mockResolvedValue({ data: { id: 'rule-1', deviceId: 'device-1', name: 'Updated dry test', moistureThreshold: 35,
      targetMoisture: 55, minIntervalMinutes: 75, maxDurationSeconds: 50, isEnabled: false,
      createdAtUtc: '2026-12-08T10:00:00Z', updatedAtUtc: '2026-12-08T11:00:00Z' } })

    render(<MemoryRouter><IrrigationPage /></MemoryRouter>)
    fireEvent.click(await screen.findByRole('button', { name: 'Sửa' }))
    fireEvent.change(screen.getByDisplayValue('30'), { target: { value: '35' } })
    fireEvent.click(screen.getByRole('button', { name: 'Lưu cấu hình' }))

    await waitFor(() => expect(api.put).toHaveBeenCalledWith('/api/irrigation-rules/rule-1', expect.objectContaining({ moistureThreshold: 35 })))
    expect(await screen.findByText('Updated dry test')).toBeTruthy()
  })

  it('distinguishes an unavailable evaluation-history endpoint from an empty history', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      if (url === '/api/irrigation-logs') return Promise.resolve({ data: { items: [] } })
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [] })
      if (url.endsWith('/irrigation-evaluations')) return Promise.reject(new Error('not available'))
      return Promise.resolve({ data: {} })
    })

    render(<MemoryRouter><IrrigationPage /></MemoryRouter>)

    expect(await screen.findByText(/Chưa tải được lịch sử đánh giá/)).toBeTruthy()
    expect(screen.queryByText('Chưa có bản ghi đánh giá mô phỏng.')).toBeNull()
  })

  it('deletes a simulation rule only after confirmation', async () => {
    api.get.mockImplementation((url: string) => {
      if (url === '/api/devices?pageSize=50') return Promise.resolve({ data: { items: [{ id: 'device-1', name: 'ESP32 demo', isOnline: true }] } })
      if (url === '/api/irrigation-logs') return Promise.resolve({ data: { items: [] } })
      if (url.endsWith('/irrigation/status')) return Promise.resolve({ data: { isPumpRunning: false } })
      if (url.endsWith('/irrigation-rules')) return Promise.resolve({ data: [{
        id: 'rule-1', deviceId: 'device-1', name: 'Dry test', moistureThreshold: 30, targetMoisture: 50,
        minIntervalMinutes: 60, maxDurationSeconds: 45, isEnabled: false,
        createdAtUtc: '2026-12-08T10:00:00Z', updatedAtUtc: '2026-12-08T10:00:00Z',
      }] })
      if (url.endsWith('/irrigation-evaluations')) return Promise.resolve({ data: { items: [], totalCount: 0, pageIndex: 1, pageSize: 10, totalPages: 0, hasPreviousPage: false, hasNextPage: false } })
      return Promise.resolve({ data: {} })
    })
    api.delete.mockResolvedValue({ data: {} })
    vi.spyOn(window, 'confirm').mockReturnValue(true)

    render(<MemoryRouter><IrrigationPage /></MemoryRouter>)
    fireEvent.click(await screen.findByRole('button', { name: 'Delete simulation Dry test' }))

    await waitFor(() => expect(api.delete).toHaveBeenCalledWith('/api/irrigation-rules/rule-1'))
    expect(screen.queryByText('Dry test')).toBeNull()
    expect(api.delete).toHaveBeenCalledTimes(1)
  })
})
