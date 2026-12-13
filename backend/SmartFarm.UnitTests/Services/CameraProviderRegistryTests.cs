using System.Net;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using OpenCvSharp;
using SmartFarm.Application.Services;
using SmartFarm.Infrastructure.CameraIntegration;

namespace SmartFarm.UnitTests.Services;

public sealed class CameraProviderRegistryTests
{
    private const string LongBearerToken = "not-a-real-test-secret-value-32chars";

    [Fact]
    public void FeatureDisabledDoesNotRegisterOrContactConfiguredSources()
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
        {
            Enabled = false,
            AllowedPrivateCameraIpAddresses = ["192.168.1.10"],
            Providers = new Dictionary<string, CameraProviderSourceOptions> { ["shed"] = Source("192.168.1.10") }
        }), factory.Object, Environment("Development"));

        Assert.Empty(registry.ListConfigured());
        Assert.False(registry.TryGet("shed", out _));
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public void OnlyLiteralAllowlistedPrivateIpv4WithStrongOperatorTokenIsExposed()
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient("camera-monitoring")).Returns(() => new HttpClient(new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))));
        var sources = new Dictionary<string, CameraProviderSourceOptions>
        {
            ["yard"] = Source("192.168.1.10"),
            ["unlisted"] = Source("192.168.1.11"),
            ["public"] = Source("8.8.8.8"),
            ["loopback"] = Source("127.0.0.1"),
            ["link-local"] = Source("169.254.169.254"),
            ["dns"] = Source("camera.internal"),
            ["weak-token"] = Source("192.168.1.10", "short"),
            ["path-traversal"] = Source("192.168.1.10", streamPath: "../admin")
        };
        var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
        {
            Enabled = true,
            AllowedPrivateCameraIpAddresses = ["192.168.1.10"],
            Providers = sources
        }), factory.Object, Environment("Development"));

        var descriptors = registry.ListConfigured();
        var provider = Assert.Single(descriptors);
        Assert.Equal("yard", provider.ProviderKey);
        Assert.Equal("Esp32CamHttp", provider.ProviderType);
        Assert.True(provider.SupportsSnapshot);
        Assert.True(provider.SupportsStream);
        Assert.DoesNotContain(LongBearerToken, string.Join('|', provider.ProviderKey, provider.DisplayName, provider.ProviderType));
        Assert.True(registry.TryGet("yard", out _));
        Assert.False(registry.TryGet("public", out _));
    }

    [Fact]
    public async Task ProviderUsesOnlyConfiguredBearerAndDoesNotFollowRedirects()
    {
        HttpRequestMessage? observed = null;
        var handler = new RecordingHandler(request =>
        {
            observed = request;
            return new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("http://169.254.169.254/latest/meta-data/") } };
        });
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient("camera-monitoring")).Returns(new HttpClient(handler));
        var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
        {
            Enabled = true,
            AllowedPrivateCameraIpAddresses = ["192.168.1.10"],
            Providers = new Dictionary<string, CameraProviderSourceOptions> { ["yard"] = Source("192.168.1.10") }
        }), factory.Object, Environment("Development"));

        Assert.True(registry.TryGet("yard", out var provider));
        var status = await provider.CheckStatusAsync(CancellationToken.None);

        Assert.False(status.IsOnline);
        Assert.Equal("Bearer", observed?.Headers.Authorization?.Scheme);
        Assert.Equal(LongBearerToken, observed?.Headers.Authorization?.Parameter);
        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData("Testing", true, true)]
    [InlineData("Testing", false, false)]
    [InlineData("Development", true, false)]
    [InlineData("Production", true, false)]
    public void SyntheticProviderIsOnlyRegisteredInExplicitTestingEnvironment(string environmentName, bool enabled, bool expected)
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
        {
            Enabled = true,
            EnableTestProvider = enabled
        }), factory.Object, Environment(environmentName));

        var providers = registry.ListConfigured();
        if (expected)
        {
            var provider = Assert.Single(providers);
            Assert.Equal("synthetic-test", provider.ProviderKey);
            Assert.Equal("SyntheticTest", provider.ProviderType);
            Assert.StartsWith("Synthetic", provider.DisplayName, StringComparison.Ordinal);
            Assert.True(provider.SupportsSnapshot);
            Assert.True(provider.SupportsStream);
        }
        else
        {
            Assert.Empty(providers);
            Assert.False(registry.TryGet("synthetic-test", out _));
        }
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SyntheticProviderIsLabeledAndNeverReportsPhysicalCameraOnline()
    {
        var registry = new CameraProviderRegistry(Options.Create(new CameraMonitoringOptions
        {
            Enabled = true,
            EnableTestProvider = true
        }), new Mock<IHttpClientFactory>(MockBehavior.Strict).Object, Environment("Testing"));

        Assert.True(registry.TryGet("synthetic-test", out var provider));
        Assert.False((await provider.CheckStatusAsync(CancellationToken.None)).IsOnline);
        var snapshot = await provider.CaptureSnapshotAsync(CancellationToken.None);
        await using (snapshot.Content)
        using (var bytes = new MemoryStream())
        {
            await snapshot.Content.CopyToAsync(bytes);
            var imageBytes = bytes.ToArray();
            Assert.Contains("SMART FARM SYNTHETIC TEST ONLY", Encoding.ASCII.GetString(imageBytes), StringComparison.Ordinal);
            var quality = new SmartFarm.Infrastructure.PlantDoctor.OpenCvPlantImageAnalyzer().Analyze(imageBytes);
            Assert.Equal((512, 512), (quality.Width, quality.Height));
            Assert.Equal("Usable", quality.Quality);
        }
        var stream = await provider.OpenStreamAsync(CancellationToken.None);
        await using (stream.Lifetime)
        await using (stream.Content)
        using (var bytes = new MemoryStream())
        {
            await stream.Content.CopyToAsync(bytes);
            Assert.Contains("SMART FARM SYNTHETIC TEST ONLY", Encoding.ASCII.GetString(bytes.ToArray()), StringComparison.Ordinal);
            Assert.Contains("smartfarm-synthetic-test-only", stream.ContentType, StringComparison.Ordinal);
        }
    }

    private static CameraProviderSourceOptions Source(string address, string token = LongBearerToken, string streamPath = "stream") => new()
    {
        DisplayName = "Test camera",
        ProviderType = "Esp32CamHttp",
        BaseAddress = $"http://{address}/",
        BearerToken = token,
        StatusPath = "status",
        SnapshotPath = "capture",
        StreamPath = streamPath
    };

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(response(request));
        }
    }
}
