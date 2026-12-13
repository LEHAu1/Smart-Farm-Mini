import { useCallback, useEffect, useState } from 'react';
import { apiClient } from '../services/api-client';
import type { DeviceDto } from '../types/device';

type Page<T> = { items: T[] };
type Profile = { id: string; deviceId: string; name: string; species: string; variety?: string | null; careNotes?: string | null; preferredTemperatureMinC?: number | null; preferredTemperatureMaxC?: number | null; preferredHumidityMinPercent?: number | null; preferredHumidityMaxPercent?: number | null };
type Camera = { id: string; associatedDeviceId?: string | null; displayName: string };
type Snapshot = { id: string; cameraId: string; createdAtUtc: string };
type Scan = { id: string; status: number; confidence?: number | null; uncertain: boolean; summary: string; observations: string[]; recommendations: string[]; sources: { id: string; title: string; url: string }[]; telemetry: { type: number; value: number; unit: string; recordedAtUtc: string }[]; imageQuality: { quality: string; blurVariance: number; brightness: number }; createdAtUtc: string };
type Alert = { id: string; ruleCode: string; severity: number; title: string; evidence: string; resolvedAtUtc?: string | null };
type ChatMessage = { id: string; role: string; content: string; uncertain: boolean; sources: { id: string; title: string; url: string }[] };
type DevicePage = Page<DeviceDto>;
const sensorLabel = (type: number) => ({ 1: 'SoilMoisture (hiệu chuẩn chưa xác minh)', 2: 'AirTemperature', 3: 'AirHumidity', 4: 'WaterTemperature', 5: 'WaterLevel (nhị phân)' }[type] ?? `Sensor ${type}`);

