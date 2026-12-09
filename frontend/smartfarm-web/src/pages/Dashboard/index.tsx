import { useCallback, useEffect, useState, Suspense, lazy } from 'react';
import { Link } from 'react-router-dom';
import { useLanguage } from '../../contexts/LanguageContext';
import { useSensorHub } from '../../hooks/useSensorHub';
import { apiClient } from '../../services/api-client';
import { sendPumpCommand } from '../../services/device-command-service';
import type { DashboardSummaryDto } from '../../types/dashboard';
import type { SensorTelemetryDto } from '../../types/sensor';
import type { DeviceDto } from '../../types/device';
import type { PageResult } from '../../types/common';
import { formatSensorReading, formatSoilMoistureReading, formatWaterLevel } from './display-format';
import { areDeviceControlsDisabled } from '../../config/control-mode';
import { resolveSoilMoistureCalibrationPolicy } from '../../config/soil-moisture-calibration';
import { StatusDot } from '../../components/common/StatusDot';
import { Badge } from '../../components/common/Badge';
import { HeroPlantFallback } from '../../components/dashboard/HeroPlantFallback';
import {
  Sprout,
  Droplets,
  Thermometer,
  Wind,
  Waves,
  Cpu,
  Activity,
  Radio,
  Clock,
  ArrowRight,
  Server,
  AlertTriangle,
  History,
  CheckCircle2,
  Play,
  Loader2,
} from 'lucide-react';

const HeroPlantScene = lazy(() => import('../../components/dashboard/HeroPlantScene'));

interface SystemHealthData {
  backendStatus: string;
  databaseStatus: string;
  mqttBrokerStatus: string;
  isMqttEnabled: boolean;
}

interface OfflineDeviceFreshness {
  name: string;
  deviceCode: string;
  lastSeenAtUtc: string | null;
}

