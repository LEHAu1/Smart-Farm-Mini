import { useEffect, useState } from 'react';
import { Camera, ChevronRight } from 'lucide-react';
import { Link } from 'react-router-dom';
import { cameraService } from '../../services/camera-service';
import { useLanguage } from '../../contexts/LanguageContext';
import type { CameraDto } from '../../types/camera';

export default function CameraDashboardCard() {
  const { language } = useLanguage();
  const [camera, setCamera] = useState<CameraDto | null>(null);
  const [hasCamera, setHasCamera] = useState(false);
  const [unavailable, setUnavailable] = useState(false);

  useEffect(() => {
    let active = true;
    cameraService.list(1, 1).then(page => {
      if (!active) return;
      setCamera(page.items[0] ?? null);
      setHasCamera(page.totalCount > 0);
    }).catch(() => { if (active) setUnavailable(true); });
    return () => { active = false; };
  }, []);

  const isVi = language === 'vi';
  const status = camera?.connectionStatus;
  const statusLabel = !camera ? (unavailable ? (isVi ? 'Không thể kiểm tra' : 'Unavailable') : (isVi ? 'Chưa có camera' : 'No camera'))
    : status === 'Online' ? (isVi ? 'Trực tuyến' : 'Online')
      : status === 'Unconfigured' ? (isVi ? 'Chưa cấu hình' : 'Unconfigured')
        : !camera.isEnabled ? (isVi ? 'Đã tắt' : 'Disabled')
          : (isVi ? 'Ngoại tuyến' : 'Offline');

  return <section className="rounded-2xl border border-line bg-surface p-5" aria-labelledby="dashboard-camera-title">
    <div className="flex items-start justify-between gap-3"><div><div className="flex items-center gap-2 text-primary"><Camera size={18}/><span className="text-xs font-semibold uppercase tracking-wider">{isVi ? 'Giám sát' : 'Monitoring'}</span></div><h2 id="dashboard-camera-title" className="mt-2 text-lg font-semibold text-ink">{isVi ? 'Camera' : 'Cameras'}</h2></div><span className={`rounded-full px-2.5 py-1 text-xs ${status === 'Online' ? 'bg-emerald-100 text-emerald-800' : 'bg-slate-100 text-slate-700'}`}>{statusLabel}</span></div>
    <div className="mt-4 grid min-h-28 place-items-center rounded-xl bg-slate-950/5 text-muted"><div className="text-center"><Camera className="mx-auto" size={28}/><p className="mt-2 text-xs">{camera?.isEnabled && status === 'Online' ? (isVi ? 'Mở camera để xem luồng trực tiếp' : 'Open camera for live view') : (isVi ? 'Không có hình ảnh trực tiếp' : 'No live image available')}</p></div></div>
    {camera && <p className="mt-3 truncate text-sm font-medium text-ink">{camera.displayName}</p>}
    <p className="mt-1 text-xs text-muted">{hasCamera ? (isVi ? 'Trạng thái lấy từ API camera.' : 'Status reported by camera API.') : (isVi ? 'Chỉ hiển thị camera đã đăng ký.' : 'Only registered cameras are shown.')}</p>
    <Link to={camera ? `/cameras/${encodeURIComponent(camera.id)}` : '/cameras'} className="mt-4 inline-flex items-center gap-1 text-sm font-semibold text-primary hover:underline">{isVi ? 'Quản lý camera' : 'Manage cameras'}<ChevronRight size={16}/></Link>
  </section>;
}
