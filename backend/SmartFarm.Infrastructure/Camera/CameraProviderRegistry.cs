using System.Net;
using System.Net.Http.Headers;
using OpenCvSharp;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.Services;

namespace SmartFarm.Infrastructure.CameraIntegration;

public sealed class CameraProviderRegistry : ICameraProviderRegistry
{
    private readonly IReadOnlyDictionary<string, ICameraProvider> _providers;

    public CameraProviderRegistry(IOptions<CameraMonitoringOptions> options, IHttpClientFactory clients, IHostEnvironment environment)
    {
        var settings = options.Value;
        var configured = new Dictionary<string, ICameraProvider>(StringComparer.OrdinalIgnoreCase);
        if (settings.Enabled)
        {
            if (environment.IsEnvironment("Testing") && settings.EnableTestProvider)
                configured["synthetic-test"] = new SyntheticCameraTestProvider();
            var allowed = settings.AllowedPrivateCameraIpAddresses
                .Select(value => IPAddress.TryParse(value, out var ip) ? ip : null)
                .Where(ip => ip is not null).Cast<IPAddress>().ToHashSet();
            foreach (var (key, source) in settings.Providers)
            {
                if (!IsSafeSource(source, allowed)) continue;
                var descriptor = new CameraProviderDescriptor(key, source.DisplayName.Trim(), source.ProviderType.Trim(), true, true);
                configured[key] = new Esp32CamHttpProvider(descriptor, source, settings, clients.CreateClient("camera-monitoring"));
            }
        }
        _providers = configured;
    }

    public IReadOnlyList<CameraProviderDescriptor> ListConfigured() => _providers.Values.Select(x => x.Descriptor)
        .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();

    public bool TryGet(string providerKey, out ICameraProvider provider) => _providers.TryGetValue(providerKey, out provider!);

    private static bool IsSafeSource(CameraProviderSourceOptions source, HashSet<IPAddress> allowed)
    {
        if (string.IsNullOrWhiteSpace(source.DisplayName) || source.DisplayName.Length > 100 ||
            !string.Equals(source.ProviderType, "Esp32CamHttp", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(source.BaseAddress, UriKind.Absolute, out var uri) ||
            string.IsNullOrWhiteSpace(source.BearerToken) || source.BearerToken.Length < 32 ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            !IPAddress.TryParse(uri.Host, out var ip) || !IsPrivateIpv4(ip) || !allowed.Contains(ip) ||
            !IsSafeRelativePath(source.StatusPath) || !IsSafeRelativePath(source.SnapshotPath) || !IsSafeRelativePath(source.StreamPath))
            return false;
        return true;
    }

    private static bool IsPrivateIpv4(IPAddress ip)
    {
        if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }

    private static bool IsSafeRelativePath(string path) => !string.IsNullOrWhiteSpace(path) &&
        path.Length <= 120 && path.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '-' or '_') &&
        !path.Contains("..", StringComparison.Ordinal) && !Uri.TryCreate(path, UriKind.Absolute, out _) &&
        !path.StartsWith('/') && !path.StartsWith('\\');
}

internal sealed class Esp32CamHttpProvider : ICameraProvider
{
    private readonly Uri _baseAddress;
    private readonly CameraProviderSourceOptions _source;
    private readonly CameraMonitoringOptions _options;
    private readonly HttpClient _client;
    private readonly SemaphoreSlim _capacity;

