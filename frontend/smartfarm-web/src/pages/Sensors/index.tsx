import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useLanguage } from '../../contexts/LanguageContext';
import { useSensorHub } from '../../hooks/useSensorHub';
import { apiClient } from '../../services/api-client';
import type { DeviceDto } from '../../types/device';
import type { PageResult } from '../../types/common';
import {
  SensorType,
  type SensorAggregateDto,
  type SensorHistoryDto,
  type SensorTelemetryDto,
} from '../../types/sensor';
import { Badge } from '../../components/common/Badge';
import {
  AlertTriangle,
  Download,
  Droplets,
  Plus,
  Radio,
  RefreshCw,
  Sprout,
  Thermometer,
  Waves,
  Wind,
} from 'lucide-react';
import {
  formatWaterState,
  filterSoilMoistureSeries,
  getRangeStart,
  getSeriesStats,
  mapAggregatesToSeries,
  mapHistoryToSeries,
  toSensorCsv,
  type SensorSeries,
  type SensorTimeRange,
} from './sensor-analytics';
import { resolveSoilMoistureCalibrationPolicy } from '../../config/soil-moisture-calibration';

const timeRanges: SensorTimeRange[] = ['1h', '6h', '24h', '7d', '30d'];
const sensorToneClass: Record<string, string> = {
  emerald: 'bg-emerald-500/15 text-emerald-500',
  amber: 'bg-amber-500/15 text-amber-500',
  cyan: 'bg-cyan-500/15 text-cyan-500',
  blue: 'bg-blue-500/15 text-blue-500',
  indigo: 'bg-indigo-500/15 text-indigo-500',
};

function formatNumber(value: number | null, unit: string): string {
  if (value === null || !Number.isFinite(value)) return '--';
  return `${value.toFixed(1)} ${unit}`;
}

