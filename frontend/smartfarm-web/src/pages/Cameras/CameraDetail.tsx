import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ArrowLeft, Camera, CircleAlert, ImagePlus, LoaderCircle, RefreshCw, X } from 'lucide-react';
import { cameraService } from '../../services/camera-service';
import { useLanguage } from '../../contexts/LanguageContext';
import MjpegLiveView from '../../components/camera/MjpegLiveView';
import ScreenCaptureDemo from '../../components/camera/ScreenCaptureDemo';
import type { CameraDto, CameraSnapshotDto, CameraStatusDto } from '../../types/camera';
import type { PageResult } from '../../types/common';

function dateLabel(value: string | null | undefined, language: 'vi' | 'en') {
  if (!value) return language === 'vi' ? 'Chưa ghi nhận' : 'Not recorded';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? (language === 'vi' ? 'Chưa ghi nhận' : 'Not recorded') : date.toLocaleString(language === 'vi' ? 'vi-VN' : 'en-US');
}

function errorText(error: unknown, fallback: string) {
  if (error && typeof error === 'object') {
    const response = (error as { response?: { data?: unknown }; message?: string }).response?.data;
    if (response && typeof response === 'object') {
      const data = response as Record<string, unknown>;
      for (const field of ['message', 'error', 'detail', 'title']) if (typeof data[field] === 'string') return data[field] as string;
    }
    const message = (error as { message?: string }).message;
    if (message) return message;
  }
  return fallback;
}

function sizeLabel(bytes: number, language: 'vi' | 'en') {
  if (bytes < 1024) return `${bytes} ${language === 'vi' ? 'B' : 'B'}`;
  return `${(bytes / 1024).toFixed(1)} KB`;
}

