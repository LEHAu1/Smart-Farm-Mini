// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import PumpControl from './PumpControl'

const commandMock = vi.hoisted(() => ({
  send: vi.fn(),
}))

vi.mock('../../services/device-command-service', () => ({
  sendPumpCommand: commandMock.send,
  getCommandStatusName: (command: { statusName?: string; status: number }) => command.statusName ?? ({ 1: 'Pending', 2: 'Acknowledged', 3: 'Completed', 4: 'Failed' } as Record<number, string>)[command.status],
}))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
  vi.unstubAllEnvs()
})

describe('PumpControl', () => {
  it('hides pump actions by default in telemetry-only demo mode', () => {
    render(<PumpControl deviceId="device-1" deviceName="ESP32-01" isOnline={false} />)
    expect(screen.queryByRole('button', { name: 'Bật bơm' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Tắt bơm' })).toBeNull()
    expect(screen.getByRole('status').textContent).toContain('Chế độ demo chỉ xem telemetry')
    expect(commandMock.send).not.toHaveBeenCalled()
  })

  it('submits only on explicit click and labels completion as ESP32-reported', async () => {
    vi.stubEnv('VITE_CONTROL_DISABLED', 'false')
    commandMock.send.mockResolvedValueOnce({
      command: { id: 'command-1', deviceId: 'device-1', action: 'START_PUMP', status: 3, statusName: 'Completed' },
      timedOut: false,
    })
    render(<PumpControl deviceId="device-1" deviceName="ESP32-01" isOnline />)

    expect(commandMock.send).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Bật bơm' }))
    await waitFor(() => expect(commandMock.send).toHaveBeenCalledWith('device-1', 'START_PUMP'))
    expect(await screen.findByText(/ESP32 báo lệnh đã hoàn tất/)).toBeTruthy()
    expect(screen.getByText(/không có cảm biến xác nhận độc lập/)).toBeTruthy()
  })
})