    public Esp32CamHttpProvider(CameraProviderDescriptor descriptor, CameraProviderSourceOptions source, CameraMonitoringOptions options, HttpClient client)
    {
        Descriptor = descriptor;
        _source = source;
        _options = options;
        _baseAddress = new Uri(source.BaseAddress.EndsWith('/') ? source.BaseAddress : source.BaseAddress + "/", UriKind.Absolute);
        _client = client;
        _client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 1, 30));
        _capacity = new SemaphoreSlim(Math.Clamp(options.MaxConcurrentStreams, 1, 4));
    }

    public CameraProviderDescriptor Descriptor { get; }

    public async Task<CameraProviderStatus> CheckStatusAsync(CancellationToken cancellationToken)
    {
        await AcquireAsync(cancellationToken);
        try
        {
            using var request = CreateRequest(_source.StatusPath);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return new CameraProviderStatus(response.IsSuccessStatusCode, DateTimeOffset.UtcNow);
        }
        finally { _capacity.Release(); }
    }

    public async Task<CameraImage> CaptureSnapshotAsync(CancellationToken cancellationToken)
    {
        await AcquireAsync(cancellationToken);
        try
        {
            using var request = CreateRequest(_source.SnapshotPath);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) throw new CameraProviderException("Camera snapshot endpoint returned an error.");
            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
                throw new CameraProviderException("Camera did not return a JPEG image.");
            var bytes = await ReadBoundedAsync(await response.Content.ReadAsStreamAsync(cancellationToken), Math.Clamp(_options.MaxImageBytes, 1024, 5_242_880), cancellationToken);
            ValidateJpeg(bytes);
            return new CameraImage(new MemoryStream(bytes, writable: false), bytes.Length, "image/jpeg");
        }
        finally { _capacity.Release(); }
    }

    public async Task<CameraStreamLease> OpenStreamAsync(CancellationToken cancellationToken)
    {
        await AcquireAsync(cancellationToken);
        HttpResponseMessage? response = null;
        var leaseCreated = false;
        try
        {
            using var request = CreateRequest(_source.StreamPath);
            response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var contentTypeHeader = response.Content.Headers.ContentType;
            var mediaType = contentTypeHeader?.MediaType;
            if (!response.IsSuccessStatusCode || contentTypeHeader is null ||
                !(string.Equals(mediaType, "multipart/x-mixed-replace", StringComparison.OrdinalIgnoreCase) || string.Equals(mediaType, "video/x-motion-jpeg", StringComparison.OrdinalIgnoreCase)))
            {
                response.Dispose();
                throw new CameraProviderException("Camera stream endpoint is unavailable or returned an invalid content type.");
            }
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var lifetime = new ResponseLease(response, _capacity, TimeSpan.FromSeconds(Math.Clamp(_options.MaxStreamSeconds, 1, 600)));
            leaseCreated = true;
            return new CameraStreamLease(stream, contentTypeHeader!.ToString(), lifetime, lifetime.MaximumDurationToken);
        }
        catch
        {
            if (!leaseCreated)
            {
                response?.Dispose();
                _capacity.Release();
            }
            throw;
        }
    }

    private HttpRequestMessage CreateRequest(string relativePath)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_baseAddress, relativePath));
        if (!string.IsNullOrWhiteSpace(_source.BearerToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _source.BearerToken);
        request.Headers.Accept.ParseAdd(relativePath == _source.SnapshotPath ? "image/jpeg" : "*/*");
        return request;
    }

    private async Task AcquireAsync(CancellationToken cancellationToken)
    {
        if (!await _capacity.WaitAsync(TimeSpan.FromSeconds(Math.Clamp(_options.RequestTimeoutSeconds, 1, 30)), cancellationToken))
            throw new CameraProviderException("Camera is busy; try again shortly.");
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream input, long maxBytes, CancellationToken cancellationToken)
    {
        if (maxBytes is < 1024 or > 20_971_520) throw new CameraProviderException("Camera image size limit is invalid.");
        await using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (output.Length + read > maxBytes) throw new CameraProviderException("Camera image exceeds the configured size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        return output.ToArray();
    }

    private static void ValidateJpeg(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[^2] != 0xFF || bytes[^1] != 0xD9)
            throw new CameraProviderException("Camera returned invalid JPEG content.");
    }

    private sealed class ResponseLease(HttpResponseMessage response, SemaphoreSlim capacity, TimeSpan maxDuration) : IAsyncDisposable
    {
        private readonly CancellationTokenSource _timeout = new(maxDuration);
        public CancellationToken MaximumDurationToken => _timeout.Token;
        public ValueTask DisposeAsync()
        {
            _timeout.Cancel();
            _timeout.Dispose();
            response.Dispose();
            capacity.Release();
            return ValueTask.CompletedTask;
        }
    }
}

internal sealed class SyntheticCameraTestProvider : ICameraProvider
{
    private static readonly byte[] Jpeg = CreateLabeledJpeg();
    private const string Boundary = "smartfarm-synthetic-test-only";

    public CameraProviderDescriptor Descriptor { get; } = new("synthetic-test", "Synthetic camera (TEST ONLY)", "SyntheticTest", true, true);

