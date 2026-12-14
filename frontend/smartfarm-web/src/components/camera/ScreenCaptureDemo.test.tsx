// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import ScreenCaptureDemo from './ScreenCaptureDemo';

const { uploadScreenCapture } = vi.hoisted(() => ({ uploadScreenCapture: vi.fn() }));
vi.mock('../../services/camera-service', () => ({ cameraService: { uploadScreenCapture } }));

function makeTrack() {
  const listeners = new Map<string, EventListener>();
  return {
    stop: vi.fn(),
    addEventListener: vi.fn((name: string, listener: EventListener) => listeners.set(name, listener)),
    removeEventListener: vi.fn((name: string) => listeners.delete(name)),
    end: () => listeners.get('ended')?.(new Event('ended')),
  } as unknown as MediaStreamTrack & { end: () => void };
}

function makeStream(track = makeTrack()) {
  return { getTracks: () => [track], getVideoTracks: () => [track] } as unknown as MediaStream;
}

describe('ScreenCaptureDemo', () => {
  const originalMediaDevices = Object.getOwnPropertyDescriptor(navigator, 'mediaDevices');
  let getDisplayMedia: ReturnType<typeof vi.fn>;
  let track: MediaStreamTrack & { end: () => void };
  let drawImage: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    vi.clearAllMocks();
    track = makeTrack();
    getDisplayMedia = vi.fn().mockResolvedValue(makeStream(track));
    Object.defineProperty(navigator, 'mediaDevices', { configurable: true, value: { getDisplayMedia } });
    uploadScreenCapture.mockResolvedValue({ id: 'snapshot-1' });
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage } as unknown as CanvasRenderingContext2D);
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(callback => callback(new Blob(['jpeg-bytes'], { type: 'image/jpeg' })));
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
    if (originalMediaDevices) Object.defineProperty(navigator, 'mediaDevices', originalMediaDevices);
    else Reflect.deleteProperty(navigator, 'mediaDevices');
  });

  it('requests screen sharing only after the click, with audio disabled and a 12 fps hint', async () => {
    render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    expect(getDisplayMedia).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await waitFor(() => expect(getDisplayMedia).toHaveBeenCalledTimes(1));
    expect(getDisplayMedia).toHaveBeenCalledWith({ video: { frameRate: { ideal: 12, max: 15 } }, audio: false });
    expect(await screen.findByRole('button', { name: 'Chụp và tải ảnh demo' })).toBeTruthy();
    expect(screen.getByText('Nguồn chia sẻ màn hình — Chế độ demo')).toBeTruthy();
    expect(screen.getByText(/không phải camera ESP32/)).toBeTruthy();
  });

  it('shows a pending permission state and ignores repeated picker clicks until the first resolves', async () => {
    let resolvePicker!: (stream: MediaStream) => void;
    getDisplayMedia.mockReturnValueOnce(new Promise<MediaStream>(resolve => { resolvePicker = resolve; }));
    render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    const pending = screen.getByRole('button', { name: 'Đang chờ quyền chia sẻ…' });
    expect(pending).toHaveProperty('disabled', true);
    fireEvent.click(pending);
    expect(getDisplayMedia).toHaveBeenCalledTimes(1);
    resolvePicker(makeStream(track));
    expect(await screen.findByRole('button', { name: 'Dừng chia sẻ' })).toBeTruthy();
  });

  it('captures JPEG and uploads only after an explicit capture click', async () => {
    render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    const video = await screen.findByLabelText('Bản xem trước màn hình được chia sẻ') as HTMLVideoElement;
    Object.defineProperties(video, {
      readyState: { configurable: true, value: HTMLMediaElement.HAVE_CURRENT_DATA },
      videoWidth: { configurable: true, value: 1280 },
      videoHeight: { configurable: true, value: 720 },
    });
    expect(uploadScreenCapture).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Chụp và tải ảnh demo' }));
    await waitFor(() => expect(uploadScreenCapture).toHaveBeenCalledTimes(1));
    const [id, blob] = uploadScreenCapture.mock.calls[0] as [string, Blob];
    expect(id).toBe('cam-1');
    expect(blob.type).toBe('image/jpeg');
    expect(await screen.findByText('Ảnh demo đã tải lên.')).toBeTruthy();
  });

  it('limits a high-resolution capture to a 1920px long edge while preserving aspect ratio', async () => {
    render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    const video = await screen.findByLabelText('Bản xem trước màn hình được chia sẻ') as HTMLVideoElement;
    Object.defineProperties(video, {
      readyState: { configurable: true, value: HTMLMediaElement.HAVE_CURRENT_DATA },
      videoWidth: { configurable: true, value: 3840 },
      videoHeight: { configurable: true, value: 2160 },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Chụp và tải ảnh demo' }));
    await waitFor(() => expect(uploadScreenCapture).toHaveBeenCalledTimes(1));
    expect(drawImage).toHaveBeenCalledWith(video, 0, 0, 1920, 1080);
  });

  it('stops tracks when the user stops sharing and when the source camera changes', async () => {
    const view = render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await screen.findByRole('button', { name: 'Dừng chia sẻ' });
    fireEvent.click(screen.getByRole('button', { name: 'Dừng chia sẻ' }));
    expect(track.stop).toHaveBeenCalledTimes(1);

    track = makeTrack();
    getDisplayMedia.mockResolvedValueOnce(makeStream(track));
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await screen.findByRole('button', { name: 'Dừng chia sẻ' });
    view.rerender(<ScreenCaptureDemo cameraId="cam-2" language="vi"/>);
    expect(track.stop).toHaveBeenCalledTimes(1);
  });

  it('keeps the active stream alive when the display language changes', async () => {
    const view = render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await screen.findByRole('button', { name: 'Dừng chia sẻ' });
    view.rerender(<ScreenCaptureDemo cameraId="cam-1" language="en"/>);
    expect(track.stop).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Stop sharing' })).toBeTruthy();
  });

  it('releases tracks on browser track-ended and component unmount', async () => {
    const view = render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await screen.findByRole('button', { name: 'Dừng chia sẻ' });
    track.end();
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(await screen.findByText('Chia sẻ màn hình đã kết thúc.')).toBeTruthy();

    track = makeTrack();
    getDisplayMedia.mockResolvedValueOnce(makeStream(track));
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    await screen.findByRole('button', { name: 'Dừng chia sẻ' });
    view.unmount();
    expect(track.stop).toHaveBeenCalledTimes(1);
  });

  it('shows cancellation errors without starting a stream', async () => {
    getDisplayMedia.mockRejectedValueOnce(new DOMException('cancelled', 'NotAllowedError'));
    render(<ScreenCaptureDemo cameraId="cam-1" language="vi"/>);
    fireEvent.click(screen.getByRole('button', { name: 'Chia sẻ màn hình' }));
    expect((await screen.findByRole('alert')).textContent).toContain('Bạn đã hủy hoặc từ chối chia sẻ màn hình.');
  });
});
