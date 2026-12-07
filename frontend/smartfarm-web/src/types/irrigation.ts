export enum IrrigationMode {
  Manual = 1,
  Automatic = 2,
}

export enum IrrigationStatus {
  InProgress = 1,
  Completed = 2,
  Stopped = 3,
  Failed = 4,
  StartPending = 5,
  StopPending = 6,
}

export interface StartManualIrrigationRequest {
  idempotencyKey: string;
  durationSeconds: number;
}

export interface StopManualIrrigationRequest {
  idempotencyKey: string;
}

export interface ManualIrrigationOperationDto {
  sessionId: string;
  deviceId: string;
  commandId: string;
  commandAction: 'START_PUMP' | 'STOP_PUMP';
  commandStatus: 'Pending' | 'Acknowledged' | 'Completed' | 'Failed' | string;
  sessionStatus: string;
  requestedDurationSeconds: number;
  commandExpiresAtUtc: string;
  deviceReportedCompleted: boolean;
  physicalCompletionVerified: boolean;
  statusMessage: string;
}

export interface IrrigationRuleDto {
  id: string;
  deviceId: string;
  name: string;
  moistureThreshold: number;
  targetMoisture: number;
  minIntervalMinutes: number;
  maxDurationSeconds: number;
  isEnabled: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  lastTriggeredAtUtc?: string | null;
}

/** A persisted automatic-rule evaluation. Dry-run records never represent actuator execution. */
export interface IrrigationEvaluationDto {
  id: string;
  ruleId: string;
  deviceId: string;
  evaluatedAtUtc: string;
  decision: string;
  reasonCodes: string[];
  isDryRun: boolean;
  soilMoisture?: number | null;
  soilMoistureAtUtc?: string | null;
  waterLevel?: number | null;
  waterLevelAtUtc?: string | null;
  commandCreated: boolean;
}

export interface CreateIrrigationRuleRequest {
  deviceId: string;
  name: string;
  moistureThreshold: number;
  targetMoisture: number;
  minIntervalMinutes: number;
  maxDurationSeconds: number;
}

export interface UpdateIrrigationRuleRequest {
  name: string;
  moistureThreshold: number;
  targetMoisture: number;
  minIntervalMinutes: number;
  maxDurationSeconds: number;
}

export interface ToggleIrrigationRuleRequest {
  isEnabled?: boolean;
}

export interface IrrigationStatusDto {
  deviceId: string;
  isPumpRunning: boolean;
  currentMode: IrrigationMode;
  lastIrrigationStartedAtUtc?: string | null;
  lastIrrigationDurationSeconds?: number | null;
  lastSoilMoisture?: number | null;
}

export interface IrrigationLogDto {
  id: string;
  deviceId: string;
  mode: IrrigationMode;
  modeName: string;
  status: IrrigationStatus;
  statusName: string;
  soilMoistureBefore?: number | null;
  soilMoistureAfter?: number | null;
  waterAmountMl?: number | null;
  startedAtUtc: string;
  completedAtUtc?: string | null;
  durationSeconds?: number | null;
  note?: string | null;
}

