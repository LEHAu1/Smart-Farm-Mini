import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { AlertCircle, ArrowLeft, Droplets, RefreshCw, Sprout, Thermometer, Waves, Wind } from 'lucide-react';
import { apiClient } from '../../services/api-client';
import { useLanguage } from '../../contexts/LanguageContext';
import { useSensorHub } from '../../hooks/useSensorHub';
import type { DeviceDto } from '../../types/device';
import type { PageResult } from '../../types/common';
import type { SensorTelemetryDto } from '../../types/sensor';
import { formatSensorReading, formatSoilMoistureReading, formatWaterLevel } from '../Dashboard/display-format';
import { StatusDot } from '../../components/common/StatusDot';
import { resolveSoilMoistureCalibrationPolicy } from '../../config/soil-moisture-calibration';

type LoadState = 'loading' | 'ready' | 'not-found' | 'error';

function isValidTimestamp(value: string | null | undefined): value is string {
  return Boolean(value && Number.isFinite(new Date(value).getTime()));
}

export default function DeviceDetailPlaceholder() {
  const { deviceId = '' } = useParams<{ deviceId: string }>();
  const { pathname } = useLocation();
  const { language } = useLanguage();
  const { onTelemetry, onDeviceStatus } = useSensorHub();
  const [device, setDevice] = useState<DeviceDto | null>(null);
  const [telemetry, setTelemetry] = useState<SensorTelemetryDto | null>(null);
  const [loadState, setLoadState] = useState<LoadState>('loading');
  const [isRefreshing, setIsRefreshing] = useState(false);
  const soilCalibration = resolveSoilMoistureCalibrationPolicy(
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATED,
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC,
  );
  const isEnglish = language === 'en';

  const loadDevice = useCallback(async (isRetry = false) => {
    if (!deviceId) {
      setLoadState('not-found');
      return;
    }

    if (isRetry) setIsRefreshing(true);
    else setLoadState('loading');

    try {
      const { data } = await apiClient.get<PageResult<DeviceDto>>('/api/devices?pageSize=100');
      const ownedDevice = data?.items?.find((item) => item.id.toLowerCase() === deviceId.toLowerCase());
      if (!ownedDevice) {
        setDevice(null);
        setTelemetry(null);
        setLoadState('not-found');
        return;
      }

      setDevice(ownedDevice);
      const { data: latest } = await apiClient.get<SensorTelemetryDto>(
        `/api/devices/${ownedDevice.id}/sensors/latest`,
      );
      setTelemetry(latest?.deviceId?.toLowerCase() === ownedDevice.id.toLowerCase() ? latest : null);
      setLoadState('ready');
    } catch {
      setLoadState('error');
    } finally {
      setIsRefreshing(false);
    }
  }, [deviceId]);

  useEffect(() => {
    let active = true;
    setDevice(null);
    setTelemetry(null);
    setLoadState('loading');

    const run = async () => {
      try {
        if (!deviceId) {
          if (active) setLoadState('not-found');
          return;
        }
        const { data } = await apiClient.get<PageResult<DeviceDto>>('/api/devices?pageSize=100');
        if (!active) return;
        const ownedDevice = data?.items?.find((item) => item.id.toLowerCase() === deviceId.toLowerCase());
        if (!ownedDevice) {
          setLoadState('not-found');
          return;
        }
        setDevice(ownedDevice);
        const { data: latest } = await apiClient.get<SensorTelemetryDto>(
          `/api/devices/${ownedDevice.id}/sensors/latest`,
        );
        if (!active) return;
        setTelemetry(latest?.deviceId?.toLowerCase() === ownedDevice.id.toLowerCase() ? latest : null);
        setLoadState('ready');
      } catch {
        if (active) setLoadState('error');
      }
    };

    void run();
    return () => { active = false; };
  }, [deviceId]);

  useEffect(() => onTelemetry((reading) => {
    if (reading.deviceId.toLowerCase() !== deviceId.toLowerCase()) return;
    setTelemetry((current) => ({
      ...current,
      ...reading,
      deviceId,
      lastUpdatedAtUtc: isValidTimestamp(reading.lastUpdatedAtUtc)
        ? reading.lastUpdatedAtUtc
        : current?.lastUpdatedAtUtc,
    }));
  }), [deviceId, onTelemetry]);

  useEffect(() => onDeviceStatus((status) => {
    if (status.deviceId.toLowerCase() !== deviceId.toLowerCase()) return;
    setDevice((current) => current ? {
      ...current,
      isOnline: status.isOnline,
      lastSeenAtUtc: status.lastSeenAtUtc,
    } : current);
  }), [deviceId, onDeviceStatus]);

  const title = pathname.includes('/sensors')
    ? (isEnglish ? 'Sensor details' : 'Dữ liệu cảm biến')
    : pathname.includes('/irrigation')
      ? (isEnglish ? 'Irrigation details' : 'Thông tin tưới')
      : (isEnglish ? 'Device details' : 'Chi tiết thiết bị');

  const staleTimestamp = telemetry?.lastUpdatedAtUtc ?? device?.lastSeenAtUtc;
  const freshnessLabel = device?.isOnline
    ? (isEnglish ? 'Live device' : 'Thiết bị đang trực tuyến')
    : (isEnglish ? 'Offline · latest readings may be stale' : 'Ngoại tuyến · số đo hiển thị là dữ liệu cũ nhất đã lưu');

  if (loadState === 'loading') {
    return <main className="mx-auto max-w-5xl p-6" aria-busy="true"><p>{isEnglish ? 'Loading device…' : 'Đang tải thiết bị…'}</p></main>;
  }

  if (loadState === 'not-found') {
    return <main className="mx-auto max-w-5xl space-y-4 p-6"><p role="status">{isEnglish ? 'Device not found or you do not have access.' : 'Không tìm thấy thiết bị hoặc bạn không có quyền truy cập.'}</p><Link className="text-primary underline" to="/devices">{isEnglish ? 'Back to devices' : 'Quay lại thiết bị'}</Link></main>;
  }

  if (!device) {
    return <main className="mx-auto max-w-5xl space-y-4 p-6"><p role="alert" className="flex items-center gap-2"><AlertCircle size={18} />{isEnglish ? 'Could not load device telemetry.' : 'Không thể tải dữ liệu thiết bị.'}</p><button type="button" onClick={() => void loadDevice(true)} className="rounded-lg border px-4 py-2">{isEnglish ? 'Retry' : 'Thử lại'}</button></main>;
  }

  const cards = [
    { label: isEnglish ? 'Air temperature' : 'Nhiệt độ không khí', value: formatSensorReading(telemetry?.airTemperature, '°C'), icon: Thermometer },
    { label: isEnglish ? 'Air humidity' : 'Độ ẩm không khí', value: formatSensorReading(telemetry?.airHumidity, '%'), icon: Wind },
    { label: isEnglish ? 'Soil moisture' : 'Độ ẩm đất', value: formatSoilMoistureReading(telemetry?.soilMoisture, soilCalibration), icon: Sprout },
    { label: isEnglish ? 'Water level' : 'Mực nước', value: formatWaterLevel(telemetry?.waterLevel), icon: Waves },
    { label: isEnglish ? 'Water temperature' : 'Nhiệt độ nước', value: formatSensorReading(null, '°C', false), icon: Droplets },
  ];

  return (
    <main className="mx-auto max-w-5xl space-y-6 p-4 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-3">
          <Link to="/devices" className="inline-flex items-center gap-2 text-sm text-primary"><ArrowLeft size={16} />{isEnglish ? 'Devices' : 'Thiết bị'}</Link>
          <div>
            <h1 className="text-2xl font-bold">{title}: {device.name}</h1>
            <p className="mt-1 text-sm text-muted">{device.deviceCode}</p>
          </div>
        </div>
        <StatusDot status={device.isOnline ? 'online' : 'offline'} label={device.isOnline ? (isEnglish ? 'Online' : 'Trực tuyến') : (isEnglish ? 'Offline' : 'Ngoại tuyến')} />
      </div>

      <section className="rounded-xl border border-border bg-surface p-4" aria-label={isEnglish ? 'Device freshness' : 'Trạng thái dữ liệu thiết bị'}>
        <p className="text-sm font-medium">{freshnessLabel}</p>
        <p className="mt-1 text-sm text-muted">{isEnglish ? 'Last reading' : 'Cập nhật lần cuối'}: {isValidTimestamp(staleTimestamp) ? new Date(staleTimestamp).toLocaleString(isEnglish ? 'en-US' : 'vi-VN') : (isEnglish ? 'No timestamp' : 'Chưa có thời gian ghi nhận')}</p>
        {!device.isOnline && isValidTimestamp(staleTimestamp) && <p className="mt-2 text-xs text-warning">{isEnglish ? 'These are the last saved readings; they may be stale.' : 'Đây là số đo đã lưu gần nhất và có thể đã cũ.'}</p>}
        {loadState === 'ready' && !telemetry?.lastUpdatedAtUtc && <p className="mt-2 text-xs text-muted">{isEnglish ? 'No sensor readings have been recorded yet.' : 'Thiết bị chưa có dữ liệu cảm biến được lưu.'}</p>}
      </section>

      {loadState === 'error' && <p role="alert">{isEnglish ? 'Telemetry could not be refreshed.' : 'Không thể làm mới dữ liệu cảm biến.'}</p>}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {cards.map(({ label, value, icon: Icon }) => (
          <article key={label} className="rounded-xl border border-border bg-surface p-5">
            <div className="flex items-center justify-between"><h2 className="text-sm font-medium">{label}</h2><Icon size={18} aria-hidden="true" /></div>
            <p className="mt-5 text-2xl font-bold" data-testid={`reading-${label}`}>{value}</p>
          </article>
        ))}
      </div>

      <button type="button" disabled={isRefreshing} onClick={() => void loadDevice(true)} className="inline-flex items-center gap-2 rounded-lg border px-4 py-2 disabled:opacity-50">
        <RefreshCw size={16} className={isRefreshing ? 'animate-spin' : ''} />{isEnglish ? 'Refresh readings' : 'Làm mới số đo'}
      </button>
    </main>
  );
}
