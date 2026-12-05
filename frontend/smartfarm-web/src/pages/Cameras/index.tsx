import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Camera, CircleAlert, LoaderCircle, Plus, RefreshCw, ShieldCheck, X } from 'lucide-react';
import { apiClient } from '../../services/api-client';
import { cameraService } from '../../services/camera-service';
import { useLanguage } from '../../contexts/LanguageContext';
import type { CameraDto, CameraProviderDto, CreateCameraRequest, UpdateCameraRequest } from '../../types/camera';
import type { DeviceDto } from '../../types/device';
import type { PageResult } from '../../types/common';

const PAGE_SIZE = 20;

function getErrorMessage(error: unknown, fallback: string): string {
  if (error && typeof error === 'object') {
    const candidate = error as { response?: { data?: unknown }; message?: string };
    const data = candidate.response?.data;
    if (data && typeof data === 'object') {
      const body = data as Record<string, unknown>;
      for (const key of ['error', 'message', 'title', 'detail']) {
        if (typeof body[key] === 'string' && (body[key] as string).trim()) return (body[key] as string).trim();
      }
    }
    if (typeof candidate.message === 'string') return candidate.message;
  }
  return fallback;
}

function statusLabel(status: CameraDto['connectionStatus'], language: 'vi' | 'en') {
  const labels = {
    Online: language === 'vi' ? 'Trực tuyến' : 'Online',
    Offline: language === 'vi' ? 'Ngoại tuyến' : 'Offline',
    Disabled: language === 'vi' ? 'Đã tắt' : 'Disabled',
    Unconfigured: language === 'vi' ? 'Chưa cấu hình' : 'Unconfigured',
    Unknown: language === 'vi' ? 'Chưa xác định' : 'Unknown',
  };
  return labels[status] ?? labels.Unknown;
}

function timeLabel(value: string | null | undefined, language: 'vi' | 'en') {
  if (!value) return language === 'vi' ? 'Chưa ghi nhận' : 'Not recorded';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? (language === 'vi' ? 'Chưa ghi nhận' : 'Not recorded') : date.toLocaleString(language === 'vi' ? 'vi-VN' : 'en-US');
}

