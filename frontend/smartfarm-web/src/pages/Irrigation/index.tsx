import { useEffect, useState, useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import { isAxiosError } from 'axios';
import { useLanguage } from '../../contexts/LanguageContext';
import { useSensorHub } from '../../hooks/useSensorHub';
import { apiClient } from '../../services/api-client';
import {
  canRequestManualIrrigation,
  createIrrigationIdempotencyKey,
  requestManualIrrigationStart,
  requestManualIrrigationStop,
} from '../../services/manual-irrigation-service';
import type { DeviceDto } from '../../types/device';
import type {
  IrrigationRuleDto,
  IrrigationStatusDto,
  IrrigationLogDto,
  IrrigationEvaluationDto,
  CreateIrrigationRuleRequest,
} from '../../types/irrigation';
import { IrrigationMode, IrrigationStatus } from '../../types/irrigation';
import type { PageResult } from '../../types/common';
import { StatusDot } from '../../components/common/StatusDot';
import { Badge } from '../../components/common/Badge';
import { areDeviceControlsDisabled } from '../../config/control-mode';
import {
  Droplets,
  AlertTriangle,
  Play,
  Square,
  Plus,
  Sliders,
  CheckCircle2,
  Clock,
  Power,
  X,
  Trash2,
} from 'lucide-react';

export default function IrrigationPage() {
  const navigate = useNavigate();
  const { t, language } = useLanguage();
  const { onDeviceStatus } = useSensorHub();
  const controlsDisabled = areDeviceControlsDisabled();

  const [devices, setDevices] = useState<DeviceDto[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState<string>('');
  const [status, setStatus] = useState<IrrigationStatusDto | null>(null);
  const [rules, setRules] = useState<IrrigationRuleDto[]>([]);
  const [evaluationHistory, setEvaluationHistory] = useState<PageResult<IrrigationEvaluationDto> | null>(null);
  const [evaluationPage, setEvaluationPage] = useState<number>(1);
  const [evaluationHistoryError, setEvaluationHistoryError] = useState<boolean>(false);
  const [activeManualSession, setActiveManualSession] = useState<IrrigationLogDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isActionLoading, setIsActionLoading] = useState<boolean>(false);
  const [feedbackMessage, setFeedbackMessage] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  // Manual pump runtime slider in seconds
  const [manualDuration, setManualDuration] = useState<number>(30);

  // Manual stop confirmation state. This is a queued stop request, not an emergency cutoff.
  const [isStopModalOpen, setIsStopModalOpen] = useState<boolean>(false);

  // Add rule modal state
  const [isAddRuleOpen, setIsAddRuleOpen] = useState<boolean>(false);
  const [editingRule, setEditingRule] = useState<IrrigationRuleDto | null>(null);
  const [newRule, setNewRule] = useState<CreateIrrigationRuleRequest>({
    deviceId: '',
    name: '',
    moistureThreshold: 50,
    targetMoisture: 75,
    minIntervalMinutes: 60,
    maxDurationSeconds: 45,
  });

  const selectedDevice = devices.find((d) => d.id === selectedDeviceId);
  const isDeviceOnline = Boolean(selectedDevice?.isOnline);

  // 1. Fetch devices on mount
  useEffect(() => {
    let isMounted = true;
    async function loadDevices() {
      try {
        const { data } = await apiClient.get<PageResult<DeviceDto>>('/api/devices?pageSize=50');
        if (isMounted && data?.items) {
          setDevices(data.items);
          if (data.items.length > 0) {
            setSelectedDeviceId(data.items[0].id);
          }
        }
      } catch {
        // Handled via empty state
      } finally {
        if (isMounted) setIsLoading(false);
      }
    }
    loadDevices();
    return () => {
      isMounted = false;
    };
  }, []);

  // 2. Fetch irrigation status and rules when device changes
  const loadDeviceIrrigation = useCallback(async (devId: string, historyPage = 1) => {
    if (!devId) return;
    try {
      const [statusRes, rulesRes, logsRes] = await Promise.all([
        apiClient.get<IrrigationStatusDto>(`/api/devices/${devId}/irrigation/status`),
        apiClient.get<IrrigationRuleDto[]>(`/api/devices/${devId}/irrigation-rules`),
        apiClient.get<PageResult<IrrigationLogDto>>('/api/irrigation-logs', {
          params: { deviceId: devId, mode: IrrigationMode.Manual, pageNumber: 1, pageSize: 20 },
        }),
      ]);
      setStatus(statusRes.data);
      setRules(rulesRes.data || []);
      const activeSession = (logsRes.data?.items ?? []).find((log) =>
        log.mode === IrrigationMode.Manual && [
          IrrigationStatus.InProgress,
          IrrigationStatus.StartPending,
          IrrigationStatus.StopPending,
        ].includes(log.status),
      );
      setActiveManualSession(activeSession ?? null);
    } catch {
      // Graceful fallback
    }
    try {
      const { data } = await apiClient.get<PageResult<IrrigationEvaluationDto>>(
        `/api/devices/${devId}/irrigation-evaluations`,
        { params: { pageNumber: historyPage, pageSize: 10 } },
      );
      if (!Array.isArray(data?.items)) throw new Error('Invalid evaluation history response');
      setEvaluationHistory(data);
      setEvaluationHistoryError(false);
    } catch {
      // Evaluation history is additive; keep the rest of the irrigation page usable.
      setEvaluationHistory(null);
      setEvaluationHistoryError(true);
    }
  }, []);

  useEffect(() => {
    if (selectedDeviceId) {
      loadDeviceIrrigation(selectedDeviceId, evaluationPage);
    }
  }, [selectedDeviceId, evaluationPage, loadDeviceIrrigation]);

  // 3. Device connectivity is updated in real time. Command delivery is not
  // treated as proof that a physical actuator changed state.
  useEffect(() => {
    const unsubDevice = onDeviceStatus((devStatus) => {
      setDevices((prev) =>
        prev.map((d) => (d.id === devStatus.deviceId ? { ...d, isOnline: devStatus.isOnline } : d))
      );
    });

    return () => {
      unsubDevice();
    };
  }, [onDeviceStatus]);

  // Handle Manual Pump Action
  const handlePumpControl = async (turnOn: boolean) => {
    if (!canRequestManualIrrigation(controlsDisabled, isDeviceOnline) || !selectedDeviceId) return;
    setIsActionLoading(true);
    setFeedbackMessage(null);

    try {
      const result = turnOn
        ? await requestManualIrrigationStart(selectedDeviceId, {
            idempotencyKey: createIrrigationIdempotencyKey(),
            durationSeconds: manualDuration,
          })
        : activeManualSession
          ? await requestManualIrrigationStop(selectedDeviceId, activeManualSession.id, {
              idempotencyKey: createIrrigationIdempotencyKey(),
            })
          : null;

      if (!result) return;
      setFeedbackMessage({
        type: 'success',
        text: language === 'vi'
          ? `${result.statusMessage} Trạng thái yêu cầu: ${result.commandStatus}; trạng thái bơm vật lý chưa được xác minh.`
          : `${result.statusMessage} Request status: ${result.commandStatus}; physical pump state is not verified.`,
      });
      await loadDeviceIrrigation(selectedDeviceId);
    } catch (err: unknown) {
      const responseError = (err as { response?: { data?: { error?: string } } })?.response?.data?.error;
      const msg = responseError ?? (err instanceof Error ? err.message : 'Không thể gửi yêu cầu tưới thủ công.');
      setFeedbackMessage({ type: 'error', text: msg });
    } finally {
      setIsActionLoading(false);
    }
  };

  const handleManualStopConfirmed = async () => {
    setIsStopModalOpen(false);
    await handlePumpControl(false);
  };

  // Toggle Rule Enable/Disable
  const handleToggleRule = async (ruleId: string, currentEnabled: boolean) => {
    try {
      await apiClient.patch(`/api/irrigation-rules/${ruleId}/toggle`, {
        isEnabled: !currentEnabled,
      });
      setRules((prev) =>
        prev.map((r) => (r.id === ruleId ? { ...r, isEnabled: !currentEnabled } : r))
      );
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi bật/tắt quy tắc tưới.';
      setFeedbackMessage({ type: 'error', text: msg });
    }
  };

  const handleDeleteRule = async (rule: IrrigationRuleDto) => {
    const confirmed = window.confirm(language === 'vi'
      ? `Xóa cấu hình mô phỏng “${rule.name}”? Thao tác này không tác động thiết bị.`
      : `Delete simulation rule “${rule.name}”? This does not operate the device.`);
    if (!confirmed) return;
    try {
      await apiClient.delete(`/api/irrigation-rules/${rule.id}`);
      setRules((prev) => prev.filter((item) => item.id !== rule.id));
      setFeedbackMessage({ type: 'success', text: language === 'vi' ? 'Đã xóa cấu hình mô phỏng.' : 'Simulation rule deleted.' });
    } catch (err: unknown) {
      const msg = isAxiosError<{ error?: string }>(err) && typeof err.response?.data?.error === 'string'
        ? err.response.data.error
        : err instanceof Error ? err.message : 'Lỗi khi xóa cấu hình mô phỏng.';
      setFeedbackMessage({ type: 'error', text: msg });
    }
  };

  // Create New Rule
  const handleCreateRule = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedDeviceId) return;
    setIsActionLoading(true);

    try {
      if (editingRule) {
        const { data } = await apiClient.put<IrrigationRuleDto>(
          `/api/irrigation-rules/${editingRule.id}`,
          { name: newRule.name, moistureThreshold: newRule.moistureThreshold, targetMoisture: newRule.targetMoisture,
            minIntervalMinutes: newRule.minIntervalMinutes, maxDurationSeconds: newRule.maxDurationSeconds },
        );
        setRules((prev) => prev.map((rule) => rule.id === editingRule.id ? data : rule));
      } else {
        const { data } = await apiClient.post<IrrigationRuleDto>(
          `/api/devices/${selectedDeviceId}/irrigation-rules`,
          { ...newRule, deviceId: selectedDeviceId }
        );
        setRules((prev) => [...prev, data]);
      }
      setIsAddRuleOpen(false);
      setEditingRule(null);
      setFeedbackMessage({
        type: 'success',
        text: language === 'vi'
          ? (editingRule ? 'Đã cập nhật cấu hình mô phỏng.' : 'Đã tạo cấu hình quy tắc mô phỏng.')
          : (editingRule ? 'Simulation rule updated.' : 'Simulation rule created.'),
      });
      setNewRule({
        deviceId: '',
        name: '',
        moistureThreshold: 50,
        targetMoisture: 75,
        minIntervalMinutes: 60,
        maxDurationSeconds: 45,
      });
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi tạo quy tắc tưới.';
      setFeedbackMessage({ type: 'error', text: msg });
    } finally {
      setIsActionLoading(false);
    }
  };

  const openRuleEditor = (rule?: IrrigationRuleDto) => {
    setEditingRule(rule ?? null);
    setNewRule(rule ? {
      deviceId: selectedDeviceId,
      name: rule.name,
      moistureThreshold: rule.moistureThreshold,
      targetMoisture: rule.targetMoisture,
      minIntervalMinutes: rule.minIntervalMinutes,
      maxDurationSeconds: rule.maxDurationSeconds,
    } : {
      deviceId: selectedDeviceId,
      name: '',
      moistureThreshold: 50,
      targetMoisture: 75,
      minIntervalMinutes: 60,
      maxDurationSeconds: 45,
    });
    setIsAddRuleOpen(true);
  };

  if (isLoading) {
    return (
      <div className="mx-auto max-w-6xl space-y-6">
        <div className="h-8 w-48 animate-pulse rounded-lg bg-surface" />
        <div className="h-64 animate-pulse rounded-2xl bg-surface" />
      </div>
    );
  }

  if (devices.length === 0) {
    return (
      <div className="mx-auto max-w-4xl py-12 text-center">
        <div className="mx-auto flex size-16 items-center justify-center rounded-2xl bg-emerald-500/10 text-emerald-600">
          <Droplets className="size-8" />
        </div>
        <h2 className="mt-4 text-xl font-bold text-ink">
          {language === 'vi' ? 'Chưa có thiết bị nào được đăng ký' : 'No Devices Registered'}
        </h2>
        <p className="mt-2 text-sm text-muted max-w-md mx-auto">
          {language === 'vi'
            ? 'Vui lòng thêm thiết bị phần cứng tại trang Thiết bị để bắt đầu thiết lập tưới tiêu.'
            : 'Please add a device in the Devices page to start configuring irrigation.'}
        </p>
        <button
          type="button"
          onClick={() => navigate('/devices')}
          className="mt-5 inline-flex items-center gap-2 rounded-xl bg-primary hover:bg-primary-hover text-white text-xs sm:text-sm font-semibold px-4 py-2.5 transition-colors shadow-xs"
        >
          <Plus className="size-4" />
          <span>{language === 'vi' ? 'Đi tới trang Thiết bị để thêm' : 'Go to Devices to Add Device'}</span>
        </button>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      {/* Header & Device Selector */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <p className="eyebrow">{t('nav_irrigation', 'TƯỚI NƯỚC THÔNG MINH')}</p>
          <h1 className="mt-1 text-2xl font-bold tracking-tight md:text-3xl text-ink">
            {language === 'vi' ? 'Điều khiển & Quy tắc tưới' : 'Irrigation Controls & Rules'}
          </h1>
          <p className="mt-1 text-xs sm:text-sm text-muted">
            {language === 'vi'
              ? 'Tạo yêu cầu tưới thủ công có giới hạn thời gian và quản lý quy tắc tưới.'
              : 'Operate pumps manually, configure soil moisture thresholds, and emergency stop.'}
          </p>
        </div>

        {/* Device Picker Dropdown */}
        <div className="flex items-center gap-3 self-start sm:self-auto">
          <label htmlFor="device-select" className="text-xs font-semibold text-muted">
            {language === 'vi' ? 'Thiết bị:' : 'Device:'}
          </label>
          <select
            id="device-select"
            value={selectedDeviceId}
            onChange={(e) => setSelectedDeviceId(e.target.value)}
            className="rounded-xl glass-input px-3 py-2 text-sm font-semibold text-ink"
          >
            {devices.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name} ({d.isOnline ? 'Online' : 'Offline'})
              </option>
            ))}
          </select>
        </div>
      </div>

      {controlsDisabled && (
        <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900" role="status">
          {language === 'vi'
            ? 'Chế độ monitoring: yêu cầu bật/tắt bơm đã khóa. Có thể chỉnh cấu hình mô phỏng; việc này không bật tưới thật.'
            : 'Monitoring mode: pump requests are disabled. Simulation rules can be configured without enabling physical irrigation.'}
        </div>
      )}

      <div className="rounded-xl border border-sky-200 bg-sky-50 p-4 text-sm text-sky-900" role="status" data-testid="irrigation-dry-run-notice">
        {language === 'vi'
          ? 'Mô phỏng dry-run: hệ thống chỉ đánh giá điều kiện và ghi lý do. Không tạo lệnh thiết bị, không gửi MQTT và không xác nhận bơm đã chạy.'
          : 'Dry-run simulation: the system evaluates conditions and records reasons only. It creates no device command, sends no MQTT message and does not confirm pump operation.'}
      </div>

      {/* Feedback Banner */}
      {feedbackMessage && (
        <div
          className={`flex items-center justify-between rounded-xl p-4 text-sm font-medium ${
            feedbackMessage.type === 'success'
              ? 'border border-emerald-200 bg-emerald-50 text-emerald-800 dark:bg-emerald-950/40 dark:border-emerald-800 dark:text-emerald-300'
              : 'border border-rose-200 bg-rose-50 text-rose-800 dark:bg-rose-950/40 dark:border-rose-800 dark:text-rose-300'
          }`}
        >
          <div className="flex items-center gap-2.5">
            {feedbackMessage.type === 'success' ? (
              <CheckCircle2 className="size-5 shrink-0" />
            ) : (
              <AlertTriangle className="size-5 shrink-0" />
            )}
            <span>{feedbackMessage.text}</span>
          </div>
          <button
            onClick={() => setFeedbackMessage(null)}
            className="text-xs opacity-75 hover:opacity-100"
          >
            <X className="size-4" />
          </button>
        </div>
      )}

      {/* Device Status & Offline Warning Banner */}
      {!isDeviceOnline && (
        <div className="flex items-start gap-3 rounded-2xl border border-amber-200 bg-amber-50/80 dark:bg-amber-950/30 dark:border-amber-900 p-4 text-amber-900 dark:text-amber-200">
          <AlertTriangle className="size-5 shrink-0 mt-0.5 text-amber-600 dark:text-amber-400" />
          <div>
            <p className="text-sm font-bold">
              {language === 'vi' ? 'Thiết bị đang Ngoại tuyến (Offline)' : 'Device is Currently Offline'}
            </p>
            <p className="mt-0.5 text-xs text-amber-800/80 dark:text-amber-300/80">
              {controlsDisabled
                ? language === 'vi'
                  ? 'Chế độ demo chỉ xem; chức năng điều khiển đang tắt kể cả khi thiết bị kết nối lại.'
                  : 'Telemetry-only demo; controls remain disabled even when the device reconnects.'
                : language === 'vi'
                  ? 'Yêu cầu tưới bị khóa khi thiết bị ngoại tuyến. Khi trực tuyến, backend vẫn cần được bật rõ ràng; yêu cầu xếp hàng không xác nhận bơm vật lý.'
                  : 'Irrigation requests are blocked while offline. When online, backend command creation must still be explicitly enabled; queue acceptance does not confirm pump activity.'}
            </p>
          </div>
        </div>
      )}

      {/* Main Control Grid */}
      <div className="grid gap-6 md:grid-cols-2">
        {/* Manual Control Panel */}
        <section className="panel space-y-5">
          <div className="flex items-center justify-between border-b border-line pb-4">
            <div className="flex items-center gap-2.5">
              <span className="flex size-9 items-center justify-center rounded-xl bg-primary/10 text-primary">
                <Power className="size-5" />
              </span>
              <div>
                <h2 className="text-base font-bold text-ink">
                  {language === 'vi' ? 'Bơm nước thủ công' : 'Manual Pump Operation'}
                </h2>
                <p className="text-xs text-muted">
                  {language === 'vi' ? 'Yêu cầu tưới có giới hạn thời gian' : 'Request bounded irrigation'}
                </p>
              </div>
            </div>

            <StatusDot
              status={activeManualSession?.status === IrrigationStatus.InProgress ? 'online' : activeManualSession ? 'warning' : 'offline'}
              label={activeManualSession?.status === IrrigationStatus.StartPending
                ? (language === 'vi' ? 'Đang chờ xác nhận bắt đầu' : 'Start awaiting device')
                : activeManualSession?.status === IrrigationStatus.StopPending
                  ? (language === 'vi' ? 'Đang chờ xác nhận dừng' : 'Stop awaiting device')
                  : activeManualSession?.status === IrrigationStatus.InProgress
                    ? (language === 'vi' ? 'Backend ghi nhận phiên tưới' : 'Backend session active')
                    : (language === 'vi' ? 'Không có phiên tưới đang chờ' : 'No active irrigation session')}
              size="md"
            />
          </div>

          {/* Runtime Duration Slider */}
          {!controlsDisabled && <div className="space-y-2">
            <div className="flex justify-between text-xs font-semibold">
              <span className="text-muted">{language === 'vi' ? 'Thời gian bơm tối đa:' : 'Max Runtime Duration:'}</span>
              <span className="text-primary font-mono text-sm">{manualDuration} {language === 'vi' ? 'giây' : 'seconds'}</span>
            </div>
            <input
              type="range"
              min="5"
              max="120"
              step="5"
              value={manualDuration}
              disabled={!isDeviceOnline || Boolean(activeManualSession)}
              onChange={(e) => setManualDuration(Number(e.target.value))}
              className="w-full accent-primary disabled:opacity-50"
            />
            <div className="flex justify-between text-[10px] text-muted font-mono">
              <span>5s</span>
              <span>30s</span>
              <span>60s</span>
              <span>120s</span>
            </div>
          </div>}

          {/* Action Buttons */}
          {!controlsDisabled && <div className="flex items-center gap-3 pt-2">
            {activeManualSession ? (
              activeManualSession.status === IrrigationStatus.StopPending ? (
                <p className="w-full rounded-xl bg-amber-50 p-3 text-xs text-amber-800" role="status">
                  {language === 'vi' ? 'Yêu cầu dừng đang chờ thiết bị xác nhận; chưa xác minh trạng thái bơm vật lý.' : 'Stop request is awaiting device acknowledgement; physical pump state is not verified.'}
                </p>
              ) : (
                <button
                  type="button"
                  disabled={!canRequestManualIrrigation(controlsDisabled, isDeviceOnline) || isActionLoading}
                  onClick={() => setIsStopModalOpen(true)}
                  className="flex-1 flex items-center justify-center gap-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white font-semibold py-3 text-sm shadow-sm transition-colors disabled:opacity-50"
                >
                  <Square className="size-4 fill-white" />
                  <span>{language === 'vi' ? 'Yêu cầu dừng tưới' : 'Request irrigation stop'}</span>
                </button>
              )
            ) : (
              <button
                type="button"
                disabled={!canRequestManualIrrigation(controlsDisabled, isDeviceOnline) || isActionLoading}
                onClick={() => handlePumpControl(true)}
                className="flex-1 flex items-center justify-center gap-2 rounded-xl bg-primary hover:bg-primary-hover text-white font-semibold py-3 text-sm shadow-sm transition-colors disabled:opacity-50"
              >
                <Play className="size-4 fill-white" />
                <span>{language === 'vi' ? 'Yêu cầu bắt đầu tưới' : 'Request irrigation start'}</span>
              </button>
            )}
          </div>}

          {/* Last Watering Summary */}
          {status?.lastIrrigationStartedAtUtc && (
            <div className="rounded-xl glass-panel-subtle p-3 flex items-center justify-between text-xs">
              <span className="text-muted flex items-center gap-1.5">
                <Clock className="size-3.5" />
                {language === 'vi' ? 'Lần tưới gần nhất:' : 'Last watered:'}
              </span>
              <span className="font-semibold text-ink">
                {new Date(status.lastIrrigationStartedAtUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })} ({status.lastIrrigationDurationSeconds ?? 0}s)
              </span>
            </div>
          )}
        </section>

        {/* Automatic Rules Summary & List */}
        <section className="panel space-y-4">
          <div className="flex items-center justify-between border-b border-line pb-4">
            <div className="flex items-center gap-2.5">
              <span className="flex size-9 items-center justify-center rounded-xl bg-cyan-500/10 text-cyan-600 dark:text-cyan-400">
                <Sliders className="size-5" />
              </span>
              <div>
                <h2 className="text-base font-bold text-ink">
                  {language === 'vi' ? 'Quy tắc tự động' : 'Automatic Rules'}
                </h2>
                <p className="text-xs text-muted">
                  {language === 'vi' ? 'Cấu hình quy tắc cho đánh giá mô phỏng' : 'Configure rules for simulated evaluation'}
                </p>
              </div>
            </div>

            <button
              type="button"
              onClick={() => openRuleEditor()}
              className="inline-flex items-center gap-1.5 rounded-xl bg-primary/10 hover:bg-primary/20 text-primary text-xs font-semibold px-3 py-2 transition-colors"
            >
              <Plus className="size-3.5" />
              <span>{language === 'vi' ? 'Thêm quy tắc mô phỏng' : 'Add simulation rule'}</span>
            </button>
          </div>

          {rules.length === 0 ? (
            <div className="py-8 text-center text-xs text-muted">
              {language === 'vi'
                ? 'Chưa có quy tắc tự động nào được thiết lập cho thiết bị này.'
                : 'No automatic rules configured for this device.'}
            </div>
          ) : (
            <div className="space-y-3">
              {rules.map((rule) => (
                <div
                  key={rule.id}
                  className="rounded-xl glass-panel-subtle p-3.5 flex items-center justify-between gap-3"
                >
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="text-sm font-bold text-ink">{rule.name}</span>
                      <Badge variant={rule.isEnabled ? 'success' : 'default'}>
                        {rule.isEnabled ? (language === 'vi' ? 'Đánh giá mô phỏng: bật' : 'Simulation evaluation: on') : (language === 'vi' ? 'Tắt' : 'Disabled')}
                      </Badge>
                    </div>
                    <p className="text-xs text-muted mt-1">
                      {language === 'vi'
                        ? `Dry-run xem xét tưới khi độ ẩm < ${rule.moistureThreshold}% (mục tiêu ${rule.targetMoisture}%), giới hạn giả lập ${rule.maxDurationSeconds}s`
                        : `Dry-run considers watering below ${rule.moistureThreshold}% (target ${rule.targetMoisture}%), simulated limit ${rule.maxDurationSeconds}s`}
                    </p>
                    <p className="mt-1 text-[11px] text-muted">
                      {language === 'vi' ? `Nghỉ tối thiểu ${rule.minIntervalMinutes} phút. Cấu hình này chỉ áp dụng đánh giá dry-run.` : `Minimum cooldown ${rule.minIntervalMinutes} minutes. This setting is evaluated in dry-run only.`}
                    </p>
                  </div>

                  <div className="flex items-center gap-2">
                    <button type="button" onClick={() => openRuleEditor(rule)} className="rounded-lg border border-line px-2.5 py-1.5 text-xs font-semibold text-ink hover:bg-surface-hover">
                      {language === 'vi' ? 'Sửa' : 'Edit'}
                    </button>
                    <button type="button" aria-label={`Delete simulation ${rule.name}`} onClick={() => handleDeleteRule(rule)} className="rounded-lg border border-line p-1.5 text-muted hover:text-rose-600" title={language === 'vi' ? 'Xóa cấu hình mô phỏng' : 'Delete simulation rule'}>
                      <Trash2 className="size-4" />
                    </button>
                    <button
                      type="button"
                      aria-label={`${rule.isEnabled ? 'Disable' : 'Enable'} dry-run ${rule.name}`}
                      onClick={() => handleToggleRule(rule.id, rule.isEnabled)}
                      className={`relative inline-flex h-6 w-11 shrink-0 cursor-pointer rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none ${
                        rule.isEnabled ? 'bg-primary' : 'bg-slate-300 dark:bg-slate-700'
                      }`}
                    >
                      <span className={`pointer-events-none inline-block size-5 transform rounded-full bg-white shadow-lg ring-0 transition duration-200 ease-in-out ${rule.isEnabled ? 'translate-x-5' : 'translate-x-0'}`} />
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}
          <p className="text-[11px] text-muted" role="note">
            {language === 'vi'
              ? 'Trạng thái bật/tắt chỉ lưu cấu hình rule; không chứng minh evaluator worker đang chạy. Chế độ hiện tại không điều khiển thiết bị.'
              : 'The enabled flag stores rule configuration only; it does not prove an evaluator worker is running. This mode cannot control the device.'}
          </p>
        </section>
      </div>

      <section className="panel space-y-4" aria-labelledby="irrigation-evaluation-history-heading">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-line pb-4">
          <div>
            <h2 id="irrigation-evaluation-history-heading" className="text-base font-bold text-ink">
              {language === 'vi' ? 'Lịch sử đánh giá mô phỏng' : 'Dry-run evaluation history'}
            </h2>
            <p className="mt-1 text-xs text-muted">
              {language === 'vi' ? 'Các quyết định và lý do của evaluator; không phải lịch sử bật bơm.' : 'Evaluator decisions and reasons; this is not a pump-operation history.'}
            </p>
          </div>
          <Badge variant="default">DRY-RUN</Badge>
        </div>

        {evaluationHistoryError ? (
          <p role="status" className="rounded-lg bg-amber-50 p-3 text-xs text-amber-800">
            {language === 'vi' ? 'Chưa tải được lịch sử đánh giá. Phần cấu hình quy tắc vẫn khả dụng.' : 'Evaluation history could not be loaded. Rule configuration remains available.'}
          </p>
        ) : !evaluationHistory?.items.length ? (
          <p className="py-5 text-center text-xs text-muted">
            {language === 'vi' ? 'Chưa có bản ghi đánh giá mô phỏng.' : 'No dry-run evaluation records yet.'}
          </p>
        ) : (
          <>
            <ul className="space-y-3">
              {evaluationHistory.items.map((evaluation) => (
                <li key={evaluation.id} className="rounded-xl border border-line bg-canvas p-3.5" data-testid="irrigation-evaluation-row">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <Badge variant={evaluation.decision === 'Blocked' ? 'warning' : 'default'}>{evaluation.decision}</Badge>
                      <Badge variant={evaluation.isDryRun ? 'default' : 'danger'}>{evaluation.isDryRun ? 'DRY-RUN' : (language === 'vi' ? 'Ngoài dry-run' : 'Not dry-run')}</Badge>
                      <span className="text-[11px] text-muted">{new Date(evaluation.evaluatedAtUtc).toLocaleString()}</span>
                    </div>
                    <span className="text-[11px] font-semibold text-muted">
                      {evaluation.commandCreated
                        ? (language === 'vi' ? 'Cảnh báo: bản ghi báo đã tạo command' : 'Warning: record reports a command')
                        : (language === 'vi' ? 'Không tạo command' : 'No command created')}
                    </span>
                  </div>
                  <div className="mt-2 flex flex-wrap gap-2 text-xs text-muted">
                    <span>{language === 'vi' ? 'Độ ẩm đất:' : 'Soil:'} {evaluation.soilMoisture == null ? (language === 'vi' ? 'Chưa có dữ liệu' : 'No data') : `${evaluation.soilMoisture}%`}</span>
                    <span>{language === 'vi' ? 'Nước:' : 'Water:'} {evaluation.waterLevel == null ? (language === 'vi' ? 'Chưa có dữ liệu' : 'No data') : evaluation.waterLevel >= 100 ? (language === 'vi' ? 'Đủ nước' : 'Sufficient') : (language === 'vi' ? 'Thiếu nước' : 'Low')}</span>
                  </div>
                  <p className="mt-2 text-xs text-ink">
                    {language === 'vi' ? 'Lý do:' : 'Reasons:'} {evaluation.reasonCodes?.length ? evaluation.reasonCodes.join(', ') : (language === 'vi' ? 'Không có mã lý do' : 'No reason codes')}
                  </p>
                </li>
              ))}
            </ul>
            <div className="flex items-center justify-between text-xs text-muted">
              <span>{evaluationHistory.totalCount} {language === 'vi' ? 'lần đánh giá' : 'evaluations'} · {evaluationHistory.pageIndex}/{Math.max(evaluationHistory.totalPages, 1)}</span>
              <div className="flex gap-2">
                <button type="button" disabled={!evaluationHistory.hasPreviousPage} onClick={() => setEvaluationPage((page) => Math.max(1, page - 1))} className="rounded-lg border border-line px-3 py-1.5 disabled:opacity-40">
                  {language === 'vi' ? 'Trước' : 'Previous'}
                </button>
                <button type="button" disabled={!evaluationHistory.hasNextPage} onClick={() => setEvaluationPage((page) => page + 1)} className="rounded-lg border border-line px-3 py-1.5 disabled:opacity-40">
                  {language === 'vi' ? 'Sau' : 'Next'}
                </button>
              </div>
            </div>
          </>
        )}
      </section>

      {/* Manual stop confirmation. This queues a request and is not an emergency cutoff. */}
      {!controlsDisabled && isStopModalOpen && activeManualSession && (
        <div className="fixed inset-0 z-50 flex items-center justify-center glass-modal-backdrop p-4">
          <div className="w-full max-w-md rounded-2xl glass-modal p-6">
            <div className="flex size-12 items-center justify-center rounded-2xl bg-rose-500/10 text-rose-600 mb-4">
              <AlertTriangle className="size-6" />
            </div>
            <h3 className="text-lg font-bold text-ink">
              {language === 'vi' ? 'Gửi yêu cầu dừng phiên tưới?' : 'Queue a stop request?'}
            </h3>
            <p className="mt-2 text-xs leading-relaxed text-muted">
              {language === 'vi'
                ? 'Backend sẽ xếp hàng yêu cầu dừng cho phiên này. Phản hồi API hoặc ACK không chứng minh bơm vật lý đã dừng; không dùng chức năng này như ngắt khẩn cấp.'
                : 'The backend will queue a stop request for this session. An API response or ACK does not prove the physical pump stopped; this is not an emergency cutoff.'}
            </p>
            <div className="mt-6 flex justify-end gap-3">
              <button
                type="button"
                onClick={() => setIsStopModalOpen(false)}
                className="glass-button-secondary rounded-xl px-4 py-2.5 text-xs font-semibold text-ink"
              >
                {language === 'vi' ? 'Hủy bỏ' : 'Cancel'}
              </button>
              <button
                type="button"
                disabled={!canRequestManualIrrigation(controlsDisabled, isDeviceOnline) || isActionLoading}
                onClick={handleManualStopConfirmed}
                className="rounded-xl bg-rose-600 hover:bg-rose-700 text-white px-4 py-2.5 text-xs font-semibold shadow-sm"
              >
                {language === 'vi' ? 'Xác nhận yêu cầu dừng' : 'Confirm stop request'}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Add Rule Modal */}
      {isAddRuleOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center glass-modal-backdrop p-4">
          <div className="w-full max-w-lg rounded-2xl glass-modal p-6">
            <div className="flex items-center justify-between border-b border-line pb-4">
              <h3 className="text-base font-bold text-ink">
                {language === 'vi' ? (editingRule ? 'Sửa cấu hình mô phỏng' : 'Tạo cấu hình mô phỏng') : (editingRule ? 'Edit simulation rule' : 'Create simulation rule')}
              </h3>
              <button onClick={() => setIsAddRuleOpen(false)} className="text-muted hover:text-ink">
                <X className="size-5" />
              </button>
            </div>

            <form onSubmit={handleCreateRule} className="mt-4 space-y-4">
              <div>
                <label className="block text-xs font-semibold text-muted mb-1">
                  {language === 'vi' ? 'Tên quy tắc' : 'Rule Name'}
                </label>
                <input
                  type="text"
                  required
                  placeholder={language === 'vi' ? 'Ví dụ: Tưới hoa hồng sáng' : 'E.g., Morning Rose Watering'}
                  value={newRule.name}
                  onChange={(e) => setNewRule({ ...newRule, name: e.target.value })}
                  className="w-full rounded-xl glass-input px-3.5 py-2.5 text-sm font-medium text-ink"
                />
              </div>

              <div className="grid grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold text-muted mb-1">
                    {language === 'vi' ? 'Ngưỡng ẩm kích hoạt (%)' : 'Threshold (%)'}
                  </label>
                  <input
                    type="number"
                    min="1"
                    max="99"
                    required
                    value={newRule.moistureThreshold}
                    onChange={(e) => setNewRule({ ...newRule, moistureThreshold: Number(e.target.value) })}
                    className="w-full rounded-xl glass-input px-3.5 py-2.5 text-sm font-medium text-ink"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-muted mb-1">
                    {language === 'vi' ? 'Độ ẩm mục tiêu (%)' : 'Target (%)'}
                  </label>
                  <input
                    type="number"
                    min="1"
                    max="100"
                    required
                    value={newRule.targetMoisture}
                    onChange={(e) => setNewRule({ ...newRule, targetMoisture: Number(e.target.value) })}
                    className="w-full rounded-xl glass-input px-3.5 py-2.5 text-sm font-medium text-ink"
                  />
                </div>
              </div>

              <div className="grid grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold text-muted mb-1">
                    {language === 'vi' ? 'Khoảng cách giữa 2 lần (phút)' : 'Min Interval (min)'}
                  </label>
                  <input
                    type="number"
                    min="10"
                    max="1440"
                    required
                    value={newRule.minIntervalMinutes}
                    onChange={(e) => setNewRule({ ...newRule, minIntervalMinutes: Number(e.target.value) })}
                    className="w-full rounded-xl glass-input px-3.5 py-2.5 text-sm font-medium text-ink"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-muted mb-1">
                    {language === 'vi' ? 'Thời gian bơm tối đa (giây)' : 'Max Duration (sec)'}
                  </label>
                  <input
                    type="number"
                    min="5"
                    max="180"
                    required
                    value={newRule.maxDurationSeconds}
                    onChange={(e) => setNewRule({ ...newRule, maxDurationSeconds: Number(e.target.value) })}
                    className="w-full rounded-xl glass-input px-3.5 py-2.5 text-sm font-medium text-ink"
                  />
                </div>
              </div>

              <div className="mt-6 flex justify-end gap-3 pt-2">
                <button
                  type="button"
                  onClick={() => setIsAddRuleOpen(false)}
                  className="glass-button-secondary rounded-xl px-4 py-2.5 text-xs font-semibold text-ink"
                >
                  {language === 'vi' ? 'Hủy' : 'Cancel'}
                </button>
                <button
                  type="submit"
                  disabled={isActionLoading}
                  className="rounded-xl bg-primary hover:bg-primary-hover text-white px-5 py-2.5 text-xs font-semibold shadow-sm"
                >
                  {language === 'vi' ? 'Lưu cấu hình' : 'Save configuration'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
