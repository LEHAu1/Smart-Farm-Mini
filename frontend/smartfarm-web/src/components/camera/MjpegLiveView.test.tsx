// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import MjpegLiveView from './MjpegLiveView';

vi.mock('../../config/api-base-url', () => ({ API_BASE_URL: 'http://localhost:5205' }));
vi.mock('../../services/api-client', () => ({ ACCESS_TOKEN_KEY: 'smartfarm_access_token' }));

afterEach(() => { cleanup(); vi.unstubAllGlobals(); sessionStorage.clear(); });

describe('authenticated MJPEG view', () => {
  it('reads bounded JPEG frames from the authenticated backend stream and stops on request', async () => {
    sessionStorage.setItem('smartfarm_access_token', 'test-access');
    const bytes = new Uint8Array([0xff, 0xd8, 0x01, 0x02, 0x03, 0xff, 0xd9]);
    const body = new ReadableStream<Uint8Array>({ start(controller) { controller.enqueue(bytes); controller.close(); } });
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true, body, headers: { get: () => 'multipart/x-mixed-replace; boundary=frame' },
    });
    vi.stubGlobal('fetch', fetchMock);
    const originalCreate = URL.createObjectURL;
    const originalRevoke = URL.revokeObjectURL;
    URL.createObjectURL = vi.fn(() => 'blob:frame');
    URL.revokeObjectURL = vi.fn();
    try {
      render(<MjpegLiveView cameraId="cam-1" language="vi" />);
      fireEvent.click(screen.getByRole('button', { name: 'Bắt đầu xem' }));
      expect(await screen.findByRole('img', { name: 'Hình ảnh camera trực tiếp' })).toHaveProperty('src', 'blob:frame');
      expect(fetchMock).toHaveBeenCalledWith('http://localhost:5205/api/cameras/cam-1/stream', expect.objectContaining({ headers: { Authorization: 'Bearer test-access' } }));
      fireEvent.click(screen.getByRole('button', { name: 'Dừng xem' }));
      expect(screen.queryByRole('img')).toBeNull();
      expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:frame');
    } finally { URL.createObjectURL = originalCreate; URL.revokeObjectURL = originalRevoke; }
  });

  it('rejects a response that is not a multipart stream', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true, body: new ReadableStream(), headers: { get: () => 'image/jpeg' } }));
    render(<MjpegLiveView cameraId="cam-1" language="vi" />);
    fireEvent.click(screen.getByRole('button', { name: 'Bắt đầu xem' }));
    await waitFor(() => expect(screen.getByText('Camera không cung cấp luồng MJPEG.')).toBeTruthy());
    expect(screen.queryByRole('img')).toBeNull();
  });
});
