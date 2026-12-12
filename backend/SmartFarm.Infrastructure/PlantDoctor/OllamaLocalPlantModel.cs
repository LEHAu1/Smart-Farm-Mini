using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartFarm.Application.PlantDoctor;

namespace SmartFarm.Infrastructure.PlantDoctor;

/// <summary>Qwen3-VL adapter pinned to Ollama loopback. No configurable remote endpoint, redirects, tools, or command path.</summary>
public sealed class OllamaLocalPlantModel : ILocalPlantModel
{
    public const string PromptRevision = "plant-doctor-v1";
    private static readonly Uri Endpoint = new("http://127.0.0.1:11434/api/chat");
    private static readonly SemaphoreSlim InferenceGate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { MaxDepth = 16 };
    private readonly HttpClient httpClient;

    public OllamaLocalPlantModel(HttpClient httpClient, IOptions<PlantDoctorModelOptions> options)
    {
        this.httpClient = httpClient;
        if (httpClient.BaseAddress != new Uri("http://127.0.0.1:11434/"))
            throw new InvalidOperationException("Plant Doctor local model must use the loopback Ollama endpoint.");

        ModelTag = options.Value.ModelTag;
        if (!PlantDoctorModelOptions.IsSupportedModelTag(ModelTag))
            throw new InvalidOperationException("Plant Doctor model tag is not in the supported local model allowlist.");
    }

    public string ModelTag { get; }

    public Task<PlantModelAssessment> AssessImageAsync(string profileContext, string telemetryContext,
        IReadOnlyList<PlantKnowledgeChunk> sources, ReadOnlyMemory<byte> jpeg, CancellationToken ct) =>
        SendAsync(profileContext, telemetryContext, "Assess only visible observations and evidence. Do not diagnose a disease as certain. If image or context is insufficient, set uncertain=true and explain limits.", sources, jpeg, ct);

    public Task<PlantModelAssessment> ChatAsync(string profileContext, string telemetryContext, string userMessage,
        IReadOnlyList<PlantKnowledgeChunk> sources, CancellationToken ct) =>
        SendAsync(profileContext, telemetryContext, "Answer the user's plant-care question conservatively. Ground factual claims in supplied source IDs or telemetry IDs. If unsupported, state uncertainty and ask for more evidence. Never give actuator or chemical-use commands.", sources, null, ct, userMessage);

