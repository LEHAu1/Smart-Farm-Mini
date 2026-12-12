import { useCallback, useEffect, useRef, useState } from 'react';
import { Camera, MonitorUp, Square } from 'lucide-react';
import { cameraService } from '../../services/camera-service';

const MAX_UPLOAD_BYTES = 5 * 1024 * 1024;
const MAX_CAPTURE_EDGE = 1920;

export interface ScreenCaptureDemoProps {
  cameraId: string;
  language: 'vi' | 'en';
  onUploaded?: () => void;
}

function userFacingError(error: unknown, language: 'vi' | 'en') {
  const name = error instanceof DOMException ? error.name : '';
  if (name === 'NotAllowedError' || name === 'AbortError') {
    return language === 'vi' ? 'Bạn đã hủy hoặc từ chối chia sẻ màn hình.' : 'Screen sharing was cancelled or denied.';
  }
  if (name === 'NotFoundError') return language === 'vi' ? 'Không tìm thấy nguồn màn hình để chia sẻ.' : 'No screen source is available to share.';
  if (name === 'NotReadableError') return language === 'vi' ? 'Trình duyệt không thể đọc nguồn màn hình đã chọn.' : 'The browser could not read the selected screen source.';
  if (error instanceof Error && error.message) return error.message;
  return language === 'vi' ? 'Không thể chia sẻ màn hình.' : 'Could not share the screen.';
}

