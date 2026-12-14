import { afterEach, describe, expect, it, vi } from 'vitest';
import { cameraService } from './camera-service';

const { post } = vi.hoisted(() => ({ post: vi.fn() }));
vi.mock('./api-client', () => ({ apiClient: { get: vi.fn(), post, put: vi.fn(), delete: vi.fn() } }));

describe('camera screen capture upload', () => {
  afterEach(() => vi.clearAllMocks());

  it('sends the JPEG as multipart field image and overrides the JSON default', async () => {
    const responseDto = { id: 'snapshot-1', cameraId: 'cam-1', contentType: 'image/jpeg', byteLength: 7, createdAtUtc: '2026-12-08T00:00:00Z', captureSource: 'SCREEN_CAPTURE' };
    post.mockResolvedValue({ data: responseDto });
    const jpeg = new Blob(['jpegdata'], { type: 'image/jpeg' });

    await expect(cameraService.uploadScreenCapture('cam/1', jpeg)).resolves.toEqual(responseDto);

    expect(post).toHaveBeenCalledTimes(1);
    const [url, body, config] = post.mock.calls[0] as [string, FormData, { headers: Record<string, string> }];
    expect(url).toBe('/api/cameras/cam%2F1/snapshots/upload');
    expect(body).toBeInstanceOf(FormData);
    expect(body.get('image')).toBeInstanceOf(File);
    expect((body.get('image') as File).type).toBe('image/jpeg');
    expect(config.headers['Content-Type']).toBe('multipart/form-data');
    expect(config.headers['Content-Type']).not.toBe('application/json');
  });
});
