import { apiClient } from './api-client';
import type { PageResult } from '../types/common';
import type {
  CameraDto,
  CameraSnapshotDto,
  CameraStatusDto,
  CameraProviderDto,
  CreateCameraRequest,
  UpdateCameraRequest,
} from '../types/camera';

export const cameraService = {
  async providers() {
    const response = await apiClient.get<CameraProviderDto[]>('/api/cameras/providers');
    return response.data;
  },
  async list(pageNumber = 1, pageSize = 20) {
    const response = await apiClient.get<PageResult<CameraDto>>('/api/cameras', {
      params: { pageNumber, pageSize },
    });
    return response.data;
  },

  async get(id: string) {
    const response = await apiClient.get<CameraDto>(`/api/cameras/${encodeURIComponent(id)}`);
    return response.data;
  },

  async getStatus(id: string) {
    const response = await apiClient.get<CameraStatusDto>(`/api/cameras/${encodeURIComponent(id)}/status`);
    return response.data;
  },

  async create(request: CreateCameraRequest) {
    const response = await apiClient.post<CameraDto>('/api/cameras', request);
    return response.data;
  },

  async update(id: string, request: UpdateCameraRequest) {
    const response = await apiClient.put<CameraDto>(`/api/cameras/${encodeURIComponent(id)}`, request);
    return response.data;
  },

  async disable(id: string) {
    await apiClient.delete(`/api/cameras/${encodeURIComponent(id)}`);
  },

  async captureSnapshot(id: string) {
    const response = await apiClient.post<CameraSnapshotDto>(`/api/cameras/${encodeURIComponent(id)}/snapshots`);
    return response.data;
  },

  async uploadScreenCapture(id: string, image: Blob) {
    const form = new FormData();
    form.append('image', image, 'screen-capture.jpg');
    const response = await apiClient.post<CameraSnapshotDto>(
      `/api/cameras/${encodeURIComponent(id)}/snapshots/upload`,
      form,
      { headers: { 'Content-Type': 'multipart/form-data' } },
    );
    return response.data;
  },

  async listSnapshots(id: string, pageNumber = 1, pageSize = 20) {
    const response = await apiClient.get<PageResult<CameraSnapshotDto>>(
      `/api/cameras/${encodeURIComponent(id)}/snapshots`,
      { params: { pageNumber, pageSize } },
    );
    return response.data;
  },

  async getSnapshot(id: string, snapshotId: string) {
    const response = await apiClient.get<Blob>(
      `/api/cameras/${encodeURIComponent(id)}/snapshots/${encodeURIComponent(snapshotId)}`,
      { responseType: 'blob' },
    );
    return response.data;
  },
};
