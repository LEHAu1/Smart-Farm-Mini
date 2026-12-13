// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CamerasPage from './index';
import CameraDetailPage from './CameraDetail';

const { apiGet, list, providers, get, getStatus, create, update, disable, captureSnapshot, uploadScreenCapture, listSnapshots, getSnapshot } = vi.hoisted(() => ({
  apiGet: vi.fn(), list: vi.fn(), providers: vi.fn(), get: vi.fn(), getStatus: vi.fn(), create: vi.fn(), update: vi.fn(), disable: vi.fn(), captureSnapshot: vi.fn(), uploadScreenCapture: vi.fn(), listSnapshots: vi.fn(), getSnapshot: vi.fn(),
}));

vi.mock('../../services/api-client', () => ({ apiClient: { get: apiGet } }));
vi.mock('../../services/camera-service', () => ({ cameraService: { list, providers, get, getStatus, create, update, disable, captureSnapshot, uploadScreenCapture, listSnapshots, getSnapshot } }));
vi.mock('../../contexts/LanguageContext', () => ({ useLanguage: () => ({ language: 'vi', t: (_key: string, fallback: string) => fallback }) }));

const page = (items: unknown[] = [], totalCount = items.length) => ({ items, totalCount, pageIndex: 1, pageSize: 20, totalPages: Math.ceil(totalCount / 20), hasPreviousPage: false, hasNextPage: totalCount > 20 });
const provider = { providerKey: 'garden-cam', displayName: 'Camera vườn', providerType: 'Esp32Cam', supportsSnapshot: true, supportsStream: true };
const camera = { id: 'cam-1', ownerId: 'owner-1', associatedDeviceId: null, displayName: 'Camera nhà kính', providerKey: 'garden-cam', providerType: 'Esp32Cam', isEnabled: true, connectionStatus: 'Online', lastSuccessfulContactUtc: '2026-12-05T10:00:00Z' } as const;

function renderList() { return render(<MemoryRouter initialEntries={['/cameras']}><Routes><Route path="/cameras" element={<CamerasPage/>}/><Route path="/cameras/:cameraId" element={<CameraDetailPage/>}/></Routes></MemoryRouter>); }
function renderDetail() { return render(<MemoryRouter initialEntries={['/cameras/cam-1']}><Routes><Route path="/cameras/:cameraId" element={<CameraDetailPage/>}/></Routes></MemoryRouter>); }

beforeEach(() => {
  vi.clearAllMocks();
  apiGet.mockRejectedValue(new Error('devices unavailable'));
  list.mockResolvedValue(page()); providers.mockResolvedValue([]); get.mockResolvedValue(camera); getStatus.mockResolvedValue({ cameraId: 'cam-1', connectionStatus: 'Online' });
  listSnapshots.mockResolvedValue(page()); create.mockResolvedValue(camera); update.mockResolvedValue(camera); disable.mockResolvedValue(undefined); captureSnapshot.mockResolvedValue({ id: 'snap-1', cameraId: 'cam-1', contentType: 'image/jpeg', byteLength: 20, createdAtUtc: '2026-12-05T10:00:00Z' });
});
afterEach(() => cleanup());

