import { useEffect, useState } from 'react';
import { useParams, Link } from 'react-router-dom';
import { useLanguage } from '../../contexts/LanguageContext';
import { useSensorHub } from '../../hooks/useSensorHub';
import { apiClient } from '../../services/api-client';
import type { DeviceDto } from '../../types/device';
import type { SensorTelemetryDto } from '../../types/sensor';
import { Badge } from '../../components/common/Badge';
import { AiLoader } from '../../components/common/AiLoader';
import {
  Sprout,
  Droplets,
  Thermometer,
  Wind,
  Waves,
  Cpu,
  Activity,
  ArrowLeft,
  Radio,
  Play,
} from 'lucide-react';

export default function DeviceDetailPage() {
  const { deviceId } = useParams<{ deviceId: string }>();
  const { language } = useLanguage();
  const { onTelemetry, onDeviceStatus } = useSensorHub();

  const [device, setDevice] = useState<DeviceDto | null>(null);
  const [telemetry, setTelemetry] = useState<SensorTelemetryDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [isFlashing, setIsFlashing] = useState(false);

  // Fetch device & telemetry
  useEffect(() => {
    let isMounted = true;
    async function fetchDeviceData() {
      if (!deviceId) return;
      try {
        setLoading(true);
        const [devRes, telemRes] = await Promise.all([
          apiClient.get<DeviceDto>(`/api/Devices/${deviceId}`),
          apiClient.get<SensorTelemetryDto>(`/api/devices/${deviceId}/sensors/latest`).catch(() => null),
        ]);

        if (isMounted) {
          if (devRes?.data) setDevice(devRes.data);
          if (telemRes?.data) setTelemetry(telemRes.data);
        }
      } catch (err) {
        console.error('Error fetching device detail:', err);
      } finally {
        if (isMounted) setLoading(false);
      }
    }

    fetchDeviceData();
    return () => {
      isMounted = false;
    };
  }, [deviceId]);

  // Real-time updates via SignalR
  useEffect(() => {
    if (!deviceId) return;

    const unsubTelemetry = onTelemetry((incoming) => {
      if (incoming.deviceId === deviceId) {
        setTelemetry(incoming);
        setIsFlashing(true);
        setTimeout(() => setIsFlashing(false), 1200);
      }
    });

    const unsubDeviceStatus = onDeviceStatus((status) => {
      if (status.deviceId === deviceId) {
        setDevice((prev) => (prev ? { ...prev, isOnline: status.isOnline, lastSeenAtUtc: status.lastSeenAtUtc } : prev));
      }
    });

    return () => {
      unsubTelemetry();
      unsubDeviceStatus();
    };
  }, [deviceId, onTelemetry, onDeviceStatus]);

  const formatValue = (val: number | null | undefined, unit: string) => {
    if (val === null || val === undefined) return '--';
    return `${Number(val).toFixed(1)} ${unit}`;
  };

  if (loading) {
    return (
      <div className="flex h-96 items-center justify-center">
        <AiLoader size={60} />
      </div>
    );
  }

  if (!device) {
    return (
      <div className="mx-auto max-w-xl text-center py-16 space-y-4">
        <Cpu className="size-16 text-muted mx-auto" />
        <h2 className="text-xl font-bold text-ink">{language === 'vi' ? 'Không tìm thấy thiết bị' : 'Device Not Found'}</h2>
        <p className="text-sm text-muted">{language === 'vi' ? 'Thiết bị này không tồn tại hoặc đã bị xóa.' : 'This device does not exist or has been removed.'}</p>
        <Link to="/devices" className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-white">
          <ArrowLeft className="size-4" />
          <span>{language === 'vi' ? 'Quay lại danh sách' : 'Back to Devices'}</span>
        </Link>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      {/* Top Breadcrumb & Action bar */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div className="flex items-center gap-3">
          <Link
            to="/dashboard"
            className="flex size-9 items-center justify-center rounded-xl border border-line bg-surface hover:bg-canvas text-muted hover:text-ink transition-colors"
            title={language === 'vi' ? 'Về Tổng quan' : 'Back to Dashboard'}
          >
            <ArrowLeft className="size-4" />
          </Link>
          <div>
            <div className="flex items-center gap-2">
              <h1 className="text-xl sm:text-2xl font-bold text-ink">{device.name}</h1>
              <Badge variant={device.isOnline ? 'success' : 'default'} showDot>
                {device.isOnline ? (language === 'vi' ? 'Đang hoạt động' : 'Online') : (language === 'vi' ? 'Ngoại tuyến' : 'Offline')}
              </Badge>
            </div>
            <p className="text-xs text-muted mt-0.5">
              Mã nút: <span className="font-mono font-semibold text-primary">{device.deviceCode}</span>
              {device.lastSeenAtUtc && (
                <span className="ml-2">
                  • Cập nhật: {new Date(device.lastSeenAtUtc).toLocaleTimeString()}
                </span>
              )}
            </p>
          </div>
        </div>

        {/* Quick actions for this pot */}
        <div className="flex items-center gap-2">
          <Link
            to="/irrigation"
            className="inline-flex items-center gap-2 rounded-xl bg-primary hover:bg-primary-hover px-4 py-2 text-xs sm:text-sm font-semibold text-white shadow-xs transition-colors"
          >
            <Play className="size-4 fill-white" />
            <span>{language === 'vi' ? 'Tưới chậu này' : 'Irrigate Pot'}</span>
          </Link>
          <Link
            to="/sensors"
            className="inline-flex items-center gap-2 rounded-xl border border-line bg-surface hover:bg-canvas px-3.5 py-2 text-xs sm:text-sm font-medium text-ink transition-colors"
          >
            <Activity className="size-4 text-primary" />
            <span>{language === 'vi' ? 'Biểu đồ chi tiết' : 'Detailed Charts'}</span>
          </Link>
        </div>
      </div>

      {/* Hero Status Banner */}
      <div className="relative overflow-hidden rounded-2xl bg-gradient-to-br from-emerald-800 via-emerald-700 to-teal-900 p-6 text-white shadow-md">
        <div className="pointer-events-none absolute -top-16 -right-16 size-64 rounded-full bg-white/10 blur-2xl" />
        <div className="relative z-10 flex flex-col md:flex-row md:items-center md:justify-between gap-4">
          <div>
            <div className="inline-flex items-center gap-2 rounded-full bg-white/15 px-3 py-1 text-xs font-semibold backdrop-blur-xs">
              <Radio className={`size-3.5 ${device.isOnline ? 'text-emerald-300 animate-pulse' : 'text-slate-300'}`} />
              <span>{device.isOnline ? (language === 'vi' ? 'KẾT NỐI MẠCH THẬT REALTIME' : 'LIVE HARDWARE NODE STREAM') : (language === 'vi' ? 'MẠCH NGOẠI TUYẾN' : 'NODE OFFLINE')}</span>
            </div>
            <h2 className="mt-2 text-lg sm:text-xl font-bold">{device.description || (language === 'vi' ? 'Chậu cây thông minh tích hợp cảm biến đất và tưới tự động' : 'Smart plant pot with soil telemetry and auto-irrigation')}</h2>
            <p className="mt-1 text-xs text-emerald-100/90">
              {language === 'vi' ? 'Toàn bộ dữ liệu hiển thị bên dưới là của riêng nút vi điều khiển ESP32 này.' : 'Telemetry below is dedicated exclusively to this specific ESP32 IoT node.'}
            </p>
          </div>
        </div>
      </div>

      {/* Dedicated Sensor Metrics for this pot */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-bold uppercase tracking-wider text-muted flex items-center gap-2">
            <Activity className="size-4 text-primary" />
            <span>{language === 'vi' ? 'Thông số cảm biến của chậu cây này' : 'Live Pot Telemetry'}</span>
          </h2>
          {isFlashing && (
            <span className="flex items-center gap-1.5 text-xs font-semibold text-primary animate-pulse">
              <span className="size-2 rounded-full bg-primary" />
              <span>{language === 'vi' ? 'Vừa cập nhật' : 'Updated Just Now'}</span>
            </span>
          )}
        </div>

        <div className="grid grid-cols-2 lg:grid-cols-5 gap-3.5">
          {/* Soil Moisture */}
          <div className={`rounded-2xl border p-4 transition-all duration-300 ${isFlashing ? 'border-emerald-500 bg-emerald-50/50 dark:bg-emerald-950/20 shadow-sm' : 'border-line bg-surface'}`}>
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">{language === 'vi' ? 'Độ ẩm đất' : 'Soil Moisture'}</span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
                <Sprout className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatValue(telemetry?.soilMoisture, '%')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">Mức tối ưu: 60 - 80%</p>
          </div>

          {/* Air Temperature */}
          <div className={`rounded-2xl border p-4 transition-all duration-300 ${isFlashing ? 'border-amber-500 bg-amber-50/50 dark:bg-amber-950/20 shadow-sm' : 'border-line bg-surface'}`}>
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">{language === 'vi' ? 'Nhiệt độ không khí' : 'Air Temp'}</span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-amber-500/10 text-amber-600 dark:text-amber-400">
                <Thermometer className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatValue(telemetry?.airTemperature, '°C')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">DHT11 Sensor</p>
          </div>

          {/* Air Humidity */}
          <div className={`rounded-2xl border p-4 transition-all duration-300 ${isFlashing ? 'border-cyan-500 bg-cyan-50/50 dark:bg-cyan-950/20 shadow-sm' : 'border-line bg-surface'}`}>
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">{language === 'vi' ? 'Độ ẩm không khí' : 'Air Humidity'}</span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-cyan-500/10 text-cyan-600 dark:text-cyan-400">
                <Wind className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatValue(telemetry?.airHumidity, '%')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">Ambient humidity</p>
          </div>

          {/* Water Temperature */}
          <div className={`rounded-2xl border p-4 transition-all duration-300 ${isFlashing ? 'border-blue-500 bg-blue-50/50 dark:bg-blue-950/20 shadow-sm' : 'border-line bg-surface'}`}>
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">{language === 'vi' ? 'Nhiệt độ nước' : 'Water Temp'}</span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-blue-500/10 text-blue-600 dark:text-blue-400">
                <Droplets className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatValue(telemetry?.waterTemperature, '°C')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">DS18B20 Probe</p>
          </div>

          {/* Water Level */}
          <div className={`rounded-2xl border p-4 transition-all duration-300 ${isFlashing ? 'border-indigo-500 bg-indigo-50/50 dark:bg-indigo-950/20 shadow-sm' : 'border-line bg-surface'}`}>
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">{language === 'vi' ? 'Mực nước bình' : 'Water Level'}</span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-indigo-500/10 text-indigo-600 dark:text-indigo-400">
                <Waves className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatValue(telemetry?.waterLevel, '%')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">Phao cảm biến</p>
          </div>
        </div>
      </div>
    </div>
  );
}