/** Explicit, local screen-share capture for demos. This is never a camera/device status signal. */
export default function ScreenCaptureDemo({ cameraId, language, onUploaded }: ScreenCaptureDemoProps) {
  const isVi = language === 'vi';
  const videoRef = useRef<HTMLVideoElement | null>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const aliveRef = useRef(true);
  const generationRef = useRef(0);
  const startingRef = useRef(false);
  const languageRef = useRef(language);
  languageRef.current = language;
  const trackEndedHandlerRef = useRef<EventListener | null>(null);
  const [supported, setSupported] = useState(true);
  const [starting, setStarting] = useState(false);
  const [sharing, setSharing] = useState(false);
  const [capturing, setCapturing] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const stopTracks = useCallback(() => {
    const stream = streamRef.current;
    streamRef.current = null;
    if (stream) {
      for (const track of stream.getTracks()) {
        if (trackEndedHandlerRef.current) track.removeEventListener('ended', trackEndedHandlerRef.current);
        track.stop();
      }
    }
    if (videoRef.current) videoRef.current.srcObject = null;
    setSharing(false);
  }, []);

  const handleTrackEnded = useCallback(() => {
    stopTracks();
    if (aliveRef.current) setMessage(languageRef.current === 'vi' ? 'Chia sẻ màn hình đã kết thúc.' : 'Screen sharing has ended.');
  }, [stopTracks]);
  trackEndedHandlerRef.current = handleTrackEnded;

  useEffect(() => {
    aliveRef.current = true;
    startingRef.current = false;
    setStarting(false);
    const generation = ++generationRef.current;
    const available = typeof navigator !== 'undefined' && !!navigator.mediaDevices?.getDisplayMedia;
    setSupported(available);
    return () => {
      aliveRef.current = false;
      startingRef.current = false;
      if (generationRef.current === generation) generationRef.current += 1;
      const stream = streamRef.current;
      streamRef.current = null;
      if (stream) {
        for (const track of stream.getTracks()) {
          if (trackEndedHandlerRef.current) track.removeEventListener('ended', trackEndedHandlerRef.current);
          track.stop();
        }
      }
    };
  }, [cameraId, handleTrackEnded]);

  const startSharing = async () => {
    setError('');
    setMessage('');
    if (startingRef.current) return;
    if (!navigator.mediaDevices?.getDisplayMedia) {
      setSupported(false);
      return;
    }
    const requestGeneration = generationRef.current;
    startingRef.current = true;
    setStarting(true);
    try {
      // Called only from the user's button click; audio is deliberately excluded.
      const stream = await navigator.mediaDevices.getDisplayMedia({
        video: { frameRate: { ideal: 12, max: 15 } },
        audio: false,
      });
      if (!aliveRef.current || generationRef.current !== requestGeneration) {
        stream.getTracks().forEach(track => track.stop());
        return;
      }
      streamRef.current = stream;
      const videoTrack = stream.getVideoTracks()[0];
      if (!videoTrack) {
        stream.getTracks().forEach(track => track.stop());
        streamRef.current = null;
        throw new Error(isVi ? 'Nguồn chia sẻ không có hình ảnh.' : 'The shared source has no video track.');
      }
      const endedHandler = trackEndedHandlerRef.current;
      if (endedHandler) videoTrack.addEventListener('ended', endedHandler);
      if (videoRef.current) {
        videoRef.current.srcObject = stream;
        try {
          const playResult = videoRef.current.play();
          if (playResult && typeof playResult.catch === 'function') await playResult.catch(() => undefined);
        } catch {
          // Some browsers need an additional user gesture before playback; the stream remains active.
        }
      }
      setSharing(true);
    } catch (cause) {
      if (aliveRef.current && generationRef.current === requestGeneration) setError(userFacingError(cause, languageRef.current));
    } finally {
      if (aliveRef.current && generationRef.current === requestGeneration) {
        startingRef.current = false;
        setStarting(false);
      }
    }
  };

  const captureAndUpload = async () => {
    const video = videoRef.current;
    if (!streamRef.current || !video || video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA) {
      setError(isVi ? 'Hãy chờ hình ảnh màn hình xuất hiện rồi chụp.' : 'Wait for the shared screen preview before capturing.');
      return;
    }
    setCapturing(true);
    setError('');
    setMessage('');
    try {
      const canvas = document.createElement('canvas');
      if (!video.videoWidth || !video.videoHeight) throw new Error(isVi ? 'Không đọc được kích thước hình ảnh.' : 'Could not read image dimensions.');
      const scale = Math.min(1, MAX_CAPTURE_EDGE / Math.max(video.videoWidth, video.videoHeight));
      canvas.width = Math.max(1, Math.round(video.videoWidth * scale));
      canvas.height = Math.max(1, Math.round(video.videoHeight * scale));
      const context = canvas.getContext('2d');
      if (!context) throw new Error(isVi ? 'Trình duyệt không hỗ trợ chụp ảnh.' : 'Canvas capture is not supported by this browser.');
      context.drawImage(video, 0, 0, canvas.width, canvas.height);
      const jpeg = await new Promise<Blob>((resolve, reject) => {
        canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error(isVi ? 'Không thể tạo ảnh JPEG.' : 'Could not create a JPEG image.')), 'image/jpeg', 0.86);
      });
      if (jpeg.type !== 'image/jpeg') throw new Error(isVi ? 'Ảnh chụp không phải JPEG.' : 'The captured image is not JPEG.');
      if (jpeg.size > MAX_UPLOAD_BYTES) throw new Error(isVi ? 'Ảnh vượt quá giới hạn 5 MiB.' : 'The image exceeds the 5 MiB limit.');
      await cameraService.uploadScreenCapture(cameraId, jpeg);
      if (aliveRef.current) {
        setMessage(isVi ? 'Ảnh demo đã tải lên.' : 'Demo capture uploaded.');
        onUploaded?.();
      }
    } catch (cause) {
      if (aliveRef.current) setError(userFacingError(cause, language));
    } finally {
      if (aliveRef.current) setCapturing(false);
    }
  };

  return <section className="rounded-2xl border border-dashed border-amber-300 bg-amber-50/70 p-4" aria-label={isVi ? 'Chụp màn hình demo' : 'Demo screen capture'}>
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div>
        <h2 className="flex items-center gap-2 font-semibold text-ink"><MonitorUp size={18}/>{isVi ? 'Nguồn chia sẻ màn hình — Chế độ demo' : 'Screen share source — Demo mode'}</h2>
        <p className="mt-1 max-w-3xl text-sm text-muted">{isVi ? 'Nguồn này do bạn chọn trong trình duyệt; không phải camera ESP32 và không làm thay đổi trạng thái trực tuyến của camera.' : 'This source is selected by you in the browser; it is not an ESP32 camera and does not change camera online status.'}</p>
      </div>
      <div className="flex flex-wrap gap-2">
        {!sharing ? <button type="button" className="button" disabled={!supported || starting} onClick={() => void startSharing()}><MonitorUp size={16}/>{starting ? (isVi ? 'Đang chờ quyền chia sẻ…' : 'Waiting for screen permission…') : (isVi ? 'Chia sẻ màn hình' : 'Share screen')}</button> : <>
          <button type="button" className="button" disabled={capturing} onClick={() => void captureAndUpload()}><Camera size={16}/>{capturing ? (isVi ? 'Đang tải ảnh…' : 'Uploading…') : (isVi ? 'Chụp và tải ảnh demo' : 'Capture and upload demo image')}</button>
          <button type="button" className="glass-button-secondary rounded-xl px-3 py-2 text-sm font-semibold" disabled={capturing} onClick={stopTracks}><Square size={15}/>{isVi ? 'Dừng chia sẻ' : 'Stop sharing'}</button>
        </>}
      </div>
    </div>
    {!supported && <p className="mt-3 text-sm text-amber-900" role="status">{isVi ? 'Trình duyệt này không hỗ trợ chia sẻ màn hình. Hãy dùng trình duyệt tương thích và HTTPS hoặc localhost.' : 'This browser does not support screen sharing. Use a compatible browser over HTTPS or localhost.'}</p>}
    {error && <p className="mt-3 text-sm text-red-800" role="alert">{error}</p>}
    {message && <p className="mt-3 text-sm text-emerald-800" role="status">{message}</p>}
    <div className="mt-4 grid min-h-48 place-items-center overflow-hidden rounded-xl bg-slate-950 text-white">
      <video ref={videoRef} muted playsInline className={`max-h-[60vh] w-full object-contain ${sharing ? '' : 'hidden'}`} aria-label={isVi ? 'Bản xem trước màn hình được chia sẻ' : 'Shared screen preview'} />
      {!sharing && <p className="p-5 text-center text-sm text-slate-300">{isVi ? 'Chưa chia sẻ màn hình. Nhấn nút để chọn nguồn.' : 'No screen is shared. Select a source to begin.'}</p>}
    </div>
  </section>;
}