describe('camera list and configuration', () => {
  it('shows an explicit unconfigured state and disables camera creation when no provider is allowlisted', async () => {
    renderList();
    expect(await screen.findByText('Camera chưa được cấu hình')).toBeTruthy();
    expect(screen.getAllByRole('button', { name: 'Thêm camera' })[0]).toHaveProperty('disabled', true);
    expect(screen.getByText(/Không có nguồn camera khả dụng/)).toBeTruthy();
  });

  it('renders online status from the API without fabricating an image', async () => {
    list.mockResolvedValue(page([camera])); providers.mockResolvedValue([provider]);
    renderList();
    expect(await screen.findByText('Camera nhà kính')).toBeTruthy();
    expect(screen.getByText('Trực tuyến')).toBeTruthy();
    expect(screen.getByText('Mở trang để xem camera')).toBeTruthy();
    expect(document.querySelector('img')).toBeNull();
  });

  it('clearly labels the synthetic test provider as non-physical', async () => {
    list.mockResolvedValue(page([{ ...camera, providerType: 'SyntheticTest' }]));
    renderList();
    expect(await screen.findByText(/Camera tổng hợp · Chỉ dữ liệu kiểm thử, không phải camera thật/)).toBeTruthy();
  });

  it('creates a camera only with a server-provided provider key and no upstream URL field', async () => {
    providers.mockResolvedValue([provider]);
    renderList();
    await screen.findByText('Chưa có camera');
    fireEvent.click(screen.getAllByRole('button', { name: 'Thêm camera' })[0]);
    expect(screen.queryByRole('textbox', { name: /URL|password|mật khẩu/i })).toBeNull();
    fireEvent.change(screen.getByLabelText('Tên hiển thị'), { target: { value: 'Camera test' } });
    fireEvent.change(screen.getByRole('combobox', { name: /Nguồn camera được cấp phép/ }), { target: { value: provider.providerKey } });
    fireEvent.click(screen.getByRole('button', { name: 'Lưu' }));
    await waitFor(() => expect(create).toHaveBeenCalledWith({ displayName: 'Camera test', providerKey: 'garden-cam', associatedDeviceId: null }));
  });

  it('shows an API error and supports retry', async () => {
    list.mockRejectedValueOnce(new Error('offline')).mockResolvedValueOnce(page());
    renderList();
    expect(await screen.findByText('Không tải được camera')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
    expect(await screen.findByText('Camera chưa được cấu hình')).toBeTruthy();
  });
});

describe('camera detail and snapshots', () => {
  it('does not offer live view or capture while offline', async () => {
    getStatus.mockResolvedValue({ cameraId: 'cam-1', connectionStatus: 'Offline' });
    renderDetail();
    expect(await screen.findByText('Camera nhà kính')).toBeTruthy();
    expect(screen.getByText('Không có luồng trực tiếp')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Chụp ảnh' })).toHaveProperty('disabled', true);
  });

  it('keeps the server camera status offline while switching to the separate screen-share demo source', async () => {
    getStatus.mockResolvedValue({ cameraId: 'cam-1', connectionStatus: 'Offline' });
    renderDetail();
    expect(await screen.findByText('Camera nhà kính')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình (demo)' }));
    expect(screen.getByText('Ngoại tuyến')).toBeTruthy();
    expect(screen.getByText('Nguồn chia sẻ màn hình — Chế độ demo')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Camera ESP32-CAM' }).getAttribute('aria-pressed')).toBe('false');
  });

  it('blocks screen capture selection when the camera record is disabled and explains why', async () => {
    get.mockResolvedValue({ ...camera, isEnabled: false });
    getStatus.mockResolvedValue({ cameraId: 'cam-1', connectionStatus: 'Disabled' });
    renderDetail();
    expect(await screen.findByText('Camera nhà kính')).toBeTruthy();
    const demoSource = screen.getByRole('button', { name: 'Chia sẻ màn hình (demo)' });
    expect(demoSource).toHaveProperty('disabled', true);
    expect(screen.getByRole('note').textContent).toContain('Bản ghi camera đang tắt');
    expect(screen.queryByRole('region', { name: 'Chụp màn hình demo' })).toBeNull();
  });

  it('labels synthetic detail images as test data only', async () => {
    get.mockResolvedValue({ ...camera, providerType: 'SyntheticTest' });
    getStatus.mockResolvedValue({ cameraId: 'cam-1', connectionStatus: 'Offline' });
    renderDetail();
    expect(await screen.findByText(/Ảnh và luồng tổng hợp chỉ dùng kiểm thử/)).toBeTruthy();
    expect(screen.getByText('Nguồn camera tổng hợp · KIỂM THỬ')).toBeTruthy();
    expect(screen.getByText(/Nguồn kiểm thử có thể phát ảnh tổng hợp/)).toBeTruthy();
    expect(screen.getByRole('region', { name: 'Xem trực tiếp camera' })).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Chụp ảnh' })).toHaveProperty('disabled', false);
  });

  it('captures on explicit request and retrieves snapshot bytes only when preview is opened', async () => {
    const snapshot = { id: 'snap-1', cameraId: 'cam-1', contentType: 'image/jpeg' as const, byteLength: 42, createdAtUtc: '2026-12-05T10:00:00Z' };
    listSnapshots.mockResolvedValue(page([snapshot]));
    const originalCreate = URL.createObjectURL;
    const originalRevoke = URL.revokeObjectURL;
    URL.createObjectURL = vi.fn(() => 'blob:test-snapshot');
    URL.revokeObjectURL = vi.fn();
    getSnapshot.mockResolvedValue(new Blob(['jpeg'], { type: 'image/jpeg' }));
    try {
      renderDetail();
      expect(await screen.findByText(/42 B · JPEG/)).toBeTruthy();
      fireEvent.click(screen.getByRole('button', { name: 'Chụp ảnh' }));
      await waitFor(() => expect(captureSnapshot).toHaveBeenCalledWith('cam-1'));
      fireEvent.click(screen.getByRole('button', { name: 'Xem ảnh' }));
      expect(await screen.findByRole('dialog', { name: 'Xem ảnh chụp' })).toBeTruthy();
      expect(getSnapshot).toHaveBeenCalledWith('cam-1', 'snap-1');
      fireEvent.click(screen.getByRole('button', { name: 'Đóng ảnh' }));
      expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:test-snapshot');
    } finally { URL.createObjectURL = originalCreate; URL.revokeObjectURL = originalRevoke; }
  });
});
