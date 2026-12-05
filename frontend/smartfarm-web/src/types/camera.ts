export type CameraConnectionStatus = 'Unconfigured' | 'Offline' | 'Online' | 'Unknown' | 'Disabled';

export interface CameraDto {
  id: string;
  ownerId: string;
  associatedDeviceId?: string | null;
  displayName: string;
  providerKey: string;
  providerType: string;
  isEnabled: boolean;
  connectionStatus: CameraConnectionStatus;
  lastSuccessfulContactUtc?: string | null;
  latestSnapshotAtUtc?: string | null;
}

export interface CreateCameraRequest {
  displayName: string;
  providerKey: string;
  associatedDeviceId?: string | null;
}

export interface UpdateCameraRequest extends CreateCameraRequest {
  isEnabled: boolean;
}

export interface CameraSnapshotDto {
  id: string;
  cameraId: string;
  contentType: 'image/jpeg';
  byteLength: number;
  createdAtUtc: string;
}

export interface CameraStatusDto {
  cameraId: string;
  connectionStatus: CameraConnectionStatus;
  lastSuccessfulContactUtc?: string | null;
  message?: string | null;
}

export interface CameraProviderDto {
  providerKey: string;
  displayName: string;
  providerType: string;
  supportsSnapshot: boolean;
  supportsStream: boolean;
}
