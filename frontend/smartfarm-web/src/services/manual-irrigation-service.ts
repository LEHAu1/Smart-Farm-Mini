import { apiClient } from './api-client'
import type {
  ManualIrrigationOperationDto,
  StartManualIrrigationRequest,
  StopManualIrrigationRequest,
} from '../types/irrigation'

export function canRequestManualIrrigation(controlsDisabled: boolean, deviceOnline: boolean): boolean {
  return !controlsDisabled && deviceOnline
}

export async function requestManualIrrigationStart(
  deviceId: string,
  request: StartManualIrrigationRequest,
): Promise<ManualIrrigationOperationDto> {
  const { data } = await apiClient.post<ManualIrrigationOperationDto>(
    `/api/devices/${deviceId}/irrigation/manual/start`,
    request,
  )
  return data
}

export async function requestManualIrrigationStop(
  deviceId: string,
  sessionId: string,
  request: StopManualIrrigationRequest,
): Promise<ManualIrrigationOperationDto> {
  const { data } = await apiClient.post<ManualIrrigationOperationDto>(
    `/api/devices/${deviceId}/irrigation/manual/${sessionId}/stop`,
    request,
  )
  return data
}

export function createIrrigationIdempotencyKey(): string {
  return globalThis.crypto.randomUUID()
}