function formatTimestamp(value: string, language: 'vi' | 'en'): string {
  return new Date(value).toLocaleString(language === 'vi' ? 'vi-VN' : 'en-US', {
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export default function SensorsPage() {
  const { t, language } = useLanguage();
  const { isConnected, onTelemetry } = useSensorHub();
  const [devices, setDevices] = useState<DeviceDto[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState('');
  const [devicesLoading, setDevicesLoading] = useState(true);
  const [devicesError, setDevicesError] = useState(false);
  const [deviceRetry, setDeviceRetry] = useState(0);
  const [telemetry, setTelemetry] = useState<SensorTelemetryDto | null>(null);
  const [telemetryError, setTelemetryError] = useState(false);
  const [telemetryRetry, setTelemetryRetry] = useState(0);
  const [timeFilter, setTimeFilter] = useState<SensorTimeRange>('24h');
  const [activeSensorType, setActiveSensorType] = useState<SensorType>(SensorType.SoilMoisture);
  const [series, setSeries] = useState<SensorSeries | null>(null);
  const [historyLoading, setHistoryLoading] = useState(false);
  const [historyError, setHistoryError] = useState(false);
  const [historyRetry, setHistoryRetry] = useState(0);

  const selectedDevice = devices.find((device) => device.id === selectedDeviceId);
  const soilCalibration = resolveSoilMoistureCalibrationPolicy(
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATED,
    import.meta.env.VITE_SOIL_MOISTURE_CALIBRATION_EFFECTIVE_AT_UTC,
  );
  const isDeviceOnline = Boolean(selectedDevice?.isOnline);
  const isWaterLevel = activeSensorType === SensorType.WaterLevel;

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    setDevicesLoading(true);
    setDevicesError(false);
    apiClient.get<PageResult<DeviceDto>>('/api/devices', {
      params: { pageSize: 50 },
      signal: controller.signal,
    }).then(({ data }) => {
      if (!active) return;
      const loaded = data?.items ?? [];
      setDevices(loaded);
      setSelectedDeviceId((current) => loaded.some((device) => device.id === current)
        ? current
        : loaded[0]?.id ?? '');
    }).catch(() => {
      if (active) setDevicesError(true);
    }).finally(() => {
      if (active) setDevicesLoading(false);
    });
    return () => {
      active = false;
      controller.abort();
    };
  }, [deviceRetry]);

  useEffect(() => {
    if (!selectedDeviceId) {
      setTelemetry(null);
      setTelemetryError(false);
      return;
    }
    const controller = new AbortController();
    let active = true;
    setTelemetry(null);
    setTelemetryError(false);
    apiClient.get<SensorTelemetryDto>(`/api/devices/${selectedDeviceId}/sensors/latest`, {
      signal: controller.signal,
    }).then(({ data }) => {
      if (active) setTelemetry(data ?? null);
    }).catch(() => {
      if (active) {
        setTelemetry(null);
        setTelemetryError(true);
      }
    });
    return () => {
      active = false;
      controller.abort();
    };
  }, [selectedDeviceId, telemetryRetry]);

  useEffect(() => {
    if (!selectedDeviceId) {
      setSeries(null);
      setHistoryError(false);
      setHistoryLoading(false);
      return;
    }
    const controller = new AbortController();
    let active = true;
    const to = new Date();
    const from = getRangeStart(timeFilter, to);
    const params = {
      sensorType: activeSensorType,
      fromUtc: from.toISOString(),
      toUtc: to.toISOString(),
    };
    const useAggregates = timeFilter === '30d';
    const url = `/api/devices/${selectedDeviceId}/sensors/${useAggregates ? 'aggregates' : 'history'}`;
    setSeries(null);
    setHistoryError(false);
    setHistoryLoading(true);
    const request = useAggregates
      ? apiClient.get<SensorAggregateDto[]>(url, { params, signal: controller.signal })
      : apiClient.get<SensorHistoryDto>(url, { params, signal: controller.signal });

    request.then(({ data }) => {
      if (!active) return;
      if (useAggregates) {
        if (!Array.isArray(data)) throw new Error('Invalid aggregate response');
        setSeries(mapAggregatesToSeries(selectedDeviceId, activeSensorType, data as SensorAggregateDto[]));
      } else {
        const history = data as SensorHistoryDto;
        if (!history || !Array.isArray(history.dataPoints)) throw new Error('Invalid history response');
        setSeries(mapHistoryToSeries(history));
      }
    }).catch(() => {
      if (active) {
        setSeries(null);
        setHistoryError(true);
      }
    }).finally(() => {
      if (active) setHistoryLoading(false);
    });

    return () => {
      active = false;
      controller.abort();
    };
  }, [selectedDeviceId, activeSensorType, timeFilter, historyRetry]);

  useEffect(() => onTelemetry((data) => {
    if (data.deviceId === selectedDeviceId) {
      setTelemetry(data);
      setTelemetryError(false);
    }
  }), [selectedDeviceId, onTelemetry]);

  const displayedSeries = useMemo(
    () => series ? filterSoilMoistureSeries(series, soilCalibration) : null,
    [series, soilCalibration.enabled, soilCalibration.effectiveAtUtc],
  );
  const stats = useMemo(() => displayedSeries ? getSeriesStats(displayedSeries) : null, [displayedSeries]);
  const chart = useMemo(() => {
    if (!displayedSeries || displayedSeries.points.length === 0) return null;
    const width = 800;
    const height = 220;
    const pad = 28;
    const start = getRangeStart(timeFilter, new Date()).getTime();
    const end = Date.now();
    const values = displayedSeries.points.flatMap((point) => point.value === null ? [] : [point.value]);
    const low = isWaterLevel ? 0 : Math.min(...values);
    const high = isWaterLevel ? 100 : Math.max(...values);
    const range = high - low || 1;
    const thresholdMs = displayedSeries.source === 'hourly'
      ? 2 * 60 * 60 * 1000
      : timeFilter === '1h' ? 60 * 1000
        : timeFilter === '6h' ? 5 * 60 * 1000
          : timeFilter === '24h' ? 30 * 60 * 1000
            : 3 * 60 * 60 * 1000;
    const xOf = (point: SensorSeries['points'][number]) => pad + Math.min(1, Math.max(0,
      (Date.parse(point.timestampUtc) - start) / Math.max(1, end - start))) * (width - 2 * pad);
    const yOf = (value: number) => height - pad - ((value - low) / range) * (height - 2 * pad);
    const lineSegments: string[] = [];
    const waterIntervals: { x: number; yHigh: number; yLow: number }[] = [];
    let current = '';
    let previous: SensorSeries['points'][number] | null = null;
    for (const point of displayedSeries.points) {
      const x = xOf(point);
      if (isWaterLevel && point.value === null) {
        if (current) lineSegments.push(current);
        current = '';
        previous = null;
        waterIntervals.push({ x, yHigh: yOf(point.maxValue), yLow: yOf(point.minValue) });
        continue;
      }
      if (point.value === null) continue;
      const y = yOf(point.value);
      if (!previous || Date.parse(point.timestampUtc) - Date.parse(previous.timestampUtc) > thresholdMs) {
        if (current) lineSegments.push(current);
        current = `M ${x} ${y}`;
      } else if (isWaterLevel) {
        current += ` H ${x} V ${y}`;
      } else {
        current += ` L ${x} ${y}`;
      }
      previous = point;
    }
    if (current) lineSegments.push(current);
    const markers = displayedSeries.points.flatMap((point) => point.value === null ? [] : [{
      x: xOf(point), y: yOf(point.value), timestampUtc: point.timestampUtc, value: point.value,
    }]);
    return { width, height, pad, lineSegments, waterIntervals, markers, yOf, low, high };
  }, [displayedSeries, timeFilter, isWaterLevel]);

  const exportCsv = () => {
    if (!displayedSeries) return;
    const blob = new Blob([toSensorCsv(displayedSeries)], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `sensor-${displayedSeries.deviceId}-${displayedSeries.sensorType}-${timeFilter}.csv`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  };

  if (devicesLoading) {
    return <div className="mx-auto max-w-6xl space-y-6"><div className="h-8 w-48 animate-pulse rounded-lg bg-surface" /><div className="h-64 animate-pulse rounded-2xl bg-surface" /></div>;
  }

  if (devicesError) {
    return (
      <div role="alert" className="panel mx-auto max-w-4xl py-12 text-center space-y-3">
        <AlertTriangle className="mx-auto size-8 text-rose-500" />
        <p className="font-semibold text-ink">{language === 'vi' ? 'Không thể tải danh sách thiết bị.' : 'Could not load devices.'}</p>
        <button type="button" onClick={() => setDeviceRetry((value) => value + 1)} className="glass-button-secondary rounded-xl px-4 py-2 text-xs font-semibold">
          {language === 'vi' ? 'Thử lại' : 'Retry'}
        </button>
      </div>
    );
  }

  if (devices.length === 0) {
    return (
      <div className="mx-auto max-w-4xl py-12 text-center">
        <div className="mx-auto flex size-16 items-center justify-center rounded-2xl bg-emerald-500/10 text-emerald-600"><Sprout className="size-8" /></div>
        <h2 className="mt-4 text-xl font-bold text-ink">{language === 'vi' ? 'Chưa có thiết bị nào' : 'No Devices Registered'}</h2>
        <p className="mt-2 text-sm text-muted max-w-md mx-auto">
          {language === 'vi' ? 'Vui lòng thêm thiết bị tại trang Thiết bị để theo dõi cảm biến.' : 'Add a device to start monitoring sensor readings.'}
        </p>
        <Link to="/devices" className="mt-5 inline-flex items-center gap-2 rounded-xl bg-primary hover:bg-primary-hover text-white text-xs sm:text-sm font-semibold px-4 py-2.5 transition-colors shadow-xs">
          <Plus className="size-4" />
          {language === 'vi' ? 'Đi tới trang Thiết bị để thêm' : 'Go to Devices to Add Device'}
        </Link>
      </div>
    );
  }

  const sensorCards = [
    { type: SensorType.SoilMoisture, label: language === 'vi' ? 'Độ ẩm đất' : 'Soil moisture', value: !soilCalibration.enabled ? (language === 'vi' ? 'Chưa hiệu chuẩn' : 'Not calibrated') : (language === 'vi' ? 'Chưa có dữ liệu' : 'No data'), note: language === 'vi' ? 'Cần số đo có thời điểm sau hiệu chuẩn được xác nhận.' : 'A reading timestamped after verified calibration is required.', icon: Sprout, tone: 'emerald' },
    { type: SensorType.AirTemperature, label: language === 'vi' ? 'Nhiệt độ khí' : 'Air temperature', value: formatNumber(telemetry?.airTemperature ?? null, '°C'), note: 'DHT11 / DHT22', icon: Thermometer, tone: 'amber' },
    { type: SensorType.AirHumidity, label: language === 'vi' ? 'Độ ẩm khí' : 'Air humidity', value: formatNumber(telemetry?.airHumidity ?? null, '%'), note: 'DHT11 / DHT22', icon: Wind, tone: 'cyan' },
    { type: SensorType.WaterTemperature, label: language === 'vi' ? 'Nhiệt độ nước' : 'Water temperature', value: language === 'vi' ? 'Chưa tích hợp' : 'Not integrated', note: language === 'vi' ? 'Chưa có cảm biến DS18B20.' : 'No DS18B20 sensor is integrated.', icon: Droplets, tone: 'blue' },
    { type: SensorType.WaterLevel, label: language === 'vi' ? 'Mực nước bồn' : 'Reservoir state', value: formatWaterState(telemetry?.waterLevel, language), note: language === 'vi' ? 'Công tắc phao' : 'Float switch', icon: Waves, tone: 'indigo' },
  ];

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <p className="eyebrow">{t('nav_sensors', 'GIÁM SÁT CẢM BIẾN')}</p>
          <h1 className="mt-1 text-2xl font-bold tracking-tight md:text-3xl text-ink">{language === 'vi' ? 'Thông số môi trường chi tiết' : 'Environmental Sensor Telemetry'}</h1>
          <p className="mt-1 text-xs sm:text-sm text-muted">{language === 'vi' ? 'Theo dõi độ ẩm đất, khí hậu và trạng thái nước bồn.' : 'Monitor soil moisture, air climate, and reservoir state.'}</p>
        </div>
        <div className="flex items-center gap-3 self-start sm:self-auto">
          <label className="sr-only" htmlFor="sensor-device-select">{language === 'vi' ? 'Chọn thiết bị' : 'Select device'}</label>
          <select id="sensor-device-select" aria-label={language === 'vi' ? 'Chọn thiết bị' : 'Select device'} value={selectedDeviceId} onChange={(event) => setSelectedDeviceId(event.target.value)} className="rounded-xl border border-line bg-surface px-3 py-2 text-sm font-semibold text-ink shadow-2xs focus:border-primary focus:outline-none">
            {devices.map((device) => <option key={device.id} value={device.id}>{device.name} ({device.isOnline ? 'Online' : 'Offline'})</option>)}
          </select>
          {isConnected && <Badge variant="success" showDot className="hidden xs:inline-flex">{language === 'vi' ? 'Thời gian thực' : 'Live SignalR'}</Badge>}
        </div>
      </div>

      {telemetryError && (
        <div role="alert" className="flex items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
          <span>{language === 'vi' ? 'Không thể tải số đo mới nhất.' : 'Could not load the latest readings.'}</span>
          <button type="button" onClick={() => setTelemetryRetry((value) => value + 1)} className="font-semibold underline">{language === 'vi' ? 'Thử lại' : 'Retry'}</button>
        </div>
      )}

      {!isDeviceOnline && <div role="status" className="flex items-start gap-3 rounded-2xl border border-amber-200 bg-amber-50/80 p-4 text-amber-900"><AlertTriangle className="size-5 shrink-0" /><div><p className="text-sm font-bold">{language === 'vi' ? 'Thiết bị đang ngoại tuyến' : 'Device is offline'}</p><p className="mt-0.5 text-xs">{language === 'vi' ? 'Các số đo tức thời cuối cùng có thể đã cũ.' : 'The latest readings may be stale.'}</p></div></div>}

      <div className="grid grid-cols-2 lg:grid-cols-5 gap-3.5">
        {sensorCards.map(({ type, label, value, note, icon: Icon, tone }) => (
          <button key={type} type="button" aria-pressed={activeSensorType === type} disabled={type === SensorType.WaterTemperature} onClick={() => setActiveSensorType(type)} className={`w-full text-left rounded-2xl border p-4 transition-all focus-visible:outline-2 focus-visible:outline-primary ${type === SensorType.WaterTemperature ? 'cursor-not-allowed opacity-70' : activeSensorType === type ? 'ring-2 ring-primary border-primary bg-primary/20 backdrop-blur-[var(--glass-blur)]' : 'card-3d card-3d-interactive'} ${type === SensorType.WaterLevel ? 'col-span-2 lg:col-span-1' : ''}`}>
            <div className="flex items-center justify-between"><span className="text-xs font-bold text-ink uppercase tracking-wider">{label}</span><span className={`flex size-8 items-center justify-center rounded-xl ${sensorToneClass[tone]}`}><Icon className="size-4" /></span></div>
            <div className="mt-3"><span className="text-xl sm:text-2xl font-extrabold tracking-tight text-ink tabular-nums">{value}</span></div>
            <p className="mt-1 text-[11px] text-muted">{note}</p>
          </button>
        ))}
      </div>

      <section className="panel space-y-4 backdrop-blur-[var(--glass-blur)]">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 border-b border-line pb-4">
          <div><h2 className="text-base font-bold text-ink">{language === 'vi' ? 'Biểu đồ diễn biến lịch sử' : 'Historical trend'}</h2><p className="text-xs text-muted">{timeFilter === '30d' ? (language === 'vi' ? 'Tổng hợp theo giờ' : 'Hourly aggregates') : (language === 'vi' ? 'Số đo cảm biến ghi nhận' : 'Recorded sensor readings')}</p></div>
          <div className="flex flex-wrap items-center gap-2">
            <div role="group" aria-label={language === 'vi' ? 'Khoảng thời gian' : 'Time range'} className="flex items-center gap-1 rounded-xl border border-line bg-canvas p-1">
              {timeRanges.map((range) => <button key={range} type="button" aria-pressed={timeFilter === range} onClick={() => setTimeFilter(range)} className={`rounded-lg px-2.5 py-1 text-xs font-semibold transition-colors ${timeFilter === range ? 'bg-primary text-white shadow-2xs' : 'text-muted hover:text-ink'}`}>{range}</button>)}
            </div>
            <button type="button" onClick={() => setHistoryRetry((value) => value + 1)} disabled={historyLoading} className="glass-button-secondary inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-semibold disabled:opacity-50"><RefreshCw className="size-3.5" />{language === 'vi' ? 'Làm mới' : 'Refresh'}</button>
            <button type="button" onClick={exportCsv} disabled={!displayedSeries?.points.length} className="glass-button-secondary inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-semibold disabled:opacity-50"><Download className="size-3.5" />CSV</button>
          </div>
        </div>

        <div className="relative min-h-[220px] flex items-center justify-center">
          {historyLoading ? <div role="status" className="flex items-center gap-2 text-xs text-muted"><span className="size-4 animate-spin rounded-full border-2 border-primary border-t-transparent" />{language === 'vi' ? 'Đang tải lịch sử...' : 'Loading history...'}</div>
            : historyError ? <div role="alert" className="py-12 text-center text-xs text-rose-700"><p className="font-semibold">{language === 'vi' ? 'Không thể tải lịch sử cảm biến.' : 'Could not load sensor history.'}</p><button type="button" onClick={() => setHistoryRetry((value) => value + 1)} className="mt-2 underline font-semibold">{language === 'vi' ? 'Thử lại' : 'Retry'}</button></div>
              : !displayedSeries?.points.length ? <div className="py-12 text-center text-xs text-muted max-w-md"><Radio className="mx-auto size-8 text-muted/50 mb-2" /><p className="font-semibold text-ink">{activeSensorType === SensorType.SoilMoisture && !soilCalibration.enabled ? (language === 'vi' ? 'Chưa hiệu chuẩn độ ẩm đất' : 'Soil moisture is not calibrated') : language === 'vi' ? 'Chưa có bản ghi dữ liệu cảm biến' : 'No sensor readings in this range'}</p><p className="text-[11px] mt-1">{activeSensorType === SensorType.SoilMoisture && !soilCalibration.enabled ? (language === 'vi' ? 'Chỉ số đất bị ẩn cho đến khi có hiệu chuẩn hợp lệ và mốc thời gian áp dụng.' : 'Soil readings stay hidden until calibration and its effective time are configured.') : activeSensorType === SensorType.SoilMoisture ? (language === 'vi' ? 'Chưa có số đo sau thời điểm hiệu chuẩn được xác nhận.' : 'No readings exist after the verified calibration time.') : language === 'vi' ? 'Dữ liệu sẽ xuất hiện khi thiết bị gửi số đo.' : 'Readings will appear when the device publishes telemetry.'}</p></div>
                : chart && <div className="w-full space-y-3">
                  {stats && (isWaterLevel
                    ? <div className="flex flex-wrap gap-2 text-xs"><span className="rounded-full bg-surface px-3 py-1">{language === 'vi' ? `Thiếu nước: ${stats.hasLowWater ? 'Có' : 'Không'}` : `Low water: ${stats.hasLowWater ? 'Yes' : 'No'}`}</span><span className="rounded-full bg-surface px-3 py-1">{language === 'vi' ? `Đủ nước: ${stats.hasWater ? 'Có' : 'Không'}` : `Water available: ${stats.hasWater ? 'Yes' : 'No'}`}</span>{stats.hasMixedWaterIntervals && <span className="rounded-full bg-amber-100 px-3 py-1 text-amber-900">{language === 'vi' ? 'Có giờ ghi nhận cả hai trạng thái; thứ tự chuyển đổi không xác định.' : 'Some hours contain both states; transition order is unknown.'}</span>}<span className="rounded-full bg-surface px-3 py-1">{language === 'vi' ? `Số mẫu: ${stats.sampleCount}` : `Samples: ${stats.sampleCount}`}</span></div>
                    : <div className="flex flex-wrap gap-3 text-xs font-mono text-muted"><span>{language === 'vi' ? 'Trung bình:' : 'Avg:'} {formatNumber(stats.average, displayedSeries.unit)}</span><span>{language === 'vi' ? 'Thấp nhất:' : 'Min:'} {formatNumber(stats.min, displayedSeries.unit)}</span><span>{language === 'vi' ? 'Cao nhất:' : 'Max:'} {formatNumber(stats.max, displayedSeries.unit)}</span><span>{language === 'vi' ? 'Số mẫu:' : 'Samples:'} {stats.sampleCount}</span></div>)}
                  <div className="w-full overflow-hidden rounded-xl border border-line bg-canvas/50 p-2">
                    <svg role="img" aria-label={language === 'vi' ? 'Biểu đồ lịch sử cảm biến' : 'Sensor history chart'} viewBox={`0 0 ${chart.width} ${chart.height}`} className="w-full h-48 overflow-visible">
                      {!isWaterLevel && <><text x="4" y={chart.pad + 4} className="fill-current text-[10px] text-muted">{chart.high.toFixed(1)}</text><text x="4" y={chart.height - chart.pad} className="fill-current text-[10px] text-muted">{chart.low.toFixed(1)}</text></>}
                      {isWaterLevel && <><text x="4" y={chart.yOf(100) + 4} className="fill-current text-[10px] text-muted">{language === 'vi' ? 'Đủ nước' : 'Water'}</text><text x="4" y={chart.yOf(0) + 4} className="fill-current text-[10px] text-muted">{language === 'vi' ? 'Thiếu' : 'Low'}</text></>}
                      {chart.lineSegments.map((path, index) => <path key={index} d={path} fill="none" stroke="#059669" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />)}
                      {chart.waterIntervals.map((interval, index) => <g key={index}><line x1={interval.x} x2={interval.x} y1={interval.yHigh} y2={interval.yLow} stroke="#d97706" strokeWidth="4" strokeDasharray="4 3" /><title>{language === 'vi' ? 'Có cả hai trạng thái trong giờ; thứ tự không xác định' : 'Both states occurred in this hour; order unknown'}</title></g>)}
                      {chart.markers.map((marker) => <circle key={marker.timestampUtc} cx={marker.x} cy={marker.y} r="3.5" fill="#059669"><title>{`${formatTimestamp(marker.timestampUtc, language)} · ${isWaterLevel ? formatWaterState(marker.value, language) : formatNumber(marker.value, displayedSeries?.unit ?? '')}`}</title></circle>)}
                    </svg>
                  </div>
                  {displayedSeries.points.length > 0 && <div className="flex justify-between text-[10px] text-muted"><span>{formatTimestamp(displayedSeries.points[0].timestampUtc, language)}</span><span>{formatTimestamp(displayedSeries.points[displayedSeries.points.length - 1].timestampUtc, language)}</span></div>}
                </div>}
        </div>
      </section>
    </div>
  );
}
