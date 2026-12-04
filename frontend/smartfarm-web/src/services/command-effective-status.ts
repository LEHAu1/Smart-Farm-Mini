import type { DeviceCommandDto } from '../types/command'

export type EffectiveCommandStatus =
  | 'Pending'
  | 'Expired'
  | 'Acknowledged'
  | 'Completed'
  | 'Failed'

/**
 * The persisted Pending state remains authoritative. Expiry is a display-only
 * overlay: it means the retry window elapsed, not that the command failed or
 * that it was never delivered. A lease/attempt count is not proof of publish.
 */
export function getEffectiveCommandStatus(
  command: Pick<DeviceCommandDto, 'status' | 'statusName' | 'expiresAtUtc'>,
  now: Date = new Date(),
): EffectiveCommandStatus {
  const status = command.statusName || String(command.status)
  if (status === 'Acknowledged' || status === '2') return 'Acknowledged'
  if (status === 'Completed' || status === '3') return 'Completed'
  if (status === 'Failed' || status === '4') return 'Failed'
  if (status !== 'Pending' && status !== '1') return 'Pending'

  const expiry = command.expiresAtUtc
  if (!expiry) return 'Pending'

  const expiryTime = Date.parse(expiry)
  if (!Number.isFinite(expiryTime)) return 'Pending'

  return now.getTime() >= expiryTime ? 'Expired' : 'Pending'
}
