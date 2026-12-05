import { useEffect, useRef, useState } from 'react';
import { API_BASE_URL } from '../../config/api-base-url';
import { ACCESS_TOKEN_KEY } from '../../services/api-client';

const MAX_FRAME_BYTES = 2 * 1024 * 1024;

function findMarker(bytes: Uint8Array, first: number, second: number, from = 0) {
  for (let i = from; i + 1 < bytes.length; i += 1) {
    if (bytes[i] === first && bytes[i + 1] === second) return i;
  }
  return -1;
}

export interface MjpegLiveViewProps {
  cameraId: string;
  language: 'vi' | 'en';
}

/** Reads only bounded JPEG frames from the authenticated backend proxy. */
export default function MjpegLiveView({ cameraId, language }: MjpegLiveViewProps) {
  const [running, setRunning] = useState(false);
  const [frameUrl, setFrameUrl] = useState<string | null>(null);
  const [error, setError] = useState('');
  const lastUrl = useRef<string | null>(null);

  useEffect(() => {
    if (!running) return;
    const controller = new AbortController();
    let active = true;
    let reader: ReadableStreamDefaultReader<Uint8Array> | null = null;
    setError('');
    setFrameUrl(null);
    if (lastUrl.current) URL.revokeObjectURL(lastUrl.current);
    lastUrl.current = null;

    async function readFrames() {
      try {
        const token = sessionStorage.getItem(ACCESS_TOKEN_KEY);
        const response = await fetch(`${API_BASE_URL}/api/cameras/${encodeURIComponent(cameraId)}/stream`, {
          headers: token ? { Authorization: `Bearer ${token}` } : {},
          signal: controller.signal,
        });
        if (!response.ok || !response.body) throw new Error(language === 'vi' ? 'Không thể mở luồng camera.' : 'Could not open camera stream.');
        if (!response.headers.get('content-type')?.toLowerCase().includes('multipart/x-mixed-replace')) {
          throw new Error(language === 'vi' ? 'Camera không cung cấp luồng MJPEG.' : 'Camera did not provide an MJPEG stream.');
        }
        reader = response.body.getReader();
        let carry = new Uint8Array(0);
        while (active && !controller.signal.aborted) {
          const { done, value } = await reader.read();
          if (done) break;
          if (!value?.length) continue;
          const joined = new Uint8Array(carry.length + value.length);
          joined.set(carry); joined.set(value, carry.length); carry = joined;
          let start = findMarker(carry, 0xff, 0xd8);
          if (start < 0) {
            carry = carry.slice(Math.max(0, carry.length - 1));
            continue;
          }
          const end = findMarker(carry, 0xff, 0xd9, start + 2);
          if (end >= 0) {
            const jpeg = carry.slice(start, end + 2);
            const url = URL.createObjectURL(new Blob([jpeg], { type: 'image/jpeg' }));
            if (!active) { URL.revokeObjectURL(url); break; }
            if (lastUrl.current) URL.revokeObjectURL(lastUrl.current);
            lastUrl.current = url; setFrameUrl(url);
            carry = carry.slice(end + 2);
          } else if (carry.length - start > MAX_FRAME_BYTES) {
            throw new Error(language === 'vi' ? 'Khung hình vượt giới hạn cho phép.' : 'Camera frame exceeded the size limit.');
          } else {
            carry = carry.slice(start);
          }
        }
        if (active && !controller.signal.aborted) setError(language === 'vi' ? 'Luồng camera đã kết thúc.' : 'Camera stream ended.');
      } catch (cause) {
        if (active && !controller.signal.aborted) setError(cause instanceof Error ? cause.message : (language === 'vi' ? 'Lỗi luồng camera.' : 'Camera stream error.'));
      } finally {
        try { await reader?.cancel(); } catch { /* stream already closed */ }
      }
    }

    void readFrames();
    return () => {
      active = false;
      controller.abort();
      void reader?.cancel().catch(() => undefined);
      if (lastUrl.current) URL.revokeObjectURL(lastUrl.current);
      lastUrl.current = null;
    };
  }, [cameraId, language, running]);

  const stop = () => { setRunning(false); setFrameUrl(null); if (lastUrl.current) URL.revokeObjectURL(lastUrl.current); lastUrl.current = null; };

  return <section className="rounded-2xl border border-line bg-surface p-4" aria-label={language === 'vi' ? 'Xem trực tiếp camera' : 'Camera live view'}>
    <div className="flex flex-wrap items-center justify-between gap-3"><div><h2 className="font-semibold">{language === 'vi' ? 'Xem trực tiếp' : 'Live view'}</h2><p className="text-xs text-muted">{language === 'vi' ? 'Luồng được chuyển tiếp qua API có xác thực.' : 'Stream is proxied through the authenticated API.'}</p></div><button className="button" type="button" onClick={() => running ? stop() : setRunning(true)}>{running ? (language === 'vi' ? 'Dừng xem' : 'Stop viewing') : (language === 'vi' ? 'Bắt đầu xem' : 'Start viewing')}</button></div>
    <div className="mt-4 grid min-h-56 place-items-center overflow-hidden rounded-xl bg-slate-950 text-white">
      {frameUrl ? <img src={frameUrl} alt={language === 'vi' ? 'Hình ảnh camera trực tiếp' : 'Live camera image'} className="max-h-[65vh] w-full object-contain" /> : <p className="p-5 text-center text-sm text-slate-300">{error || (running ? (language === 'vi' ? 'Đang chờ khung hình…' : 'Waiting for a frame…') : (language === 'vi' ? 'Luồng đang dừng.' : 'Stream is stopped.'))}</p>}
    </div>
    {error && frameUrl && <p className="mt-2 text-sm text-amber-700" role="status">{error}</p>}
  </section>;
}