    // Synthetic fixtures must never report a physical device as online.
    public Task<CameraProviderStatus> CheckStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new CameraProviderStatus(false, DateTimeOffset.UtcNow));

    public Task<CameraImage> CaptureSnapshotAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new CameraImage(new MemoryStream(Jpeg, writable: false), Jpeg.Length, "image/jpeg"));
    }

    public Task<CameraStreamLease> OpenStreamAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = System.Text.Encoding.ASCII.GetBytes($"--{Boundary}\r\nContent-Type: image/jpeg\r\nContent-Length: {Jpeg.Length}\r\n\r\n");
        var footer = System.Text.Encoding.ASCII.GetBytes($"\r\n--{Boundary}--\r\n");
        var body = new byte[header.Length + Jpeg.Length + footer.Length];
        Buffer.BlockCopy(header, 0, body, 0, header.Length);
        Buffer.BlockCopy(Jpeg, 0, body, header.Length, Jpeg.Length);
        Buffer.BlockCopy(footer, 0, body, header.Length + Jpeg.Length, footer.Length);
        var lifetime = new SyntheticLease();
        return Task.FromResult(new CameraStreamLease(new MemoryStream(body, writable: false), $"multipart/x-mixed-replace; boundary={Boundary}", lifetime, CancellationToken.None));
    }

    private static byte[] CreateLabeledJpeg()
    {
        // Deterministic synthetic plant illustration used only by the explicit Testing provider.
        // It is not a photograph and must never be used as evidence about a real plant.
        using var canvas = new Mat(512, 512, MatType.CV_8UC3, new Scalar(228, 240, 231));
        Cv2.Rectangle(canvas, new Point(0, 430), new Point(511, 511), new Scalar(125, 157, 119), -1);
        Cv2.Line(canvas, new Point(256, 420), new Point(258, 171), new Scalar(52, 105, 43), 13, LineTypes.AntiAlias);
        Cv2.Ellipse(canvas, new Point(188, 301), new Size(112, 42), -32, 0, 360, new Scalar(57, 139, 62), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(canvas, new Point(330, 273), new Size(103, 39), 27, 0, 360, new Scalar(72, 155, 66), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(canvas, new Point(205, 214), new Size(92, 36), -25, 0, 360, new Scalar(67, 151, 72), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(canvas, new Point(304, 190), new Size(80, 32), 28, 0, 360, new Scalar(79, 167, 76), -1, LineTypes.AntiAlias);
        Cv2.Line(canvas, new Point(116, 344), new Point(244, 265), new Scalar(177, 210, 144), 3, LineTypes.AntiAlias);
        Cv2.Line(canvas, new Point(262, 316), new Point(395, 245), new Scalar(183, 214, 148), 3, LineTypes.AntiAlias);
        Cv2.Line(canvas, new Point(139, 246), new Point(240, 212), new Scalar(183, 214, 148), 3, LineTypes.AntiAlias);
        Cv2.Line(canvas, new Point(263, 207), new Point(356, 174), new Scalar(187, 218, 151), 3, LineTypes.AntiAlias);
        Cv2.Rectangle(canvas, new Point(198, 419), new Point(317, 505), new Scalar(117, 91, 63), -1, LineTypes.AntiAlias);
        Cv2.Rectangle(canvas, new Point(188, 415), new Point(327, 434), new Scalar(147, 111, 73), -1, LineTypes.AntiAlias);
        Cv2.ImEncode(".jpg", canvas, out var image);
        var label = System.Text.Encoding.ASCII.GetBytes("SMART FARM SYNTHETIC TEST ONLY");
        var segment = new byte[label.Length + 4];
        segment[0] = 0xFF;
        segment[1] = 0xFE;
        segment[2] = (byte)((label.Length + 2) >> 8);
        segment[3] = (byte)(label.Length + 2);
        Buffer.BlockCopy(label, 0, segment, 4, label.Length);
        var result = new byte[image.Length + segment.Length];
        result[0] = image[0]; result[1] = image[1];
        Buffer.BlockCopy(segment, 0, result, 2, segment.Length);
        Buffer.BlockCopy(image, 2, result, 2 + segment.Length, image.Length - 2);
        return result;
    }

    private sealed class SyntheticLease : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