export default function CamerasPage() {
  const { language } = useLanguage();
  const isVi = language === 'vi';
  const [result, setResult] = useState<PageResult<CameraDto> | null>(null);
  const [devices, setDevices] = useState<DeviceDto[]>([]);
  const [providers, setProviders] = useState<CameraProviderDto[]>([]);
  const [pageNumber, setPageNumber] = useState(1);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [retry, setRetry] = useState(0);
  const [editing, setEditing] = useState<CameraDto | null | 'new'>(null);
  const [name, setName] = useState('');
  const [providerKey, setProviderKey] = useState('');
  const [associatedDeviceId, setAssociatedDeviceId] = useState('');
  const [isEnabled, setIsEnabled] = useState(false);
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState('');
  const [disablingId, setDisablingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setLoadError(false);
    try {
      const [cameras, providerList, devicePage] = await Promise.all([
        cameraService.list(pageNumber, PAGE_SIZE),
        cameraService.providers(),
        apiClient.get<PageResult<DeviceDto>>('/api/devices', { params: { pageNumber: 1, pageSize: 100 } }).catch(() => null),
      ]);
      setResult(cameras);
      setProviders(providerList ?? []);
      setDevices(devicePage?.data?.items ?? []);
    } catch {
      setLoadError(true);
    } finally {
      setLoading(false);
    }
  }, [pageNumber]);

  useEffect(() => { void load(); }, [load, retry]);

  const openCreate = () => {
    setEditing('new'); setName(''); setProviderKey(''); setAssociatedDeviceId(''); setIsEnabled(false); setFormError('');
  };
  const openEdit = (camera: CameraDto) => {
    setEditing(camera); setName(camera.displayName); setProviderKey(camera.providerKey); setAssociatedDeviceId(camera.associatedDeviceId ?? ''); setIsEnabled(camera.isEnabled); setFormError('');
  };

  const save = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault(); setFormError('');
    if (!name.trim() || !providerKey.trim()) {
      setFormError(isVi ? 'Nhập tên camera và khóa provider đã được máy chủ cấu hình.' : 'Enter a camera name and a server-configured provider key.');
      return;
    }
    const request: CreateCameraRequest = {
      displayName: name.trim(), providerKey: providerKey.trim(), associatedDeviceId: associatedDeviceId || null,
    };
    setSaving(true);
    try {
      if (editing === 'new') { await cameraService.create(request); setPageNumber(1); }
      else if (editing) await cameraService.update(editing.id, { ...request, isEnabled } satisfies UpdateCameraRequest);
      setEditing(null); await load();
    } catch (error) {
      setFormError(getErrorMessage(error, isVi ? 'Không thể lưu camera.' : 'Could not save camera.'));
    } finally { setSaving(false); }
  };

  const disable = async (camera: CameraDto) => {
    if (!window.confirm(isVi ? `Tắt camera “${camera.displayName}”? Lịch sử ảnh sẽ được giữ lại.` : `Disable “${camera.displayName}”? Snapshot history will be retained.`)) return;
    setDisablingId(camera.id); setActionError('');
    try { await cameraService.disable(camera.id); await load(); }
    catch (error) { setActionError(getErrorMessage(error, isVi ? 'Không thể tắt camera.' : 'Could not disable camera.')); }
    finally { setDisablingId(null); }
  };

  return (
    <main className="mx-auto w-full max-w-7xl space-y-6 p-4 md:p-8" aria-labelledby="cameras-title">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="text-xs font-semibold uppercase tracking-[0.18em] text-primary">SMART FARM MINI</p>
          <h1 id="cameras-title" className="mt-2 text-2xl font-bold text-ink md:text-3xl">{isVi ? 'Giám sát camera' : 'Camera monitoring'}</h1>
          <p className="mt-2 max-w-2xl text-sm text-muted">{isVi ? 'Quản lý camera trong phạm vi tài khoản. Nguồn camera chỉ được chọn từ provider do máy chủ cấu hình.' : 'Manage cameras in your account. Camera sources can only use providers configured by the server.'}</p>
        </div>
        <button type="button" onClick={openCreate} disabled={!providers.length} className="button inline-flex items-center gap-2"><Plus size={17} />{isVi ? 'Thêm camera' : 'Add camera'}</button>
      </header>

      <div className="flex items-start gap-3 rounded-2xl border border-blue-200 bg-blue-50 p-4 text-sm text-blue-950" role="note">
        <ShieldCheck className="mt-0.5 shrink-0" size={19} />
          <p>{providers.length ? (isVi ? 'Nguồn camera chỉ lấy từ provider đã được máy chủ cho phép; không nhập URL hoặc mật khẩu camera.' : 'Camera sources come only from server-allowlisted providers; do not enter a camera URL or password.') : (isVi ? 'Tính năng camera chưa được cấu hình ở máy chủ. Không có nguồn camera khả dụng và không thể tạo camera mới.' : 'Camera monitoring is not configured on the server. No camera sources are available and new cameras cannot be created.')}</p>
      </div>

      {actionError && <p className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-800" role="alert">{actionError}</p>}
      {loading ? <div className="flex min-h-48 items-center justify-center gap-2 text-muted" role="status"><LoaderCircle className="animate-spin" size={20} />{isVi ? 'Đang tải danh sách camera…' : 'Loading cameras…'}</div>
        : loadError ? <section className="rounded-2xl border border-red-200 bg-surface p-8 text-center"><CircleAlert className="mx-auto text-red-600"/><h2 className="mt-3 font-semibold">{isVi ? 'Không tải được camera' : 'Could not load cameras'}</h2><p className="mt-1 text-sm text-muted">{isVi ? 'Kiểm tra dịch vụ camera rồi thử lại.' : 'Check the camera service and retry.'}</p><button className="button mt-4 inline-flex items-center gap-2" onClick={() => setRetry(value => value + 1)}><RefreshCw size={16}/>{isVi ? 'Thử lại' : 'Retry'}</button></section>
        : result?.items.length ? <>
          <section className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3" aria-label={isVi ? 'Danh sách camera' : 'Camera list'}>
            {result.items.map(camera => <article key={camera.id} className="overflow-hidden rounded-2xl border border-line bg-surface shadow-sm">
              <div className="grid aspect-video place-items-center bg-slate-950/5 text-muted"><div className="text-center"><Camera className="mx-auto" size={32}/><p className="mt-2 text-xs">{camera.connectionStatus === 'Online' ? (isVi ? 'Mở trang để xem camera' : 'Open camera details to view') : statusLabel(camera.connectionStatus, language)}</p></div></div>
              <div className="space-y-3 p-4">
                <div className="flex items-start justify-between gap-3"><div><h2 className="font-semibold text-ink">{camera.displayName}</h2><p className="mt-1 text-xs text-muted">{camera.providerType === 'SyntheticTest' ? (isVi ? 'Camera tổng hợp · Chỉ dữ liệu kiểm thử, không phải camera thật' : 'Synthetic camera · Test data only, not a physical camera') : camera.providerType} · {camera.associatedDeviceId ? (devices.find(d => d.id === camera.associatedDeviceId)?.name ?? (isVi ? 'Đã liên kết thiết bị' : 'Linked device')) : (isVi ? 'Chưa liên kết thiết bị' : 'No device linked')}</p></div><span className={`rounded-full px-2.5 py-1 text-xs font-medium ${camera.connectionStatus === 'Online' ? 'bg-emerald-100 text-emerald-800' : camera.isEnabled ? 'bg-amber-100 text-amber-900' : 'bg-slate-100 text-slate-700'}`}>{statusLabel(camera.connectionStatus, language)}</span></div>
                <p className="text-xs text-muted">{isVi ? 'Liên hệ thành công gần nhất:' : 'Last successful contact:'} {timeLabel(camera.lastSuccessfulContactUtc, language)}</p>
                <div className="flex flex-wrap gap-2"><Link className="glass-button-secondary inline-flex items-center rounded-xl px-3 py-2 text-sm font-semibold" to={`/cameras/${encodeURIComponent(camera.id)}`}>{isVi ? 'Chi tiết' : 'Details'}</Link><button className="glass-button-secondary rounded-xl px-3 py-2 text-sm font-semibold" type="button" onClick={() => openEdit(camera)}>{isVi ? 'Sửa' : 'Edit'}</button>{camera.isEnabled && <button type="button" className="rounded-xl border border-red-200 px-3 py-2 text-sm font-semibold text-red-700 disabled:opacity-50" disabled={disablingId === camera.id} onClick={() => void disable(camera)}>{disablingId === camera.id ? (isVi ? 'Đang tắt…' : 'Disabling…') : (isVi ? 'Tắt' : 'Disable')}</button>}</div>
              </div>
            </article>)}
          </section>
          <p className="text-xs text-muted">{isVi ? `${result.totalCount} camera` : `${result.totalCount} cameras`}</p>
        </> : <section className="rounded-2xl border border-dashed border-line bg-surface p-10 text-center"><Camera className="mx-auto text-muted" size={32}/><h2 className="mt-3 text-lg font-semibold">{providers.length ? (isVi ? 'Chưa có camera' : 'No cameras yet') : (isVi ? 'Camera chưa được cấu hình' : 'Camera is not configured')}</h2><p className="mx-auto mt-2 max-w-lg text-sm text-muted">{providers.length ? (isVi ? 'Thêm camera bằng provider đã được cấu hình an toàn phía máy chủ.' : 'Add a camera using a provider configured safely on the server.') : (isVi ? 'Quản trị viên cần bật tính năng và khai báo provider an toàn trước khi thêm camera.' : 'An administrator must enable the feature and configure a safe provider before cameras can be added.')}</p><button className="button mt-4 inline-flex items-center gap-2" disabled={!providers.length} onClick={openCreate}><Plus size={16}/>{isVi ? 'Thêm camera' : 'Add camera'}</button></section>}

      {result && result.totalPages > 1 && <div className="flex items-center justify-center gap-3"><button className="glass-button-secondary rounded-xl px-3 py-2 disabled:opacity-50" disabled={!result.hasPreviousPage} onClick={() => setPageNumber(value => Math.max(1, value - 1))} aria-label={isVi ? 'Trang trước' : 'Previous page'}>‹</button><span className="text-sm text-muted">{result.pageIndex} / {result.totalPages}</span><button className="glass-button-secondary rounded-xl px-3 py-2 disabled:opacity-50" disabled={!result.hasNextPage} onClick={() => setPageNumber(value => value + 1)} aria-label={isVi ? 'Trang sau' : 'Next page'}>›</button></div>}

      {editing && <div className="fixed inset-0 z-50 grid place-items-center bg-black/50 p-4" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget) setEditing(null); }}><section role="dialog" aria-modal="true" aria-labelledby="camera-form-title" className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-2xl bg-surface p-6 shadow-xl">
        <div className="flex items-start justify-between gap-4"><div><h2 id="camera-form-title" className="text-xl font-semibold">{editing === 'new' ? (isVi ? 'Thêm camera' : 'Add camera') : (isVi ? 'Cập nhật camera' : 'Edit camera')}</h2><p className="mt-1 text-sm text-muted">{isVi ? 'Không nhập URL hoặc thông tin đăng nhập camera.' : 'Do not enter camera URLs or credentials.'}</p></div><button type="button" aria-label={isVi ? 'Đóng' : 'Close'} onClick={() => setEditing(null)}><X size={20}/></button></div>
        <form className="mt-5 space-y-4" onSubmit={save}>
          <label className="block text-sm font-medium">{isVi ? 'Tên hiển thị' : 'Display name'}<input className="login-input mt-1 w-full" maxLength={100} required value={name} onChange={event => setName(event.target.value)} /></label>
          <label className="block text-sm font-medium">{isVi ? 'Nguồn camera được cấp phép' : 'Allowlisted camera source'}<select className="login-input mt-1 w-full" required value={providerKey} onChange={event => setProviderKey(event.target.value)}><option value="">{isVi ? 'Chọn nguồn camera' : 'Select a camera source'}</option>{providers.map(provider => <option key={provider.providerKey} value={provider.providerKey}>{provider.displayName} · {provider.providerType}</option>)}</select><span className="mt-1 block text-xs font-normal text-muted">{isVi ? 'Danh sách do máy chủ cấp; URL và thông tin đăng nhập không được gửi từ trình duyệt.' : 'Provided by the server; URLs and credentials are never submitted by the browser.'}</span></label>
          <label className="block text-sm font-medium">{isVi ? 'Liên kết thiết bị (tùy chọn)' : 'Associated device (optional)'}<select className="login-input mt-1 w-full" value={associatedDeviceId} onChange={event => setAssociatedDeviceId(event.target.value)}><option value="">{isVi ? 'Không liên kết' : 'Not linked'}</option>{devices.map(device => <option key={device.id} value={device.id}>{device.name} · {device.deviceCode}</option>)}</select></label>
          {editing !== 'new' && <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={isEnabled} onChange={event => setIsEnabled(event.target.checked)}/>{isVi ? 'Cho phép camera hoạt động khi provider được bật phía máy chủ' : 'Enable camera when its server provider is enabled'}</label>}
          {formError && <p className="rounded-lg bg-red-50 p-3 text-sm text-red-800" role="alert">{formError}</p>}
          <div className="flex justify-end gap-2"><button type="button" className="glass-button-secondary rounded-xl px-4 py-2 font-semibold" onClick={() => setEditing(null)}>{isVi ? 'Hủy' : 'Cancel'}</button><button type="submit" className="button" disabled={saving || (editing === 'new' && !providers.length) || (!providers.some(provider => provider.providerKey === providerKey) && editing !== 'new')}>{saving ? (isVi ? 'Đang lưu…' : 'Saving…') : (isVi ? 'Lưu' : 'Save')}</button></div>
        </form>
      </section></div>}
    </main>
  );
}