    private async Task<PlantModelAssessment> SendAsync(string profile, string telemetry, string instruction,
        IReadOnlyList<PlantKnowledgeChunk> sources, ReadOnlyMemory<byte>? jpeg, CancellationToken ct, string? userMessage = null)
    {
        if (jpeg is { Length: > 5_242_880 }) throw new InvalidDataException("Image exceeds the local inference limit.");
        // Reject concurrent work instead of retaining an unbounded queue of image requests.
        if (!await InferenceGate.WaitAsync(0, ct)) throw new LocalModelUnavailableException("Local inference is busy. Retry later.");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var sourceBlock = string.Join("\n", sources.Select(s => $"[{s.Id}] {s.Title}: {s.Text}"));
            var content = $"Task: {instruction}\nPlant profile: {Clip(profile, 2000)}\nTelemetry evidence: {Clip(telemetry, 4000)}\nRetrieved local sources:\n{sourceBlock}\nUser message: {Clip(userMessage ?? string.Empty, 1500)}";
            // Base64 expansion happens only after the request has acquired the single inference slot.
            var user = new OllamaMessage("user", content, jpeg is null ? null : [Convert.ToBase64String(jpeg.Value.Span)]);
            var request = new OllamaRequest(ModelTag, false,
                [new OllamaMessage("system", "You are a cautious plant observation assistant, not a diagnostic authority. Return only the requested JSON schema. Do not invent measurements, citations, or species facts."), user],
                Schema, new OllamaOptions(4096, 512, 0.1));
            using var response = await httpClient.PostAsJsonAsync(Endpoint, request, JsonOptions, timeout.Token);
            if (!response.IsSuccessStatusCode) throw new LocalModelUnavailableException("Local model request failed.");
            await using var responseStream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var responseBytes = await ReadBoundedAsync(responseStream, 32_768, timeout.Token);
            var envelope = JsonSerializer.Deserialize<OllamaResponse>(responseBytes, JsonOptions);
            if (envelope?.Message?.Content is not { Length: > 0 and <= 12_000 } output) throw new LocalModelUnavailableException("Local model returned no usable output.");
            var result = JsonSerializer.Deserialize<PlantModelAssessment>(output, JsonOptions)
                ?? throw new LocalModelUnavailableException("Local model output did not match the expected structure.");
            Validate(result, sources, ParseTelemetryIds(telemetry));
            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new LocalModelUnavailableException("Local inference exceeded the 90 second limit.");
        }
        catch (JsonException)
        {
            throw new LocalModelUnavailableException("Local model returned invalid structured output.");
        }
        finally { InferenceGate.Release(); }
    }

    private static void Validate(PlantModelAssessment result, IReadOnlyList<PlantKnowledgeChunk> sources, IReadOnlySet<string> telemetryIds)
    {
        if (string.IsNullOrWhiteSpace(result.Summary) || result.Summary.Length > 1000 || result.Observations.Count > 8 || result.Recommendations.Count > 8 ||
            result.Observations.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 300) || result.Recommendations.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 300) ||
            !double.IsFinite(result.Confidence) || result.Confidence is < 0 or > 1 || result.SourceIds.Count > 4 || result.TelemetryEvidenceIds.Count > 12)
            throw new LocalModelUnavailableException("Local model output failed bounds validation.");
        var allowed = sources.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        if (result.SourceIds.Any(id => !allowed.Contains(id)) || result.SourceIds.Distinct(StringComparer.Ordinal).Count() != result.SourceIds.Count ||
            result.TelemetryEvidenceIds.Any(id => !telemetryIds.Contains(id)) ||
            result.TelemetryEvidenceIds.Distinct(StringComparer.Ordinal).Count() != result.TelemetryEvidenceIds.Count)
            throw new LocalModelUnavailableException("Local model cited evidence that was not supplied.");
        if (result.Confidence < 0.55 && !result.Uncertain)
            throw new LocalModelUnavailableException("Low confidence output must be explicitly marked uncertain.");
        if (!result.Uncertain && result.SourceIds.Count == 0 && result.TelemetryEvidenceIds.Count == 0)
            throw new LocalModelUnavailableException("A non-uncertain assessment must cite supplied evidence.");
    }

    private static IReadOnlySet<string> ParseTelemetryIds(string telemetryContext)
    {
        try
        {
            using var document = JsonDocument.Parse(telemetryContext);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetProperty("id").GetString()!)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
        }
        catch (JsonException) { return new HashSet<string>(StringComparer.Ordinal); }
    }

    private static string Clip(string? value, int max) => string.IsNullOrEmpty(value) ? string.Empty : value[..Math.Min(value.Length, max)];
    private static async Task<byte[]> ReadBoundedAsync(Stream stream, int limit, CancellationToken ct)
    {
        await using var output = new MemoryStream();
        var buffer = new byte[4096];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, ct);
            if (read == 0) return output.ToArray();
            if (output.Length + read > limit) throw new LocalModelUnavailableException("Local model response exceeded the size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }
    private static readonly object Schema = new
    {
        type = "object", additionalProperties = false,
        properties = new
        {
            summary = new { type = "string" }, observations = new { type = "array", items = new { type = "string" } },
            recommendations = new { type = "array", items = new { type = "string" } }, confidence = new { type = "number", minimum = 0, maximum = 1 },
            uncertain = new { type = "boolean" }, sourceIds = new { type = "array", items = new { type = "string" } },
            telemetryEvidenceIds = new { type = "array", items = new { type = "string" } }
        }, required = new[] { "summary", "observations", "recommendations", "confidence", "uncertain", "sourceIds", "telemetryEvidenceIds" }
    };
    private sealed record OllamaRequest(string Model, bool Stream, IReadOnlyList<OllamaMessage> Messages, object Format, OllamaOptions Options);
    private sealed record OllamaMessage(string Role, string Content, string[]? Images = null);
    private sealed record OllamaOptions([property: System.Text.Json.Serialization.JsonPropertyName("num_ctx")] int NumCtx,
        [property: System.Text.Json.Serialization.JsonPropertyName("num_predict")] int NumPredict,
        [property: System.Text.Json.Serialization.JsonPropertyName("temperature")] double Temperature);
    private sealed record OllamaResponse(OllamaResponseMessage? Message);
    private sealed record OllamaResponseMessage(string? Content);
}

public sealed class LocalModelUnavailableException(string message) : Exception(message);