export default function DashboardPage() {
  const { t, language } = useLanguage();
  const { isConnected, connectionStatus, transport, onTelemetry, onDeviceStatus } =
    useSensorHub();
  const controlsDisabled = areDeviceControlsDisabled();
  const soilCalibration = resolveSoilMoistureCalibrationPolicy(
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATED,
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC,
  );

  const [summary, setSummary] = useState<DashboardSummaryDto | null>(null);
  const [systemHealth, setSystemHealth] = useState<SystemHealthData | null>(null);
  const [latestTelemetry, setLatestTelemetry] = useState<SensorTelemetryDto | null>(null);
  const [lastTelemetryTime, setLastTelemetryTime] = useState<Date | null>(null);
  const [offlineDeviceFreshness, setOfflineDeviceFreshness] = useState<OfflineDeviceFreshness[]>([]);
  const [isTelemetryFlashing, setIsTelemetryFlashing] = useState<boolean>(false);
  const [isIrrigating, setIsIrrigating] = useState(false);
  const [isQuickIrrigating, setIsQuickIrrigating] = useState(false);
  const [quickIrrigateNotice, setQuickIrrigateNotice] = useState('');

  // 1. Initial REST API loading
  useEffect(() => {
    let isMounted = true;
    async function loadData() {
      try {
        const [summaryRes, healthRes] = await Promise.all([
          apiClient.get<DashboardSummaryDto>('/api/Dashboard/summary'),
          apiClient.get<SystemHealthData>('/api/Dashboard/system-health').catch(() => null),
        ]);
        if (isMounted) {
          if (summaryRes?.data) setSummary(summaryRes.data);
          if (healthRes?.data) setSystemHealth(healthRes.data);
        }

        // Load persisted latest-reading timestamps so freshness remains visible after refresh.
        const devicesRes = await apiClient.get<PageResult<DeviceDto>>('/api/devices?pageSize=50');
        if (isMounted) {
          setOfflineDeviceFreshness((devicesRes.data?.items ?? [])
            .filter((device) => !device.isOnline)
            .map((device) => ({
              name: device.name,
              deviceCode: device.deviceCode,
              lastSeenAtUtc: device.lastSeenAtUtc ?? null,
            })));
        }
        const readings = await Promise.all(
          (devicesRes.data?.items ?? []).map(async (device) => {
            try {
              const response = await apiClient.get<SensorTelemetryDto>(
                `/api/devices/${device.id}/sensors/latest`,
              );
              return response.data;
            } catch {
              return null;
            }
          }),
        );
        const newestReading = readings
          .filter((reading): reading is SensorTelemetryDto => {
            if (!reading?.lastUpdatedAtUtc) return false;
            return Number.isFinite(new Date(reading.lastUpdatedAtUtc).getTime());
          })
          .sort(
            (a, b) =>
              new Date(b.lastUpdatedAtUtc!).getTime() - new Date(a.lastUpdatedAtUtc!).getTime(),
          )[0];
        if (isMounted && newestReading?.lastUpdatedAtUtc) {
          setLatestTelemetry(newestReading);
          setLastTelemetryTime(new Date(newestReading.lastUpdatedAtUtc));
        }
      } catch {
        // Fallback or empty state if API offline
      }
    }

    loadData();
    return () => {
      isMounted = false;
    };
  }, []);

  // 2. Real-time SignalR Event Listeners
  useEffect(() => {
    const unsubTelemetry = onTelemetry((telemetry) => {
      setLatestTelemetry(telemetry);
      const parsedTimestamp = telemetry.lastUpdatedAtUtc
        ? new Date(telemetry.lastUpdatedAtUtc)
        : null;
      const receivedAt = parsedTimestamp && Number.isFinite(parsedTimestamp.getTime())
        ? parsedTimestamp
        : new Date();
      setLastTelemetryTime((previous) =>
        previous && previous.getTime() > receivedAt.getTime() ? previous : receivedAt,
      );
      setIsTelemetryFlashing(true);
      setTimeout(() => setIsTelemetryFlashing(false), 1200);

      setSummary((prev) => {
        if (!prev) return prev;

        return {
          ...prev,
          sensors: {
            ...prev.sensors,
            ...(telemetry.soilMoisture !== undefined && { averageSoilMoisture: telemetry.soilMoisture }),
            ...(telemetry.airTemperature !== undefined && { averageAirTemperature: telemetry.airTemperature }),
            ...(telemetry.airHumidity !== undefined && { averageAirHumidity: telemetry.airHumidity }),
            ...(telemetry.waterTemperature !== undefined && { averageWaterTemperature: telemetry.waterTemperature }),
            ...(telemetry.waterLevel !== undefined && { averageWaterLevel: telemetry.waterLevel }),
          },
        };
      });
    });

    const unsubDeviceStatus = onDeviceStatus(() => {
      void Promise.all([
        apiClient.get<DashboardSummaryDto>('/api/Dashboard/summary'),
        apiClient.get<PageResult<DeviceDto>>('/api/devices?pageSize=50'),
      ])
        .then(([summaryResponse, devicesResponse]) => {
          setSummary(summaryResponse.data);
          setOfflineDeviceFreshness((devicesResponse.data?.items ?? [])
            .filter((device) => !device.isOnline)
            .map((device) => ({
              name: device.name,
              deviceCode: device.deviceCode,
              lastSeenAtUtc: device.lastSeenAtUtc ?? null,
            })));
        })
        .catch(() => undefined);
    });

    return () => {
      unsubTelemetry();
      unsubDeviceStatus();
    };
  }, [onTelemetry, onDeviceStatus]);

  const handleQuickIrrigate = useCallback(async () => {
    if (controlsDisabled || isQuickIrrigating) return;
    setIsQuickIrrigating(true);
    setQuickIrrigateNotice('');

    try {
      const { data } = await apiClient.get<{ items: Array<{ id: string }> }>('/api/Devices', {
        params: { pageNumber: 1, pageSize: 5 },
      });
      const deviceId = data?.items?.[0]?.id;
      if (!deviceId) {
        throw new Error(language === 'vi' ? 'Chưa có thiết bị để tưới.' : 'No device is available to irrigate.');
      }
      await sendPumpCommand(deviceId, 'START_PUMP', { timeoutMs: 6000 });
      setQuickIrrigateNotice(t('quick_irrigate_success', 'Đã kích hoạt lệnh tưới cây thành công!'));
      setIsIrrigating(true);
      setTimeout(() => setIsIrrigating(false), 5000);
      setTimeout(() => setQuickIrrigateNotice(''), 7000);
    } catch (error) {
      setQuickIrrigateNotice(error instanceof Error ? error.message : (language === 'vi' ? 'Không thể gửi lệnh tưới.' : 'Could not send irrigation command.'));
    } finally {
      setIsQuickIrrigating(false);
    }
  }, [controlsDisabled, isQuickIrrigating, language, t]);

  const formatTimestamp = (date: Date) =>
    date.toLocaleString(language === 'vi' ? 'vi-VN' : 'en-US');

  const signalRStatusBadge = () => {
    switch (connectionStatus) {
      case 'connected':
        return (
          <Badge variant="success" showDot className="animate-in fade-in">
            {t('signalr_connected', 'Thời gian thực: Đã kết nối')}
          </Badge>
        );
      case 'connecting':
      case 'reconnecting':
        return (
          <Badge variant="warning" showDot className="animate-pulse">
            {t('signalr_connecting', 'Thời gian thực: Đang kết nối...')}
          </Badge>
        );
      default:
        return (
          <Badge variant="default" showDot>
            {t('signalr_disconnected', 'Thời gian thực: Mất kết nối')}
          </Badge>
        );
    }
  };

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      {/* Header bar */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <p className="eyebrow">{t('dashboard_eyebrow', 'SMART FARM MINI')}</p>
          <h1 className="mt-1 text-2xl font-bold tracking-tight md:text-3xl text-ink">
            {t('dashboard_title', 'Tổng quan khu vườn')}
          </h1>
          <p className="mt-1 text-xs sm:text-sm text-muted">
            {t('dashboard_subtitle', 'Một không gian để theo dõi cây trồng và chăm sóc khu vườn mỗi ngày.')}
          </p>
        </div>

        <div className="flex items-center gap-2 self-start sm:self-auto">
          {signalRStatusBadge()}
          {lastTelemetryTime && (
            <time
              dateTime={lastTelemetryTime.toISOString()}
              className="inline-flex items-center gap-1 text-[10px] sm:text-[11px] text-muted"
              aria-label={language === 'vi' ? 'Dữ liệu cảm biến cập nhật lần cuối' : 'Latest sensor update'}
            >
              <Clock className="size-3" />
              {t('live_updated_at', 'Cập nhật lần cuối')}{' '}
              {formatTimestamp(lastTelemetryTime)}
            </time>
          )}
        </div>
      </div>

      {(summary?.devices?.offlineDevices ?? 0) > 0 && (
        <div role="status" className="rounded-xl border border-amber-300 bg-amber-50 px-4 py-3 text-xs text-amber-900">
          {language === 'vi'
            ? 'Có thiết bị ngoại tuyến. Chỉ số tổng quan có thể vẫn hiển thị số đo gần nhất đã lưu; bên dưới là lần cuối từng thiết bị được ghi nhận.'
            : 'Some devices are offline. Overview values may still show their latest stored readings; each device’s last-seen time is listed below.'}
          {offlineDeviceFreshness.length > 0 && (
            <ul className="mt-2 space-y-1">
              {offlineDeviceFreshness.map((device) => (
                <li key={device.deviceCode}>
                  {device.name ? `${device.name} (${device.deviceCode})` : device.deviceCode}: {device.lastSeenAtUtc
                    ? `${language === 'vi' ? 'Lần cuối' : 'Last seen'} ${formatTimestamp(new Date(device.lastSeenAtUtc))}`
                    : language === 'vi' ? 'Chưa có thời điểm ghi nhận' : 'No last-seen time recorded'}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}

      {/* System Health Status Panel */}
      <section className="panel p-4 bg-canvas/60">
        <div className="flex items-center justify-between border-b border-line pb-2.5 mb-3">
          <span className="text-xs font-bold uppercase tracking-wider text-muted flex items-center gap-1.5">
            <Server className="size-3.5 text-primary" />
            {language === 'vi' ? 'Hạ tầng hệ thống' : 'System Infrastructure Health'}
          </span>
          <span className="text-[11px] text-muted">
            {language === 'vi' ? 'Phân biệt trạng thái thực tế' : 'Live Gateway Status'}
          </span>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 text-xs">
          {/* Backend Health */}
          <div className="flex items-center justify-between rounded-xl border border-line bg-surface p-3">
            <span className="text-muted font-medium">ASP.NET Core WebAPI</span>
            <Badge variant={systemHealth?.backendStatus === 'Healthy' ? 'success' : 'default'} showDot>
              {systemHealth?.backendStatus || (language === 'vi' ? 'Chưa kiểm tra' : 'Unknown')}
            </Badge>
          </div>

          {/* MQTT Broker Health */}
          <div className="flex items-center justify-between rounded-xl border border-line bg-surface p-3">
            <span className="text-muted font-medium">MQTT Broker</span>
            <Badge
              variant={
                systemHealth?.mqttBrokerStatus === 'Connected'
                  ? 'success'
                  : systemHealth?.mqttBrokerStatus === 'Disabled'
                  ? 'default'
                  : 'warning'
              }
              showDot
            >
              {systemHealth?.mqttBrokerStatus || (language === 'vi' ? 'Mất kết nối' : 'Disconnected')}
            </Badge>
          </div>

          {/* SignalR Client Gateway */}
          <div className="flex items-center justify-between rounded-xl border border-line bg-surface p-3">
            <span className="text-muted font-medium">SignalR WebSocket</span>
            <Badge variant={isConnected ? 'success' : 'default'} showDot>
              {isConnected ? (transport !== 'Unknown' ? transport : 'Connected') : 'Disconnected'}
            </Badge>
          </div>
        </div>
      </section>

      {/* ── 3. Hero Banner with 3D Three.js Plant Scene (Kính trong suốt 45-50% Emerald) ── */}
      <section
        className="relative overflow-hidden rounded-3xl bg-emerald-950/45 backdrop-blur-[var(--glass-blur)] backdrop-saturate-[var(--glass-saturate)] p-6 md:p-8 text-white shadow-3d-floating border border-emerald-400/30"
        aria-labelledby="welcome-title"
      >
        {/* Soft Background Radial Light */}
        <div className="pointer-events-none absolute inset-0 bg-gradient-to-br from-emerald-600/25 via-emerald-800/15 to-transparent" />
        <div className="pointer-events-none absolute -top-24 -right-24 size-80 rounded-full bg-emerald-400/20 blur-3xl" />
        <div className="pointer-events-none absolute -bottom-24 -left-24 size-80 rounded-full bg-teal-400/15 blur-3xl" />

        <div className="relative z-10 grid grid-cols-1 md:grid-cols-12 items-center gap-6">
          {/* Left Text & Actions */}
          <div className="md:col-span-7 space-y-4">
            <div className="inline-flex items-center gap-2 rounded-full bg-white/10 px-3 py-1 text-xs font-semibold backdrop-blur-md border border-white/20 [text-shadow:0_1px_3px_rgba(0,0,0,0.5)]">
              <Radio className={`size-3.5 ${isConnected ? 'text-emerald-300 animate-pulse' : 'text-slate-300'}`} />
              <span>
                {isConnected
                  ? language === 'vi'
                    ? 'DỮ LIỆU TỨC THỜI HOẠT ĐỘNG'
                    : 'LIVE REAL-TIME STREAMING'
                  : language === 'vi'
                    ? 'CHỜ KẾT NỐI MÁY CHỦ'
                    : 'CONNECTING TO SERVER'}
              </span>
            </div>

            <h2 id="welcome-title" className="text-xl md:text-3xl font-extrabold text-white tracking-tight leading-snug [text-shadow:0_2px_10px_rgba(0,0,0,0.65)]">
              {t('dashboard_banner_title', 'Bắt đầu từ một khu vườn nhỏ.')}
            </h2>

            <p className="text-xs md:text-sm leading-relaxed text-emerald-100 max-w-xl [text-shadow:0_1px_4px_rgba(0,0,0,0.55)]">
              {t(
                'dashboard_banner_desc',
                'Hệ thống IoT cập nhật chỉ số đất, nước và không khí tức thời qua SignalR. Quản lý tưới tiêu chính xác cho từng chậu cây.'
              )}
            </p>

            {/* Quick Action Buttons */}
            <div className="flex flex-wrap items-center gap-3 pt-2">
              {!controlsDisabled && (
                <button
                  type="button"
                  onClick={handleQuickIrrigate}
                  disabled={isQuickIrrigating}
                className="inline-flex items-center justify-center gap-2 rounded-xl bg-white/90 hover:bg-white text-emerald-950 px-5 py-2.5 text-xs sm:text-sm font-bold shadow-3d-raised transition-all active:scale-95 disabled:opacity-75 focus-ring cursor-pointer border border-white/40"
              >
                {isQuickIrrigating ? (
                  <Loader2 className="size-4 animate-spin text-emerald-800" />
                ) : (
                  <Play className="size-4 fill-emerald-900" />
                )}
                <span>
                  {isQuickIrrigating
                    ? t('quick_irrigating', 'Đang tưới…')
                    : t('quick_irrigate', 'Bật tưới nhanh')}
                </span>
                </button>
              )}

              <Link
                to="/sensors"
                className="glass-button-secondary inline-flex items-center justify-center gap-2 rounded-xl px-4 py-2.5 text-xs sm:text-sm font-semibold text-white transition-all focus-ring"
              >
                <span>{t('view_sensors', 'Xem cảm biến chi tiết')}</span>
                <ArrowRight className="size-4" />
              </Link>
            </div>

            {/* Quick Irrigation Feedback Toast Notice */}
            {quickIrrigateNotice && (
              <p className="text-xs font-semibold text-emerald-200 animate-in fade-in duration-200 flex items-center gap-1.5 pt-1">
                <CheckCircle2 className="size-3.5 text-emerald-300" />
                <span>{quickIrrigateNotice}</span>
              </p>
            )}
          </div>

          {/* Right 3D Interactive Scene (Three.js with Fallback) */}
          <div className="md:col-span-5 flex items-center justify-center min-h-[220px]">
            <Suspense fallback={<HeroPlantFallback isIrrigating={isIrrigating} />}>
              <HeroPlantScene isIrrigating={isIrrigating} />
            </Suspense>
          </div>
        </div>
      </section>

      {/* Real-time Telemetry Metrics Grid */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-bold uppercase tracking-wider text-muted flex items-center gap-2">
            <Activity className="size-4 text-primary" />
            <span>{language === 'vi' ? 'Chỉ số môi trường thời gian thực' : 'Real-time Environmental Telemetry'}</span>
          </h2>
          {isTelemetryFlashing && (
            <span className="flex items-center gap-1.5 text-xs font-semibold text-primary animate-pulse">
              <span className="size-2 rounded-full bg-primary" />
              <span>{t('live_badge', 'Trực tiếp')}</span>
            </span>
          )}
        </div>

        <div className="grid grid-cols-2 lg:grid-cols-5 gap-3.5">
          {/* Soil Moisture */}
          <div
            className={`rounded-2xl border p-4 transition-all duration-300 ${
              isTelemetryFlashing
                ? 'border-emerald-500 bg-emerald-50/50 dark:bg-emerald-950/20 shadow-sm'
                : 'border-line bg-surface'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">
                {language === 'vi' ? 'Độ ẩm đất' : 'Soil Moisture'}
              </span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
                <Sprout className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatSoilMoistureReading(latestTelemetry?.soilMoisture, soilCalibration)}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">
              {!soilCalibration.enabled
                ? (language === 'vi' ? 'Cần hiệu chuẩn trong đất' : 'In-soil calibration required')
                : (language === 'vi' ? 'Đang chờ số đo có thời điểm sau hiệu chuẩn' : 'Waiting for a timestamped post-calibration sample')}
            </p>
          </div>

          {/* Air Temperature */}
          <div
            className={`rounded-2xl border p-4 transition-all duration-300 ${
              isTelemetryFlashing
                ? 'border-amber-500 bg-amber-50/50 dark:bg-amber-950/20 shadow-sm'
                : 'border-line bg-surface'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">
                {language === 'vi' ? 'Nhiệt độ không khí' : 'Air Temp'}
              </span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-amber-500/10 text-amber-600 dark:text-amber-400">
                <Thermometer className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatSensorReading(latestTelemetry?.airTemperature ?? summary?.sensors?.averageAirTemperature, '°C')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">DHT11 Sensor</p>
          </div>

          {/* Air Humidity */}
          <div
            className={`rounded-2xl border p-4 transition-all duration-300 ${
              isTelemetryFlashing
                ? 'border-cyan-500 bg-cyan-50/50 dark:bg-cyan-950/20 shadow-sm'
                : 'border-line bg-surface'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">
                {language === 'vi' ? 'Độ ẩm không khí' : 'Air Humidity'}
              </span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-cyan-500/10 text-cyan-600 dark:text-cyan-400">
                <Wind className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatSensorReading(latestTelemetry?.airHumidity ?? summary?.sensors?.averageAirHumidity, '%')}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">Ambient humidity</p>
          </div>

          {/* Water Temperature */}
          <div
            className={`rounded-2xl border p-4 transition-all duration-300 ${
              isTelemetryFlashing
                ? 'border-blue-500 bg-blue-50/50 dark:bg-blue-950/20 shadow-sm'
                : 'border-line bg-surface'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">
                {language === 'vi' ? 'Nhiệt độ nước' : 'Water Temp'}
              </span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-blue-500/10 text-blue-600 dark:text-blue-400">
                <Droplets className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatSensorReading(latestTelemetry?.waterTemperature ?? summary?.sensors?.averageWaterTemperature, '°C', false)}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">
              {language === 'vi' ? 'Chưa tích hợp đầu dò nhiệt độ nước' : 'Water temperature probe not integrated'}
            </p>
          </div>

          {/* Water Level */}
          <div
            className={`col-span-2 lg:col-span-1 rounded-2xl border p-4 transition-all duration-300 ${
              isTelemetryFlashing
                ? 'border-indigo-500 bg-indigo-50/50 dark:bg-indigo-950/20 shadow-sm'
                : 'border-line bg-surface'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-medium text-muted">
                {language === 'vi' ? 'Mực nước bồn' : 'Water Level'}
              </span>
              <span className="flex size-8 items-center justify-center rounded-xl bg-indigo-500/10 text-indigo-600 dark:text-indigo-400">
                <Waves className="size-4" />
              </span>
            </div>
            <div className="mt-3">
              <span className="text-xl sm:text-2xl font-bold tracking-tight text-ink">
                {formatWaterLevel(latestTelemetry?.waterLevel ?? summary?.sensors?.averageWaterLevel)}
              </span>
            </div>
            <p className="mt-1 text-[11px] text-muted">
              {language === 'vi' ? 'Công tắc phao: có / thiếu nước' : 'Float switch: water available / low'}
            </p>
          </div>
        </div>
      </div>

      {/* Devices & Actuators Overview Cards */}
      <div className="grid gap-5 md:grid-cols-3">
        {/* Device Status Card */}
        <section className="panel space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-bold text-ink flex items-center gap-2">
              <Cpu className="size-4 text-primary" />
              <span>{t('nav_devices', 'Thiết bị')}</span>
            </h3>
            <Link to="/devices" className="text-xs text-primary font-semibold hover:underline">
              {language === 'vi' ? 'Quản lý' : 'Manage'} →
            </Link>
          </div>

          <div className="grid grid-cols-2 gap-3 pt-1">
            <div className="rounded-xl border border-line bg-canvas p-3">
              <div className="flex items-center gap-2">
                <StatusDot status="online" size="sm" />
                <span className="text-xs text-muted">Online</span>
              </div>
              <p className="mt-2 text-2xl font-bold text-ink">
                {summary ? (summary.devices?.onlineDevices ?? 0) : '--'}
              </p>
            </div>

            <div className="rounded-xl border border-line bg-canvas p-3">
              <div className="flex items-center gap-2">
                <StatusDot status="offline" size="sm" />
                <span className="text-xs text-muted">Offline</span>
              </div>
              <p className="mt-2 text-2xl font-bold text-ink">
                {summary ? (summary.devices?.offlineDevices ?? 0) : '--'}
              </p>
            </div>
          </div>
        </section>

        {/* Pump & Actuators Card */}
        <section className="panel space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-bold text-ink flex items-center gap-2">
              <Droplets className="size-4 text-primary" />
              <span>{t('nav_irrigation', 'Tưới nước')}</span>
            </h3>
            <Link to="/irrigation" className="text-xs text-primary font-semibold hover:underline">
              {controlsDisabled
                ? language === 'vi' ? 'Chi tiết tưới' : 'Irrigation details'
                : language === 'vi' ? 'Điều khiển' : 'Controls'} →
            </Link>
          </div>

          <div className="rounded-xl border border-line bg-canvas p-3 flex items-center justify-between">
            <div>
              <p className="text-xs text-muted">{language === 'vi' ? 'Trạng thái theo Backend' : 'Backend-reported pump status'}</p>
              <p className="text-sm font-bold text-ink mt-1">
                {summary?.isAnyPumpRunning
                  ? language === 'vi' ? 'Backend ghi nhận đang tưới' : 'Backend reports irrigation active'
                  : language === 'vi' ? 'Backend ghi nhận tạm dừng' : 'Backend reports irrigation idle'}
              </p>
              <p className="mt-1 text-[11px] text-muted">
                {language === 'vi' ? 'Chưa có phản hồi trạng thái bơm vật lý từ firmware ESP32.' : 'The ESP32 firmware has not reported physical pump state.'}
              </p>
            </div>
            <StatusDot
              status={summary?.isAnyPumpRunning ? 'online' : 'offline'}
              label={language === 'vi' ? 'Backend' : 'Backend'}
              size="md"
            />
          </div>
        </section>

        {/* Real-time Gateway Hub Card */}
        <section className="panel space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-bold text-ink flex items-center gap-2">
              <Radio className="size-4 text-primary" />
              <span>SignalR Gateway</span>
            </h3>
            <span className="text-[11px] font-mono text-muted">/hubs/sensors</span>
          </div>

          <div className="rounded-xl border border-line bg-canvas p-3 space-y-2.5">
            {/* Connection status */}
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted">{language === 'vi' ? 'Kết nối:' : 'Connection:'}</span>
              <span
                className={`font-semibold capitalize ${
                  connectionStatus === 'connected'
                    ? 'text-emerald-600 dark:text-emerald-400'
                    : connectionStatus === 'connecting' || connectionStatus === 'reconnecting'
                    ? 'text-amber-600 dark:text-amber-400'
                    : 'text-muted'
                }`}
              >
                {connectionStatus}
              </span>
            </div>

            {/* Transport – only show when actually connected */}
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted">{language === 'vi' ? 'Truyền tải:' : 'Transport:'}</span>
              <span className="font-mono text-ink">
                {connectionStatus === 'connected' && transport !== 'Unknown'
                  ? transport
                  : connectionStatus === 'connected'
                  ? (language === 'vi' ? 'Không công khai' : 'Not exposed')
                  : '--'}
              </span>
            </div>

            {/* Authentication method */}
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted">{language === 'vi' ? 'Xác thực:' : 'Auth:'}</span>
              <span className="font-mono text-ink">JWT Bearer</span>
            </div>

            {/* Auto-reconnect */}
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted">{language === 'vi' ? 'Tự kết nối lại:' : 'Auto Reconnect:'}</span>
              <span className="font-semibold text-emerald-600 dark:text-emerald-400">
                {language === 'vi' ? 'Bật' : 'Enabled'}
              </span>
            </div>
          </div>
        </section>
      </div>

      {/* Recent Alerts & Recent Activities Section (Real Data from summary) */}
      <div className="grid gap-5 md:grid-cols-2">
        {/* Recent Alerts */}
        <section className="panel space-y-3">
          <div className="flex items-center justify-between border-b border-line pb-2.5">
            <h3 className="text-sm font-bold text-ink flex items-center gap-2">
              <AlertTriangle className="size-4 text-amber-500" />
              <span>{language === 'vi' ? 'Cảnh báo gần đây' : 'Recent Alerts'}</span>
            </h3>
            <Link to="/alerts" className="text-xs text-primary font-semibold hover:underline">
              {language === 'vi' ? 'Tất cả' : 'View all'} →
            </Link>
          </div>

          {!summary?.recentAlerts || summary.recentAlerts.length === 0 ? (
            <div className="py-6 text-center text-xs text-muted">
              <CheckCircle2 className="mx-auto size-6 text-emerald-500 mb-1" />
              <p>{language === 'vi' ? 'Không có cảnh báo bất thường nào' : 'No active alerts'}</p>
            </div>
          ) : (
            <div className="space-y-2">
              {summary.recentAlerts.slice(0, 4).map((alert) => (
                <div
                  key={alert.id}
                  className="rounded-xl border border-line bg-canvas p-2.5 flex items-center justify-between text-xs"
                >
                  <div>
                    <p className="font-bold text-ink">{alert.title}</p>
                    <p className="text-[11px] text-muted">{alert.message}</p>
                  </div>
                  <span className="text-[10px] text-muted font-mono whitespace-nowrap">
                    {new Date(alert.createdAtUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                  </span>
                </div>
              ))}
            </div>
          )}
        </section>

        {/* Recent Irrigation Activities */}
        <section className="panel space-y-3">
          <div className="flex items-center justify-between border-b border-line pb-2.5">
            <h3 className="text-sm font-bold text-ink flex items-center gap-2">
              <History className="size-4 text-primary" />
              <span>{language === 'vi' ? 'Hoạt động tưới gần đây' : 'Recent Irrigation Activities'}</span>
            </h3>
            <Link to="/history" className="text-xs text-primary font-semibold hover:underline">
              {language === 'vi' ? 'Nhật ký' : 'Full log'} →
            </Link>
          </div>

          {!summary?.recentIrrigationLogs || summary.recentIrrigationLogs.length === 0 ? (
            <div className="py-6 text-center text-xs text-muted">
              <Droplets className="mx-auto size-6 text-muted/60 mb-1" />
              <p>{language === 'vi' ? 'Chưa có hoạt động tưới nào' : 'No watering activities yet'}</p>
            </div>
          ) : (
            <div className="space-y-2">
              {summary.recentIrrigationLogs.slice(0, 4).map((log) => (
                <div
                  key={log.id}
                  className="rounded-xl border border-line bg-canvas p-2.5 flex items-center justify-between text-xs"
                >
                  <div>
                    <span className="font-semibold text-ink">
                      {log.mode === 1 ? (language === 'vi' ? 'Tưới thủ công' : 'Manual') : (language === 'vi' ? 'Tưới tự động' : 'Automatic')}
                    </span>
                    <p className="text-[11px] text-muted">
                      {log.durationSeconds ?? 0}s • {log.waterAmountMl ?? 0}ml
                    </p>
                  </div>
                  <span className="text-[10px] text-muted font-mono whitespace-nowrap">
                    {new Date(log.startedAtUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                  </span>
                </div>
              ))}
            </div>
          )}
        </section>
      </div>
    </div>
  );
}
