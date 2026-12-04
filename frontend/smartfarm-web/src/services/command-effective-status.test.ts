import { describe, expect, it } from 'vitest'
import { getEffectiveCommandStatus } from './command-effective-status'
import { CommandStatus, type DeviceCommandDto } from '../types/command'

const now = new Date('2026-12-04T12:00:00.000Z')

function command(overrides: Partial<DeviceCommandDto> = {}): DeviceCommandDto {
  return {
    id: 'cmd-1',
    deviceId: 'device-1',
    commandCode: 'CMD-1',
    action: 'START_PUMP',
    status: CommandStatus.Pending,
    statusName: 'Pending',
    createdAtUtc: '2026-12-04T11:00:00.000Z',
    expiresAtUtc: '2026-12-04T12:00:01.000Z',
    ...overrides,
  }
}

describe('getEffectiveCommandStatus', () => {
  it('keeps pending commands waiting before expiry', () => {
    expect(getEffectiveCommandStatus(command(), now)).toBe('Pending')
  })

  it('marks pending commands expired at the exact UTC expiry boundary', () => {
    expect(getEffectiveCommandStatus(command({ expiresAtUtc: now.toISOString() }), now)).toBe('Expired')
  })

  it('marks pending commands expired after expiry regardless of local timezone', () => {
    expect(getEffectiveCommandStatus(command({ expiresAtUtc: '2026-12-04T11:59:59+00:00' }), now)).toBe('Expired')
  })

  it('does not infer dispatch from attempt count or a missing expiry', () => {
    expect(getEffectiveCommandStatus(command({ expiresAtUtc: null, dispatchAttemptCount: 5 }), now)).toBe('Pending')
  })

  it('does not infer dispatch or expiry from an invalid expiry', () => {
    expect(getEffectiveCommandStatus(command({ expiresAtUtc: 'not-a-date', dispatchAttemptCount: 3 }), now)).toBe('Pending')
  })

  it.each([
    ['Acknowledged', 2, 'Acknowledged'],
    ['Completed', 3, 'Completed'],
    ['Failed', 4, 'Failed'],
  ] as const)('preserves terminal/ack state %s even after expiry', (statusName, status, expected) => {
    expect(getEffectiveCommandStatus(command({ statusName, status, expiresAtUtc: '2026-12-04T11:00:00Z' }), now)).toBe(expected)
  })
})
