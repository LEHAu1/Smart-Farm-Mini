export enum AlertSeverity {
  Info = 1,
  Warning = 2,
  Critical = 3,
}

export type AlertResolutionType = 'ManualAcknowledgement' | 'ConditionRecovered';

export interface AlertSummaryDto {
  total: number;
  critical: number;
  warning: number;
  info: number;
  unresolved: number;
}

export interface AlertDto {
  id: string;
  deviceId: string;
  alertCode: string;
  title: string;
  message: string;
  severity: AlertSeverity;
  severityName: string;
  isResolved: boolean;
  createdAtUtc: string;
  resolvedAtUtc?: string | null;
  resolutionType?: AlertResolutionType | null;
  conditionRecoveredAtUtc?: string | null;
}

