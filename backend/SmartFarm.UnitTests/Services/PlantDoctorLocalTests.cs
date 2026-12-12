using System.Net;
using System.Text;
using OpenCvSharp;
using Microsoft.Extensions.Options;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.PlantDoctor;

namespace SmartFarm.UnitTests.Services;

public sealed class PlantDoctorLocalTests
{
    [Fact]
    public void ProfileRejectsInvalidOrPartialTemperatureRange()
    {
        var owner = Guid.NewGuid(); var device = Guid.NewGuid();
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantProfile(owner, device, "Fern", "Nephrolepis", null, null,
            20, null, null, null, DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantProfile(owner, device, "Fern", "Nephrolepis", null, null,
            20, 20, null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ProfileRejectsInvalidHumidityAndNonUtcTime()
    {
        var utc = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantProfile(Guid.NewGuid(), Guid.NewGuid(), "Fern", "Nephrolepis", null, null,
            null, null, -1, 100, utc));
        Assert.Throws<ArgumentException>(() => new PlantProfile(Guid.NewGuid(), Guid.NewGuid(), "Fern", "Nephrolepis", null, null,
            null, null, null, null, utc.ToOffset(TimeSpan.FromHours(7))));
    }

    [Fact]
    public void OpenCvQualityIsAHeuristicAndRejectsInvalidImageBytes()
    {
        var analyzer = new OpenCvPlantImageAnalyzer();
        using var image = new Mat(160, 160, MatType.CV_8UC3, Scalar.All(127));
        var rows = image.Rows; var cols = image.Cols;
        for (var y = 0; y < rows; y += 20)
            for (var x = 0; x < cols; x += 20)
                if (((x / 20) + (y / 20)) % 2 == 0) Cv2.Rectangle(image, new Rect(x, y, 20, 20), Scalar.All(230), -1);
        Cv2.ImEncode(".jpg", image, out var bytes);
        var result = analyzer.Analyze(bytes);
        Assert.Equal(160, result.Width); Assert.Equal(160, result.Height);
        Assert.InRange(result.Brightness, 0, 255); Assert.True(result.BlurVariance >= 0);
        Assert.Contains(result.Quality, new[] { "Usable", "LowSharpness", "TooDark", "TooBright" });
        Assert.ThrowsAny<Exception>(() => analyzer.Analyze([1, 2, 3, 4]));
    }

    [Fact]
    public void OpenCvChangeScoreIsBoundedAndDetectsDifferentFrames()
    {
        var analyzer = new OpenCvPlantImageAnalyzer();
        static byte[] Jpeg(byte shade)
        {
            using var mat = new Mat(128, 128, MatType.CV_8UC1, Scalar.All(shade));
            Cv2.ImEncode(".jpg", mat, out var bytes); return bytes;
        }
        Assert.Equal(0, analyzer.Compare(Jpeg(40), Jpeg(40)), 3);
        Assert.InRange(analyzer.Compare(Jpeg(20), Jpeg(220)), 0.7, 1);
    }

    [Fact]
    public void LocalKnowledgeRetrieverReturnsStableBoundedEvidence()
    {
        var retriever = new LocalPlantKnowledgeRetriever();
        var first = retriever.Retrieve("wilting watering plant", 8);
        var second = retriever.Retrieve("wilting watering plant", 8);
        Assert.Equal(4, first.Count); Assert.Equal(first.Select(x => x.Id), second.Select(x => x.Id));
        Assert.All(first, x => Assert.StartsWith("https://extension.", x.Url));
        Assert.Equal("psu-diagnosis", Assert.Single(retriever.Resolve(["psu-diagnosis"])).Id);
    }

    [Fact]
    public async Task OllamaAdapterAcceptsStructuredOutputGroundedInRetrievedSources()
    {
        const string content = "{\"summary\":\"The image is inconclusive.\",\"observations\":[\"Leaf edge is visible.\"],\"recommendations\":[\"Record progression.\"],\"confidence\":0.4,\"uncertain\":true,\"sourceIds\":[\"psu-diagnosis\"],\"telemetryEvidenceIds\":[\"sensor:2:123\"]}";
        var client = FakeClient(content);
        var model = CreateModel(client);
        var source = new PlantKnowledgeChunk("psu-diagnosis", "Plant diagnosis", "Gather evidence.", "https://extension.psu.edu/diagnosing-a-plant-problem-101");
        var telemetry = new PlantTelemetryEvidence("sensor:2:123", SmartFarm.Domain.Enums.SensorType.AirTemperature, 22, "°C", DateTimeOffset.UtcNow);
        var telemetryJson = "[{\"id\":\"sensor:2:123\",\"type\":2,\"value\":22,\"unit\":\"°C\",\"recordedAtUtc\":\"2026-12-12T00:00:00Z\"}]";
        var result = await model.ChatAsync("fern", telemetryJson, "What changed?", [source], CancellationToken.None);
        Assert.True(result.Uncertain); Assert.Equal("psu-diagnosis", Assert.Single(result.SourceIds));
        Assert.Equal(telemetry.Id, result.TelemetryEvidenceIds[0]);
    }

    [Fact]
    public async Task OllamaAdapterRejectsUnretrievedCitation()
    {
        const string content = "{\"summary\":\"Maybe.\",\"observations\":[],\"recommendations\":[],\"confidence\":0.2,\"uncertain\":true,\"sourceIds\":[\"made-up\"],\"telemetryEvidenceIds\":[]}";
        var model = CreateModel(FakeClient(content));
        await Assert.ThrowsAsync<LocalModelUnavailableException>(() => model.ChatAsync("fern", "", "question", [], CancellationToken.None));
    }

    [Fact]
    public async Task OllamaAdapterRejectsTelemetryCitationNotPresentInRequest()
    {
        const string content = "{\"summary\":\"Maybe.\",\"observations\":[],\"recommendations\":[],\"confidence\":0.2,\"uncertain\":true,\"sourceIds\":[],\"telemetryEvidenceIds\":[\"made-up\"]}";
        var model = CreateModel(FakeClient(content));
        await Assert.ThrowsAsync<LocalModelUnavailableException>(() => model.ChatAsync("fern", "[]", "question", [], CancellationToken.None));
    }

    [Fact]
    public async Task OllamaAdapterRejectsConfidentAssessmentWithoutEvidence()
    {
        const string content = "{\"summary\":\"Looks healthy.\",\"observations\":[],\"recommendations\":[],\"confidence\":0.9,\"uncertain\":false,\"sourceIds\":[],\"telemetryEvidenceIds\":[]}";
        var model = CreateModel(FakeClient(content));
        await Assert.ThrowsAsync<LocalModelUnavailableException>(() => model.ChatAsync("fern", "[]", "question", [], CancellationToken.None));
    }

    [Fact]
    public async Task OllamaAdapterRejectsConcurrentInferenceInsteadOfQueueingIt()
    {
        var handler = new BlockingStubHttpHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
        var model = CreateModel(client);
        var first = model.ChatAsync("fern", "[]", "first", [], CancellationToken.None);
        await handler.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<LocalModelUnavailableException>(() => model.ChatAsync("fern", "[]", "second", [], CancellationToken.None));
        handler.Complete();
        await first;
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public void OllamaAdapterRejectsRemoteEndpointConfiguration()
    {
        var client = FakeClient("{}"); client.BaseAddress = new Uri("https://example.test/");
        Assert.Throws<InvalidOperationException>(() => CreateModel(client));
    }

    [Fact]
    public void OllamaModelAllowsConfiguredLowMemoryTagButRejectsUnapprovedTags()
    {
        var selected = CreateModel(FakeClient("{}"), PlantDoctorModelOptions.LowMemoryModelTag);
        Assert.Equal(PlantDoctorModelOptions.LowMemoryModelTag, selected.ModelTag);

        Assert.Throws<InvalidOperationException>(() => CreateModel(FakeClient("{}"), "remote-model:latest"));
    }

    private static HttpClient FakeClient(string output) => new(new StubHttpHandler(output)) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
    private static OllamaLocalPlantModel CreateModel(HttpClient client, string? modelTag = null)
    {
        var options = Options.Create(new PlantDoctorModelOptions { ModelTag = modelTag ?? PlantDoctorModelOptions.DefaultModelTag });
        return new OllamaLocalPlantModel(client, options);
    }

    private sealed class StubHttpHandler(string output) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"message\":{\"content\":" + System.Text.Json.JsonSerializer.Serialize(output) + "}}", Encoding.UTF8, "application/json")
            });
    }

    private sealed class BlockingStubHttpHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource<HttpResponseMessage> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> RequestStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            RequestStarted.TrySetResult(true);
            return completion.Task;
        }

        public void Complete() => completion.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"message\":{\"content\":\"{\\\"summary\\\":\\\"ok\\\",\\\"observations\\\":[],\\\"recommendations\\\":[],\\\"confidence\\\":0.2,\\\"uncertain\\\":true,\\\"sourceIds\\\":[],\\\"telemetryEvidenceIds\\\":[]}\"}}", Encoding.UTF8, "application/json")
        });
    }
}