export default function CameraDetailPage() {
  const { cameraId = '' } = useParams();
  const { language } = useLanguage();
  const isVi = language === 'vi';
  const [camera, setCamera] = useState<CameraDto | null>(null);
  const [status, setStatus] = useState<CameraStatusDto | null>(null);
  const [snapshots, setSnapshots] = useState<PageResult<CameraSnapshotDto> | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [retry, setRetry] = useState(0);
  const [capturing, setCapturing] = useState(false);
  const [captureError, setCaptureError] = useState('');
  const [snapshotPage, setSnapshotPage] = useState(1);
  const [preview, setPreview] = useState<{ id: string; url: string } | null>(null);
  const [previewError, setPreviewError] = useState('');
  const [displaySource, setDisplaySource] = useState<'camera' | 'screen-demo'>('camera');
  const currentObjectUrl = useRef<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true); setLoadError('');
    try {
      const [cameraDto, cameraStatus, snapshotPageResult] = await Promise.all([
        cameraService.get(cameraId),
        cameraService.getStatus(cameraId).catch(() => null),
        cameraService.listSnapshots(cameraId, snapshotPage, 12),
      ]);
      setCamera(cameraDto); setStatus(cameraStatus); setSnapshots(snapshotPageResult);
    } catch (error) {
      setLoadError(errorText(error, isVi ? 'Không thể tải thông tin camera.' : 'Could not load camera details.'));
    } finally { setLoading(false); }
  }, [cameraId, isVi, snapshotPage]);

  useEffect(() => { void load(); }, [load, retry]);
  useEffect(() => () => { if (currentObjectUrl.current) URL.revokeObjectURL(currentObjectUrl.current); }, []);

  const capture = async () => {
    setCapturing(true); setCaptureError('');
    try { await cameraService.captureSnapshot(cameraId); setSnapshotPage(1); if (snapshotPage === 1) await load(); }
    catch (error) { setCaptureError(errorText(error, isVi ? 'Không thể chụp ảnh.' : 'Could not capture a snapshot.')); }
    finally { setCapturing(false); }
  };

  const openSnapshot = async (snapshot: CameraSnapshotDto) => {
    setPreviewError('');
    try {
      const blob = await cameraService.getSnapshot(cameraId, snapshot.id);
      if (blob.type && blob.type !== 'image/jpeg') throw new Error(isVi ? 'Định dạng ảnh không được hỗ trợ.' : 'Unsupported image format.');
      if (currentObjectUrl.current) URL.revokeObjectURL(currentObjectUrl.current);
      const url = URL.createObjectURL(blob);
      currentObjectUrl.current = url; setPreview({ id: snapshot.id, url });
    } catch (error) { setPreviewError(errorText(error, isVi ? 'Không thể tải ảnh.' : 'Could not load image.')); }
  };
  const closePreview = () => { if (currentObjectUrl.current) URL.revokeObjectURL(currentObjectUrl.current); currentObjectUrl.current = null; setPreview(null); };

  if (loading) return <main className="grid min-h-64 place-items-center text-muted" role="status"><LoaderCircle className="animate-spin" size={22}/><span className="sr-only">{isVi ? 'Đang tải camera…' : 'Loading camera…'}</span></main>;
  if (loadError || !camera) return <main className="mx-auto max-w-3xl p-6"><Link to="/cameras" className="button inline-flex items-center gap-2"><ArrowLeft size={16}/>{isVi ? 'Danh sách camera' : 'Camera list'}</Link><section className="mt-5 rounded-2xl border border-red-200 bg-surface p-8 text-center"><CircleAlert className="mx-auto text-red-600"/><p className="mt-3 text-red-800" role="alert">{loadError || (isVi ? 'Không tìm thấy camera.' : 'Camera not found.')}</p><button className="button mt-4 inline-flex items-center gap-2" onClick={() => setRetry(x => x + 1)}><RefreshCw size={16}/>{isVi ? 'Thử lại' : 'Retry'}</button></section></main>;

  const currentStatus = status?.connectionStatus ?? camera.connectionStatus;
  const isSyntheticTestProvider = camera.providerType === 'SyntheticTest';
  const canView = camera.isEnabled && (currentStatus === 'Online' || isSyntheticTestProvider);
  const statusLabels: Record<string, string> = isVi
    ? { Online: 'Trực tuyến', Offline: 'Ngoại tuyến', Disabled: 'Đã tắt', Unconfigured: 'Chưa cấu hình', Unknown: 'Chưa xác định' }
    : { Online: 'Online', Offline: 'Offline', Disabled: 'Disabled', Unconfigured: 'Unconfigured', Unknown: 'Unknown' };

  return <main className="mx-auto w-full max-w-7xl space-y-5 p-4 md:p-8">
    <Link to="/cameras" className="inline-flex items-center gap-2 text-sm font-medium text-muted hover:text-ink"><ArrowLeft size={16}/>{isVi ? 'Tất cả camera' : 'All cameras'}</Link>
    <header className="flex flex-wrap items-start justify-between gap-4"><div><p className="text-xs font-semibold uppercase tracking-[0.18em] text-primary">{camera.providerType === 'SyntheticTest' ? (isVi ? 'Nguồn camera tổng hợp · KIỂM THỬ' : 'Synthetic camera provider · TEST ONLY') : camera.providerType}</p><h1 className="mt-1 text-2xl font-bold text-ink">{camera.displayName}</h1>{camera.providerType === 'SyntheticTest' && <p className="mt-1 text-sm font-semibold text-amber-800" role="note">{isVi ? 'Ảnh và luồng tổng hợp chỉ dùng kiểm thử; đây không phải camera vật lý.' : 'Synthetic images and streams are for testing only; this is not a physical camera.'}</p>}<div className="mt-2 flex flex-wrap items-center gap-2"><span className={`rounded-full px-3 py-1 text-xs font-semibold ${currentStatus === 'Online' ? 'bg-emerald-100 text-emerald-800' : 'bg-amber-100 text-amber-900'}`}>{statusLabels[currentStatus] ?? statusLabels.Unknown}</span><span className="text-sm text-muted">{isVi ? 'Liên hệ thành công gần nhất:' : 'Last successful contact:'} {dateLabel(status?.lastSuccessfulContactUtc ?? camera.lastSuccessfulContactUtc, language)}</span></div></div><button type="button" className="button inline-flex items-center gap-2" disabled={!canView || capturing} onClick={() => void capture()}><ImagePlus size={17}/>{capturing ? (isVi ? 'Đang chụp…' : 'Capturing…') : (isVi ? 'Chụp ảnh' : 'Capture snapshot')}</button></header>
    {!camera.isEnabled && <p className="rounded-xl border border-slate-200 bg-slate-50 p-3 text-sm text-slate-800" role="status">{isVi ? 'Camera đang tắt. Bật camera chỉ có hiệu lực khi provider đã được máy chủ cấu hình.' : 'This camera is disabled. Enabling it only works when its provider is configured by the server.'}</p>}
    {camera.isEnabled && isSyntheticTestProvider && currentStatus !== 'Online' && <p className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900" role="status">{isVi ? 'Nguồn kiểm thử có thể phát ảnh tổng hợp; trạng thái camera vật lý vẫn không trực tuyến.' : 'The test provider can serve synthetic media; physical camera status remains offline.'}</p>}
    {camera.isEnabled && currentStatus === 'Unconfigured' && <p className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900" role="status">{isVi ? 'Nguồn camera chưa được cấu hình trong máy chủ.' : 'The camera source is not configured on the server.'}</p>}
    {captureError && <p role="alert" className="rounded-xl bg-red-50 p-3 text-sm text-red-800">{captureError}</p>}
    <div className="space-y-3">
      <div className="flex flex-wrap items-center gap-2" role="group" aria-label={isVi ? 'Chọn nguồn hình ảnh' : 'Select image source'}>
        <button type="button" aria-pressed={displaySource === 'camera'} className={displaySource === 'camera' ? 'button' : 'glass-button-secondary rounded-xl px-3 py-2 text-sm font-semibold'} onClick={() => setDisplaySource('camera')}>{camera.providerType === 'SyntheticTest' ? (isVi ? 'Nguồn camera kiểm thử' : 'Synthetic test camera') : (isVi ? 'Camera ESP32-CAM' : 'ESP32-CAM')}</button>
        <button type="button" aria-pressed={displaySource === 'screen-demo'} disabled={!camera.isEnabled} title={!camera.isEnabled ? (isVi ? 'Bật bản ghi camera để tải ảnh demo lên.' : 'Enable the camera record to upload demo captures.') : undefined} className={displaySource === 'screen-demo' ? 'button' : 'glass-button-secondary rounded-xl px-3 py-2 text-sm font-semibold'} onClick={() => setDisplaySource('screen-demo')}>{isVi ? 'Chia sẻ màn hình (demo)' : 'Screen share (demo)'}</button>
      </div>
      {!camera.isEnabled && <p className="text-sm text-amber-900" role="note">{isVi ? 'Bản ghi camera đang tắt. Không thể tải ảnh demo lên cho đến khi bản ghi được bật.' : 'This camera record is disabled. Demo captures cannot be uploaded until it is enabled.'}</p>}
      {displaySource === 'screen-demo' ? <ScreenCaptureDemo key={cameraId} cameraId={cameraId} language={language} onUploaded={() => { setSnapshotPage(1); setRetry(x => x + 1); }}/> : canView ? <MjpegLiveView key={cameraId} cameraId={cameraId} language={language}/> : <section className="grid min-h-56 place-items-center rounded-2xl border border-line bg-slate-950/5 p-6 text-center"><div><Camera className="mx-auto text-muted" size={32}/><p className="mt-3 font-medium text-ink">{isVi ? 'Không có luồng trực tiếp' : 'Live view unavailable'}</p><p className="mt-1 max-w-md text-sm text-muted">{isVi ? 'Chỉ mở luồng khi camera đang bật và trạng thái trực tuyến được xác nhận từ máy chủ.' : 'The stream is available only when the server reports the camera as enabled and online.'}</p></div></section>}
    </div>

    <section className="space-y-3"><div className="flex items-center justify-between gap-3"><div><h2 className="text-lg font-semibold">{isVi ? 'Ảnh chụp' : 'Snapshots'}</h2><p className="text-sm text-muted">{isVi ? 'Ảnh chỉ tải khi bạn mở bản xem trước.' : 'Images are fetched only when you open a preview.'}</p></div><button type="button" className="button button-secondary inline-flex items-center gap-2" onClick={() => setRetry(x => x + 1)}><RefreshCw size={15}/>{isVi ? 'Làm mới' : 'Refresh'}</button></div>
      {snapshots?.items.length ? <><div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">{snapshots.items.map(item => <article key={item.id} className="flex items-center justify-between gap-3 rounded-xl border border-line bg-surface p-4"><div><p className="font-medium">{dateLabel(item.createdAtUtc, language)}</p><p className="mt-1 text-xs text-muted">{sizeLabel(item.byteLength, language)} · JPEG</p>{item.captureSource === 'SCREEN_CAPTURE' && <p className="mt-1 text-xs font-semibold text-amber-800">{isVi ? 'Ảnh demo từ chia sẻ màn hình' : 'Demo screen-share image'}</p>}</div><button type="button" className="glass-button-secondary rounded-xl px-3 py-2 text-sm font-semibold" onClick={() => void openSnapshot(item)}>{isVi ? 'Xem ảnh' : 'Preview'}</button></article>)}</div><div className="flex items-center justify-center gap-4"><button className="glass-button-secondary rounded-xl px-3 py-2 disabled:opacity-50" disabled={!snapshots.hasPreviousPage} onClick={() => setSnapshotPage(x => Math.max(1, x - 1))} aria-label={isVi ? 'Ảnh trước' : 'Previous snapshots'}>‹</button><span className="text-sm text-muted">{snapshots.pageIndex} / {snapshots.totalPages}</span><button className="glass-button-secondary rounded-xl px-3 py-2 disabled:opacity-50" disabled={!snapshots.hasNextPage} onClick={() => setSnapshotPage(x => x + 1)} aria-label={isVi ? 'Ảnh tiếp theo' : 'Next snapshots'}>›</button></div></> : <p className="rounded-xl border border-dashed border-line p-6 text-center text-sm text-muted">{isVi ? 'Chưa có ảnh chụp.' : 'No snapshots yet.'}</p>}
      {previewError && <p role="alert" className="text-sm text-red-800">{previewError}</p>}
    </section>
    {preview && <div className="fixed inset-0 z-50 grid place-items-center bg-black/80 p-4" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget) closePreview(); }}><section role="dialog" aria-modal="true" aria-label={isVi ? 'Xem ảnh chụp' : 'Snapshot preview'} className="relative max-h-[90vh] max-w-5xl rounded-xl bg-surface p-3"><button className="absolute right-4 top-4 rounded-lg bg-black/70 p-2 text-white" onClick={closePreview} aria-label={isVi ? 'Đóng ảnh' : 'Close preview'}><X size={18}/></button><img src={preview.url} alt={isVi ? 'Ảnh chụp camera' : 'Camera snapshot'} className="max-h-[84vh] max-w-full object-contain"/></section></div>}
  </main>;
}
