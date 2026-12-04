import { useCallback, useEffect, useRef, useState } from 'react';
import { useLanguage } from '../../contexts/LanguageContext';
import { apiClient } from '../../services/api-client';
import type { AlertDto, AlertResolutionType, AlertSummaryDto } from '../../types/alert';
import type { DeviceDto } from '../../types/device';
import type { PageResult } from '../../types/common';
import { Badge } from '../../components/common/Badge';
import {
  AlertTriangle,
  Check,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Filter,
  RotateCcw,
  X,
} from 'lucide-react';

const pageSize = 15;
const alertCodeOptions = [
  { value: 'DEVICE_OFFLINE', labelVi: 'Thiết bị ngoại tuyến', labelEn: 'Device offline' },
  { value: 'LOW_SOIL_MOISTURE', labelVi: 'Độ ẩm đất thấp', labelEn: 'Low soil moisture' },
  { value: 'LOW_WATER_LEVEL', labelVi: 'Mực nước thấp', labelEn: 'Low water level' },
  { value: 'STALE_AIR_TEMPERATURE', labelVi: 'Thiếu dữ liệu nhiệt độ không khí', labelEn: 'Air temperature data stale' },
  { value: 'STALE_AIR_HUMIDITY', labelVi: 'Thiếu dữ liệu độ ẩm không khí', labelEn: 'Air humidity data stale' },
  { value: 'STALE_WATER_LEVEL', labelVi: 'Thiếu dữ liệu mực nước', labelEn: 'Water level data stale' },
];

function dateLabel(value: string | null | undefined, language: 'vi' | 'en'): string {
  if (!value) return '';
  const date = new Date(value);
  if (!Number.isFinite(date.getTime())) return '';
  return date.toLocaleString(language === 'vi' ? 'vi-VN' : 'en-US');
}

function resolutionLabel(type: AlertResolutionType | null | undefined, language: 'vi' | 'en'): string {
  if (type === 'ConditionRecovered') {
    return language === 'vi' ? 'Điều kiện đã hồi phục' : 'Condition recovered';
  }
  if (type === 'ManualAcknowledgement') {
    return language === 'vi' ? 'Đã xác nhận thủ công' : 'Manually acknowledged';
  }
  return language === 'vi' ? 'Đã giải quyết (chưa rõ nguyên nhân)' : 'Resolved (reason unknown)';
}

