import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './api-client'
import {
  canRequestManualIrrigation,
  requestManualIrrigationStart,
  requestManualIrrigationStop,
} from './manual-irrigation-service'

vi.mock('./api-client', () => ({ apiClient: { post: vi.fn() } }))

afterEach(() => vi.clearAllMocks())

describe('manual irrigation API', () => {
  it('sends a bounded start request with an idempotency key', async () => {
    const response = { sessionId: 'session-1', commandStatus: 'Pending' }
    vi.mocked(apiClient.post).mockResolvedValueOnce({ data: response })

    const result = await requestManualIrrigationStart('device-1', {
      idempotencyKey: '6aa80936-6021-4857-a4ca-bc21fd9ce2aa',
      durationSeconds: 30,
    })

    expect(apiClient.post).toHaveBeenCalledWith(
      '/api/devices/device-1/irrigation/manual/start',
      { idempotencyKey: '6aa80936-6021-4857-a4ca-bc21fd9ce2aa', durationSeconds: 30 },
    )
    expect(result).toBe(response)
  })

  it('sends a session-scoped stop request with an idempotency key', async () => {
    const response = { sessionId: 'session-1', commandStatus: 'Pending' }
    vi.mocked(apiClient.post).mockResolvedValueOnce({ data: response })

    await requestManualIrrigationStop('device-1', 'session-1', {
      idempotencyKey: '6aa80936-6021-4857-a4ca-bc21fd9ce2ab',
    })

    expect(apiClient.post).toHaveBeenCalledWith(
      '/api/devices/device-1/irrigation/manual/session-1/stop',
      { idempotencyKey: '6aa80936-6021-4857-a4ca-bc21fd9ce2ab' },
    )
  })

  it('blocks requests when controls are disabled or the device is offline', () => {
    expect(canRequestManualIrrigation(true, true)).toBe(false)
    expect(canRequestManualIrrigation(false, false)).toBe(false)
    expect(canRequestManualIrrigation(false, true)).toBe(true)
  })
})
