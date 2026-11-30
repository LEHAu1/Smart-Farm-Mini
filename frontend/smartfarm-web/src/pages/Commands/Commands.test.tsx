// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import CommandsPage from './index'

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }))

vi.mock('../../contexts/LanguageContext', () => ({
  useLanguage: () => ({ language: 'vi', t: (_key: string, fallback: string) => fallback }),
}))
vi.mock('../../hooks/useSensorHub', () => ({
  useSensorHub: () => ({ onCommandStatus: () => () => undefined }),
}))
vi.mock('../../services/api-client', () => ({ apiClient: api }))

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
  vi.unstubAllEnvs()
})

describe('CommandsPage telemetry-only mode', () => {
  it('keeps command history readable while removing every command creation entry point', async () => {
    api.get.mockResolvedValue({ data: { items: [] } })
    render(<CommandsPage />)

    expect((await screen.findByRole('status')).textContent).toContain('Chế độ demo chỉ xem')
    await waitFor(() => expect(api.get).toHaveBeenCalledTimes(2))
    expect(screen.queryByRole('button', { name: /Gửi lệnh trực tiếp/ })).toBeNull()
    expect(screen.queryByRole('button', { name: /Gửi lệnh/ })).toBeNull()
    expect(screen.getByText('Giám sát lệnh chấp hành')).toBeTruthy()
    expect(api.post).not.toHaveBeenCalled()
  })

  it('preserves the dispatch UI only when an operator explicitly enables controls', async () => {
    vi.stubEnv('VITE_CONTROL_DISABLED', 'false')
    api.get.mockResolvedValue({ data: { items: [] } })
    render(<CommandsPage />)

    expect(await screen.findByRole('button', { name: /Gửi lệnh trực tiếp/ })).toBeTruthy()
    expect(screen.queryByText(/Chế độ demo chỉ xem/)).toBeNull()
  })
})
