namespace SmartFarm.Infrastructure.PlantDoctor;

/// <summary>
/// Model tags may be selected locally, but the endpoint and accepted models remain constrained
/// to the Ollama loopback service and the supported Qwen3-VL variants.
/// </summary>
public sealed class PlantDoctorModelOptions
{
    public const string SectionName = "PlantDoctor:Ollama";
    public const string DefaultModelTag = "qwen3-vl:2b-instruct-q4_K_M";
    public const string LowMemoryModelTag = DefaultModelTag;
    public int KeepAliveSeconds { get; set; } = 120;

    public string ModelTag { get; set; } = DefaultModelTag;

    public static bool IsSupportedModelTag(string? modelTag) =>
        string.Equals(modelTag, DefaultModelTag, StringComparison.Ordinal) ||
        string.Equals(modelTag, LowMemoryModelTag, StringComparison.Ordinal);
}