export default function AlertsPage() {
  const { t, language } = useLanguage();
  const [alerts, setAlerts] = useState<AlertDto[]>([]);
  const [devices, setDevices] = useState<DeviceDto[]>([]);
  const [devicesError, setDevicesError] = useState(false);
  const [summary, setSummary] = useState<AlertSummaryDto | null>(null);
  const [summaryLoading, setSummaryLoading] = useState(true);
  const [summaryError, setSummaryError] = useState(false);
  const [summaryRetry, setSummaryRetry] = useState(0);
  const [totalCount, setTotalCount] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [pageIndex, setPageIndex] = useState(1);
  const [selectedSeverity, setSelectedSeverity] = useState('');
  const [selectedResolved, setSelectedResolved] = useState('');
  const [selectedDeviceId, setSelectedDeviceId] = useState('');
  const [selectedAlertCode, setSelectedAlertCode] = useState('');
  const [listLoading, setListLoading] = useState(true);
  const [listError, setListError] = useState(false);
  const [listRetry, setListRetry] = useState(0);
  const [resolvingId, setResolvingId] = useState<string | null>(null);
  const [actionMessage, setActionMessage] = useState<{ type: 'success' | 'error'; text: string } | null>(null);
  const listRequestId = useRef(0);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    apiClient.get<PageResult<DeviceDto>>('/api/devices', {
      params: { pageSize: 50 },
      signal: controller.signal,
    }).then(({ data }) => {
      if (active) {
        setDevices(data?.items ?? []);
        setDevicesError(false);
      }
    }).catch(() => {
      if (active) setDevicesError(true);
    });
    return () => {
      active = false;
      controller.abort();
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    setSummaryLoading(true);
    setSummaryError(false);
    const params = {
      ...(selectedDeviceId ? { deviceId: selectedDeviceId } : {}),
      ...(selectedAlertCode ? { alertCode: selectedAlertCode } : {}),
      ...(selectedSeverity ? { severity: selectedSeverity } : {}),
      ...(selectedResolved !== '' ? { isResolved: selectedResolved } : {}),
    };
    apiClient.get<AlertSummaryDto>('/api/alerts/summary', { params, signal: controller.signal })
      .then(({ data }) => {
        if (active) setSummary(data);
      })
      .catch(() => {
        if (active) {
          setSummary(null);
          setSummaryError(true);
        }
      })
      .finally(() => {
        if (active) setSummaryLoading(false);
      });
    return () => {
      active = false;
      controller.abort();
    };
  }, [summaryRetry, selectedDeviceId, selectedAlertCode, selectedSeverity, selectedResolved]);

  const fetchAlerts = useCallback(async () => {
    const requestId = ++listRequestId.current;
    const controller = new AbortController();
    setListLoading(true);
    setListError(false);
    const params = {
      pageIndex,
      pageSize,
      ...(selectedSeverity ? { severity: selectedSeverity } : {}),
      ...(selectedResolved !== '' ? { isResolved: selectedResolved } : {}),
      ...(selectedDeviceId ? { deviceId: selectedDeviceId } : {}),
      ...(selectedAlertCode ? { alertCode: selectedAlertCode } : {}),
    };
    try {
      const { data } = await apiClient.get<PageResult<AlertDto>>('/api/alerts', {
        params,
        signal: controller.signal,
      });
      if (requestId !== listRequestId.current) return;
      setAlerts(data.items ?? []);
      setTotalCount(data.totalCount ?? 0);
      setTotalPages(data.totalPages ?? 1);
      setPageIndex(data.pageIndex ?? pageIndex);
    } catch {
      if (requestId === listRequestId.current) {
        setAlerts([]);
        setTotalCount(0);
        setTotalPages(1);
        setListError(true);
      }
    } finally {
      controller.abort();
      if (requestId === listRequestId.current) setListLoading(false);
    }
  }, [pageIndex, selectedSeverity, selectedResolved, selectedDeviceId, selectedAlertCode]);

  useEffect(() => {
    void fetchAlerts();
    return () => {
      listRequestId.current += 1;
    };
  }, [fetchAlerts, listRetry]);

  const totalPagesSafe = Math.max(totalPages, 1);

  const handleResolveAlert = async (alertId: string) => {
    setActionMessage(null);
    setResolvingId(alertId);
    try {
      const { data } = await apiClient.patch<AlertDto>(`/api/alerts/${alertId}/resolve`);
      const resolved = data;
      if (!resolved) throw new Error(language === 'vi' ? 'Máy chủ không trả về kết quả xử lý.' : 'The server did not return the resolution result.');

      const isLastFilteredItemOnLaterPage = selectedResolved === 'false' && alerts.length === 1 && pageIndex > 1;
      if (isLastFilteredItemOnLaterPage) {
        setPageIndex((current) => Math.max(1, current - 1));
      } else {
        setListRetry((retry) => retry + 1);
      }
      setSummaryRetry((retry) => retry + 1);
      setActionMessage({ type: 'success', text: language === 'vi' ? 'Cảnh báo đã được đánh dấu xử lý. Điều này không đồng nghĩa điều kiện đã hồi phục.' : 'Alert acknowledged. This does not by itself mean the condition has recovered.' });
    } catch (error: unknown) {
      const message = error instanceof Error ? error.message : (language === 'vi' ? 'Không thể xử lý cảnh báo.' : 'Could not resolve alert.');
      setActionMessage({ type: 'error', text: message });
    } finally {
      setResolvingId(null);
    }
  };

  const getSeverityBadge = (severity: number, severityName: string) => {
    if (severity === 3) return <Badge variant="danger" showDot>{severityName || 'Critical'}</Badge>;
    if (severity === 2) return <Badge variant="warning" showDot>{severityName || 'Warning'}</Badge>;
    return <Badge variant="default">{severityName || 'Info'}</Badge>;
  };

  const resetFilters = () => {
    setSelectedSeverity('');
    setSelectedResolved('');
    setSelectedDeviceId('');
    setSelectedAlertCode('');
    setPageIndex(1);
  };

  const updateFilter = (setter: (value: string) => void) => (value: string) => {
    setter(value);
    setPageIndex(1);
  };

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <div>
        <p className="eyebrow">{t('nav_alerts', 'HỆ THỐNG GIÁM SÁT AN TOÀN')}</p>
        <h1 className="mt-1 text-2xl font-bold tracking-tight md:text-3xl text-ink">{language === 'vi' ? 'Cảnh báo nông trại' : 'Farm System Alerts'}</h1>
        <p className="mt-1 text-xs sm:text-sm text-muted">{language === 'vi' ? 'Theo dõi cảnh báo và xác nhận xử lý.' : 'Review alerts and acknowledge handling.'}</p>
      </div>

      <section aria-label={language === 'vi' ? 'Tổng hợp cảnh báo' : 'Alert summary'} className="grid grid-cols-2 sm:grid-cols-5 gap-3">
        {summaryLoading ? <div role="status" className="col-span-full panel p-4 text-xs text-muted">{language === 'vi' ? 'Đang tải thống kê...' : 'Loading summary...'}</div>
          : summaryError ? <div role="alert" className="col-span-full panel p-4 flex items-center justify-between gap-3 text-xs text-rose-700"><span>{language === 'vi' ? 'Không thể tải thống kê cảnh báo.' : 'Could not load alert summary.'}</span><button type="button" onClick={() => setSummaryRetry((retry) => retry + 1)} className="font-semibold underline">{language === 'vi' ? 'Thử lại' : 'Retry'}</button></div>
            : summary && <>
              {[['total', language === 'vi' ? 'Tổng' : 'Total', summary.total], ['critical', 'Critical', summary.critical], ['warning', language === 'vi' ? 'Cảnh báo' : 'Warning', summary.warning], ['info', language === 'vi' ? 'Thông tin' : 'Info', summary.info], ['unresolved', language === 'vi' ? 'Chưa xử lý' : 'Unresolved', summary.unresolved]].map(([key, label, count]) => <div key={key} className="panel p-3"><p className="text-xs text-muted">{label}</p><p className="mt-1 text-xl font-bold text-ink">{count}</p></div>)}
            </>}
      </section>

      {actionMessage && <div role={actionMessage.type === 'error' ? 'alert' : 'status'} className={`flex items-center justify-between gap-3 rounded-xl p-4 text-sm font-medium ${actionMessage.type === 'success' ? 'border border-emerald-200 bg-emerald-50 text-emerald-800' : 'border border-rose-200 bg-rose-50 text-rose-800'}`}><span>{actionMessage.text}</span><button type="button" aria-label={language === 'vi' ? 'Đóng thông báo' : 'Dismiss message'} onClick={() => setActionMessage(null)}><X className="size-4" /></button></div>}

      <section className="panel p-4 space-y-3">
        <div className="flex items-center justify-between text-xs font-bold text-muted uppercase tracking-wider"><span className="flex items-center gap-1.5"><Filter className="size-3.5" />{language === 'vi' ? 'Bộ lọc cảnh báo' : 'Filter alerts'}</span><button type="button" onClick={resetFilters} className="flex items-center gap-1 text-primary hover:underline font-semibold"><RotateCcw className="size-3" /><span>{language === 'vi' ? 'Đặt lại' : 'Reset'}</span></button></div>
        {devicesError && <p role="alert" className="text-xs text-amber-800">{language === 'vi' ? 'Không tải được danh sách thiết bị; có thể lọc theo thiết bị sau khi thử tải lại trang.' : 'Device names are unavailable because the device list could not be loaded.'}</p>}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
          <label className="block text-[11px] font-semibold text-muted">{language === 'vi' ? 'Thiết bị' : 'Device'}<select aria-label={language === 'vi' ? 'Thiết bị' : 'Device'} value={selectedDeviceId} onChange={(event) => updateFilter(setSelectedDeviceId)(event.target.value)} className="mt-1 w-full rounded-xl glass-input px-3 py-2 text-xs font-medium text-ink"><option value="">{language === 'vi' ? 'Tất cả thiết bị' : 'All devices'}</option>{devices.map((device) => <option key={device.id} value={device.id}>{device.name}</option>)}</select></label>
          <label className="block text-[11px] font-semibold text-muted">{language === 'vi' ? 'Mức độ cảnh báo' : 'Severity'}<select aria-label={language === 'vi' ? 'Mức độ cảnh báo' : 'Severity'} value={selectedSeverity} onChange={(event) => updateFilter(setSelectedSeverity)(event.target.value)} className="mt-1 w-full rounded-xl glass-input px-3 py-2 text-xs font-medium text-ink"><option value="">{language === 'vi' ? 'Tất cả mức độ' : 'All severities'}</option><option value="3">Critical</option><option value="2">Warning</option><option value="1">Info</option></select></label>
          <label className="block text-[11px] font-semibold text-muted">{language === 'vi' ? 'Loại cảnh báo' : 'Alert type'}<select aria-label={language === 'vi' ? 'Loại cảnh báo' : 'Alert type'} value={selectedAlertCode} onChange={(event) => updateFilter(setSelectedAlertCode)(event.target.value)} className="mt-1 w-full rounded-xl glass-input px-3 py-2 text-xs font-medium text-ink"><option value="">{language === 'vi' ? 'Tất cả loại cảnh báo' : 'All alert types'}</option>{alertCodeOptions.map((option) => <option key={option.value} value={option.value}>{language === 'vi' ? option.labelVi : option.labelEn}</option>)}</select></label>
          <label className="block text-[11px] font-semibold text-muted">{language === 'vi' ? 'Trạng thái giải quyết' : 'Resolution status'}<select aria-label={language === 'vi' ? 'Trạng thái giải quyết' : 'Resolution status'} value={selectedResolved} onChange={(event) => updateFilter(setSelectedResolved)(event.target.value)} className="mt-1 w-full rounded-xl glass-input px-3 py-2 text-xs font-medium text-ink"><option value="">{language === 'vi' ? 'Tất cả trạng thái' : 'All statuses'}</option><option value="false">{language === 'vi' ? 'Chưa giải quyết' : 'Unresolved'}</option><option value="true">{language === 'vi' ? 'Đã giải quyết' : 'Resolved'}</option></select></label>
        </div>
      </section>

      <section aria-label={language === 'vi' ? 'Danh sách cảnh báo' : 'Alert list'} className="space-y-3">
        {listLoading ? <div role="status" className="panel py-12 text-center text-muted">{language === 'vi' ? 'Đang tải cảnh báo...' : 'Loading alerts...'}</div>
          : listError ? <div role="alert" className="panel py-12 text-center text-rose-700"><AlertTriangle className="mx-auto size-8 mb-2" /><p className="font-semibold">{language === 'vi' ? 'Không thể tải danh sách cảnh báo.' : 'Could not load alerts.'}</p><button type="button" onClick={() => setListRetry((retry) => retry + 1)} className="mt-2 underline font-semibold">{language === 'vi' ? 'Thử lại' : 'Retry'}</button></div>
            : alerts.length === 0 ? <div className="panel py-12 text-center text-muted"><CheckCircle2 className="mx-auto size-10 text-emerald-500 mb-2" /><p className="font-semibold text-ink">{language === 'vi' ? 'Không có cảnh báo phù hợp bộ lọc.' : 'No alerts match these filters.'}</p></div>
              : alerts.map((alert) => {
                const deviceName = devices.find((device) => device.id === alert.deviceId)?.name ?? alert.deviceId.substring(0, 8);
                return <article key={alert.id} className={`panel p-4 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 transition-all ${alert.isResolved ? 'opacity-80 glass-panel-subtle' : 'border-l-4 border-l-rose-500 card-3d'}`}>
                  <div className="space-y-1 max-w-xl"><div className="flex items-center gap-2 flex-wrap">{getSeverityBadge(alert.severity, alert.severityName)}<span className="font-mono text-[11px] text-muted">[{alert.alertCode}]</span><span className="text-xs font-semibold text-primary">{deviceName}</span></div><h3 className="text-sm font-bold text-ink">{alert.title}</h3><p className="text-xs text-muted leading-relaxed">{alert.message}</p>
                    <div className="flex flex-col gap-1 text-[11px] text-muted pt-1"><span className="flex items-center gap-1"><Clock className="size-3" />{language === 'vi' ? 'Phát sinh:' : 'Created:'} {dateLabel(alert.createdAtUtc, language)}</span>{alert.isResolved && <><span className="font-medium">{resolutionLabel(alert.resolutionType, language)}{alert.resolvedAtUtc ? ` · ${dateLabel(alert.resolvedAtUtc, language)}` : ''}</span>{alert.conditionRecoveredAtUtc && <span className="text-emerald-700">{language === 'vi' ? 'Điều kiện hồi phục lúc:' : 'Condition recovered at:'} {dateLabel(alert.conditionRecoveredAtUtc, language)}</span>}</>}</div>
                  </div>
                  <div className="self-end sm:self-center">{!alert.isResolved ? <button type="button" disabled={resolvingId === alert.id} onClick={() => void handleResolveAlert(alert.id)} className="glass-button-secondary inline-flex items-center gap-1.5 rounded-xl text-xs font-semibold px-3 py-2 text-ink transition-colors disabled:opacity-50"><Check className="size-4 text-emerald-600" /><span>{resolvingId === alert.id ? (language === 'vi' ? 'Đang lưu...' : 'Saving...') : (language === 'vi' ? 'Đánh dấu đã xử lý' : 'Mark resolved')}</span></button> : <span className="text-xs font-semibold text-muted flex items-center gap-1"><CheckCircle2 className="size-4 text-emerald-500" />{language === 'vi' ? 'Đã xử lý' : 'Resolved'}</span>}</div>
                </article>;
              })}
        {!listLoading && !listError && totalCount > pageSize && <div className="flex items-center justify-between panel px-4 py-3 text-xs"><span className="text-muted">{language === 'vi' ? 'Tổng số:' : 'Total:'} <strong className="text-ink font-semibold">{totalCount}</strong> {language === 'vi' ? 'cảnh báo' : 'alerts'}</span><div className="flex items-center gap-2"><button type="button" aria-label={language === 'vi' ? 'Trang trước' : 'Previous page'} disabled={pageIndex <= 1 || listLoading} onClick={() => setPageIndex((page) => Math.max(1, page - 1))} className="glass-button-secondary flex items-center justify-center size-8 rounded-lg text-ink disabled:opacity-40"><ChevronLeft className="size-4" /></button><span className="font-semibold text-ink px-1">{pageIndex} / {totalPagesSafe}</span><button type="button" aria-label={language === 'vi' ? 'Trang sau' : 'Next page'} disabled={pageIndex >= totalPagesSafe || listLoading} onClick={() => setPageIndex((page) => Math.min(totalPagesSafe, page + 1))} className="glass-button-secondary flex items-center justify-center size-8 rounded-lg text-ink disabled:opacity-40"><ChevronRight className="size-4" /></button></div></div>}
      </section>
    </div>
  );
}