export default function PlantDoctorPage() {
  const [devices, setDevices] = useState<DeviceDto[]>([]);
  const [profiles, setProfiles] = useState<Profile[]>([]);
  const [cameras, setCameras] = useState<Camera[]>([]);
  const [snapshots, setSnapshots] = useState<Snapshot[]>([]);
  const [scans, setScans] = useState<Scan[]>([]);
  const [alerts, setAlerts] = useState<Alert[]>([]);
  const [chat, setChat] = useState<ChatMessage[]>([]);
  const [profileId, setProfileId] = useState('');
  const [cameraId, setCameraId] = useState('');
  const [snapshotId, setSnapshotId] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [profileName, setProfileName] = useState('');
  const [species, setSpecies] = useState('');
  const [careNotes, setCareNotes] = useState('');
  const [tempMin, setTempMin] = useState('');
  const [tempMax, setTempMax] = useState('');
  const [humidityMin, setHumidityMin] = useState('');
  const [humidityMax, setHumidityMax] = useState('');
  const [editName, setEditName] = useState('');
  const [editSpecies, setEditSpecies] = useState('');
  const [deviceId, setDeviceId] = useState('');
  const [question, setQuestion] = useState('');

  const loadProfiles = useCallback(async () => {
    const [profileResponse, deviceResponse, cameraResponse] = await Promise.all([
      apiClient.get<Profile[]>('/api/plant-doctor/profiles'),
      apiClient.get<DevicePage>('/api/Devices?pageNumber=1&pageSize=100'),
      apiClient.get<Page<Camera>>('/api/cameras?pageNumber=1&pageSize=100'),
    ]);
    setProfiles(profileResponse.data); setDevices(deviceResponse.data.items); setCameras(cameraResponse.data.items);
  }, []);

  const loadProfileData = useCallback(async (id: string) => {
    if (!id) return;
    const [scanResponse, alertResponse, chatResponse] = await Promise.all([
      apiClient.get<Scan[]>(`/api/plant-doctor/profiles/${id}/scans`),
      apiClient.get<Alert[]>(`/api/plant-doctor/profiles/${id}/alerts`),
      apiClient.get<ChatMessage[]>(`/api/plant-doctor/profiles/${id}/chat`),
    ]);
    setScans(scanResponse.data); setAlerts(alertResponse.data); setChat(chatResponse.data);
  }, []);

  useEffect(() => { loadProfiles().catch(() => setError('Không tải được hồ sơ cây.')); }, [loadProfiles]);
  useEffect(() => { loadProfileData(profileId).catch(() => setError('Không tải được lịch sử hồ sơ.')); }, [profileId, loadProfileData]);
  useEffect(() => {
    const selected = profiles.find(p => p.id === profileId);
    setEditName(selected?.name ?? ''); setEditSpecies(selected?.species ?? '');
  }, [profileId, profiles]);
  useEffect(() => {
    if (!cameraId) { setSnapshots([]); return; }
    apiClient.get<Page<Snapshot>>(`/api/cameras/${cameraId}/snapshots?pageNumber=1&pageSize=100`)
      .then(({ data }) => setSnapshots(data.items)).catch(() => setError('Không tải được snapshot của camera.'));
  }, [cameraId]);

  async function createProfile(event: React.FormEvent) {
    event.preventDefault(); setBusy(true); setError('');
    try {
      const parseRange = (value: string) => value.trim() === '' ? null : Number(value);
      const { data } = await apiClient.post<Profile>('/api/plant-doctor/profiles', { deviceId, profile: { name: profileName, species, variety: null, careNotes: careNotes || null, preferredTemperatureMinC: parseRange(tempMin), preferredTemperatureMaxC: parseRange(tempMax), preferredHumidityMinPercent: parseRange(humidityMin), preferredHumidityMaxPercent: parseRange(humidityMax) } });
      await loadProfiles(); setProfileId(data.id); setProfileName(''); setSpecies(''); setCareNotes('');
    } catch { setError('Không tạo được hồ sơ. Hãy kiểm tra thiết bị thuộc tài khoản hiện tại.'); }
    finally { setBusy(false); }
  }

  async function runScan(mode: 'Manual' | 'Smart') {
    if (!profileId || !cameraId || !snapshotId) return;
    setBusy(true); setError('');
    try {
      await apiClient.post(`/api/plant-doctor/profiles/${profileId}/cameras/${cameraId}/snapshots/${snapshotId}/scan?mode=${mode}`);
      await loadProfileData(profileId);
    } catch { setError('Quét thất bại. Kiểm tra snapshot, kết nối Ollama loopback hoặc chất lượng ảnh.'); }
    finally { setBusy(false); }
  }

  async function sendChat(event: React.FormEvent) {
    event.preventDefault(); if (!profileId || !question.trim()) return;
    setBusy(true); setError('');
    try { await apiClient.post(`/api/plant-doctor/profiles/${profileId}/chat`, { message: question }); setQuestion(''); await loadProfileData(profileId); }
    catch { setError('Plant Doctor chưa trả lời được. Phản hồi phải dựa trên nguồn cục bộ và có thể không chắc chắn.'); }
    finally { setBusy(false); }
  }

  async function updateProfile(event: React.FormEvent) {
    event.preventDefault(); if (!profileId) return;
    const selected = profiles.find(p => p.id === profileId); if (!selected) return;
    setBusy(true); setError('');
    try {
      await apiClient.put(`/api/plant-doctor/profiles/${profileId}`, { name: editName, species: editSpecies, variety: selected.variety ?? null, careNotes: selected.careNotes ?? null, preferredTemperatureMinC: selected.preferredTemperatureMinC ?? null, preferredTemperatureMaxC: selected.preferredTemperatureMaxC ?? null, preferredHumidityMinPercent: selected.preferredHumidityMinPercent ?? null, preferredHumidityMaxPercent: selected.preferredHumidityMaxPercent ?? null });
      await loadProfiles();
    } catch { setError('Không cập nhật được hồ sơ cây.'); }
    finally { setBusy(false); }
  }

  async function resolveAlert(id: string) { await apiClient.post(`/api/plant-doctor/alerts/${id}/resolve`); await loadProfileData(profileId); }

  return (
    <main className="mx-auto w-full max-w-6xl space-y-6 p-4 md:p-6" aria-labelledby="plant-doctor-title">
      <header><p className="text-xs font-semibold uppercase tracking-widest text-emerald-600">Local AI · OpenCV · telemetry rules</p><h1 id="plant-doctor-title" className="mt-1 text-2xl font-bold">Plant Doctor</h1><p className="mt-2 text-sm text-muted">Đánh giá hỗ trợ tham khảo, chạy cục bộ. AI có thể sai; cần xác minh trước khi chăm sóc cây. Không có chức năng điều khiển bơm/relay.</p></header>
      {error && <div role="alert" className="rounded-lg border border-red-300 bg-red-50 p-3 text-sm text-red-900">{error}</div>}
      <section className="rounded-xl border border-line bg-surface/90 p-4 shadow-sm">
        <h2 className="font-semibold">Hồ sơ cây</h2>
        <form onSubmit={createProfile} className="mt-3 grid gap-3 sm:grid-cols-4">
          <input className="rounded border p-2" aria-label="Tên cây" placeholder="Tên cây" value={profileName} onChange={e => setProfileName(e.target.value)} required maxLength={80} />
          <input className="rounded border p-2" aria-label="Loài cây" placeholder="Loài / tên khoa học" value={species} onChange={e => setSpecies(e.target.value)} required maxLength={120} />
          <select className="rounded border p-2" aria-label="Thiết bị" value={deviceId} onChange={e => setDeviceId(e.target.value)} required><option value="">Chọn thiết bị</option>{devices.filter(d => d.isActive).map(d => <option key={d.id} value={d.id}>{d.name} · {d.deviceCode}</option>)}</select>
          <textarea className="rounded border p-2 sm:col-span-2" aria-label="Ghi chú chăm sóc" placeholder="Ghi chú chăm sóc (tùy chọn)" value={careNotes} onChange={e => setCareNotes(e.target.value)} maxLength={2000} />
          <input type="number" step="0.1" className="rounded border p-2" aria-label="Nhiệt độ tối thiểu" placeholder="Nhiệt độ min °C" value={tempMin} onChange={e => setTempMin(e.target.value)} />
          <input type="number" step="0.1" className="rounded border p-2" aria-label="Nhiệt độ tối đa" placeholder="Nhiệt độ max °C" value={tempMax} onChange={e => setTempMax(e.target.value)} />
          <input type="number" step="0.1" min="0" max="100" className="rounded border p-2" aria-label="Độ ẩm tối thiểu" placeholder="Độ ẩm min %" value={humidityMin} onChange={e => setHumidityMin(e.target.value)} />
          <input type="number" step="0.1" min="0" max="100" className="rounded border p-2" aria-label="Độ ẩm tối đa" placeholder="Độ ẩm max %" value={humidityMax} onChange={e => setHumidityMax(e.target.value)} />
          <button disabled={busy || !deviceId} className="rounded bg-emerald-700 px-3 py-2 font-semibold text-white disabled:opacity-50">Tạo hồ sơ</button>
        </form>
        <div className="mt-4 flex flex-wrap gap-2"><select className="rounded border p-2" aria-label="Hồ sơ cây" value={profileId} onChange={e => setProfileId(e.target.value)}><option value="">Chọn hồ sơ</option>{profiles.map(p => <option key={p.id} value={p.id}>{p.name} · {p.species}</option>)}</select>
          {profileId && <button className="rounded border px-3 py-2 text-sm" onClick={async () => { if (confirm('Ẩn hồ sơ này khỏi danh sách? Lịch sử vẫn được giữ.')) { await apiClient.delete(`/api/plant-doctor/profiles/${profileId}`); setProfileId(''); await loadProfiles(); } }}>Xóa hồ sơ (lưu lịch sử)</button>}</div>
        {profileId && <form onSubmit={updateProfile} className="mt-3 flex flex-wrap gap-2"><input className="rounded border p-2" aria-label="Sửa tên hồ sơ" value={editName} onChange={e => setEditName(e.target.value)} maxLength={80} required /><input className="rounded border p-2" aria-label="Sửa loài cây" value={editSpecies} onChange={e => setEditSpecies(e.target.value)} maxLength={120} required /><button disabled={busy} className="rounded border px-3 py-2 disabled:opacity-50">Lưu hồ sơ</button></form>}
      </section>
      {profileId && <>
        <section className="rounded-xl border border-line bg-surface/90 p-4"><h2 className="font-semibold">Ảnh cây</h2><p className="mt-1 text-xs text-muted">Chọn snapshot đã lưu qua camera có quyền truy cập. Ảnh được xử lý cục bộ trong backend.</p><div className="mt-3 flex flex-wrap gap-2">
          <select className="rounded border p-2" aria-label="Camera" value={cameraId} onChange={e => { setCameraId(e.target.value); setSnapshotId(''); }}><option value="">Chọn camera của thiết bị</option>{cameras.filter(c => c.associatedDeviceId === profiles.find(p => p.id === profileId)?.deviceId).map(c => <option key={c.id} value={c.id}>{c.displayName}</option>)}</select>
          <select className="rounded border p-2" aria-label="Snapshot" value={snapshotId} onChange={e => setSnapshotId(e.target.value)}><option value="">Chọn snapshot</option>{snapshots.map(s => <option key={s.id} value={s.id}>{new Date(s.createdAtUtc).toLocaleString()}</option>)}</select>
          <button disabled={busy || !snapshotId} onClick={() => runScan('Manual')} className="rounded bg-emerald-700 px-3 py-2 text-white disabled:opacity-50">Quét thủ công</button><button disabled={busy || !snapshotId} onClick={() => runScan('Smart')} className="rounded border px-3 py-2 disabled:opacity-50">Quét thông minh</button>
        </div></section>
        <section className="grid gap-5 lg:grid-cols-2"><div className="rounded-xl border border-line bg-surface/90 p-4"><h2 className="font-semibold">Lịch sử đánh giá</h2><div className="mt-3 space-y-3">{scans.length === 0 ? <p className="text-sm text-muted">Chưa có lần quét.</p> : scans.map(scan => <article key={scan.id} className="rounded-lg border p-3"><div className="flex justify-between gap-3"><strong>{scan.uncertain ? 'Chưa đủ bằng chứng' : `Trạng thái ${scan.status}`}</strong><time className="text-xs text-muted">{new Date(scan.createdAtUtc).toLocaleString()}</time></div><p className="mt-2 text-sm">{scan.summary}</p><p className="mt-1 text-xs text-muted">Chất lượng ảnh: {scan.imageQuality.quality} · blur variance {scan.imageQuality.blurVariance.toFixed(1)}{scan.confidence != null ? ` · confidence ${(scan.confidence * 100).toFixed(0)}%` : ''}</p>{scan.observations.length > 0 && <div className="mt-2"><strong className="text-xs">Quan sát</strong><ul className="list-disc pl-5 text-sm">{scan.observations.map((item, index) => <li key={index}>{item}</li>)}</ul></div>}{scan.recommendations.length > 0 && <div className="mt-2"><strong className="text-xs">Gợi ý tham khảo</strong><ul className="list-disc pl-5 text-sm">{scan.recommendations.map((item, index) => <li key={index}>{item}</li>)}</ul></div>}{scan.telemetry.map(t => <p key={`${t.type}-${t.recordedAtUtc}`} className="text-xs">{sensorLabel(t.type)}: {t.value} {t.unit} · {new Date(t.recordedAtUtc).toLocaleString()}</p>)}{scan.sources.map(s => <a key={s.id} className="mr-3 mt-2 inline-block text-xs text-emerald-700 underline" href={s.url} target="_blank" rel="noreferrer">{s.title}</a>)}</article>)}</div></div>
          <div className="rounded-xl border border-line bg-surface/90 p-4"><h2 className="font-semibold">Cảnh báo theo quy tắc</h2><div className="mt-3 space-y-2">{alerts.length === 0 ? <p className="text-sm text-muted">Chưa có cảnh báo.</p> : alerts.map(a => <article key={a.id} className="rounded-lg border p-3"><div className="flex items-center justify-between gap-2"><strong className="text-sm">{a.title}</strong>{!a.resolvedAtUtc && <button className="text-xs underline" onClick={() => resolveAlert(a.id)}>Đánh dấu đã xử lý</button>}</div><p className="mt-1 text-xs">{a.evidence}</p><p className="mt-1 text-xs text-muted">{a.ruleCode} · {a.resolvedAtUtc ? 'Đã xử lý' : 'Đang mở'}</p></article>)}</div></div></section>
        <section className="rounded-xl border border-line bg-surface/90 p-4"><h2 className="font-semibold">Hỏi Plant Doctor</h2><p className="mt-1 text-xs text-muted">Nội dung hội thoại được lưu trong lịch sử hồ sơ; câu trả lời trích nguồn tham khảo cục bộ.</p><div className="mt-3 space-y-3">{chat.map(m => <article key={m.id} className="rounded border p-3"><p className="text-xs font-semibold uppercase">{m.role === 'assistant' ? 'Plant Doctor' : 'Bạn'}{m.uncertain ? ' · Chưa chắc chắn' : ''}</p><p className="mt-1 whitespace-pre-wrap text-sm">{m.content}</p>{m.sources.map(s => <a key={s.id} className="mr-3 mt-2 inline-block text-xs text-emerald-700 underline" href={s.url} target="_blank" rel="noreferrer">{s.title}</a>)}</article>)}</div><form onSubmit={sendChat} className="mt-3 flex gap-2"><input className="min-w-0 flex-1 rounded border p-2" aria-label="Câu hỏi" value={question} onChange={e => setQuestion(e.target.value)} maxLength={1500} placeholder="Hỏi về quan sát và lịch sử cây…" /><button disabled={busy || !question.trim()} className="rounded bg-emerald-700 px-4 text-white disabled:opacity-50">Gửi</button></form></section>
      </>}
    </main>
  );
}
