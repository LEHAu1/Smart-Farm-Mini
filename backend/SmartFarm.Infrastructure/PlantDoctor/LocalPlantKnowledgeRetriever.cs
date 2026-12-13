using SmartFarm.Application.PlantDoctor;

namespace SmartFarm.Infrastructure.PlantDoctor;

/// <summary>Small deterministic local RAG corpus; excerpts are original summaries grounded in public extension sources.</summary>
public sealed class LocalPlantKnowledgeRetriever : IPlantKnowledgeRetriever
{
    private static readonly PlantKnowledgeChunk[] Corpus =
    [
        new("psu-diagnosis", "Diagnosing plant problems", "Identify the plant and gather symptom progression, recent care, environment and distribution before drawing conclusions. A photograph alone can be insufficient; similar symptoms can have different causes.", "https://extension.psu.edu/diagnosing-a-plant-problem-101"),
        new("psu-overview", "Plant diagnostic process", "Plant diagnosis is evidence-based and may require combining visible symptoms with history and environmental context. When evidence is incomplete, collect more observations or consult a local extension diagnostic service.", "https://extension.psu.edu/overview-of-plant-diagnostics"),
        new("umn-watering", "Watering houseplants", "Watering frequency depends on plant, potting medium, container and environment. Check the growing medium and plant context rather than treating a single wilt observation as proof of underwatering.", "https://extension.umn.edu/garden-and-home/yard-and-garden/gardening-in-minnesota/watering-houseplants"),
        new("umn-light", "Indoor plant lighting", "Light needs differ among species and change with distance, season and window exposure. Record location and recent changes when evaluating growth or leaf symptoms.", "https://extension.umn.edu/garden-and-home/yard-and-garden/gardening-in-minnesota/lighting-for-indoor-plants")
    ];

    public IReadOnlyList<PlantKnowledgeChunk> Retrieve(string query, int take = 4)
    {
        var terms = (query ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToLowerInvariant()).Where(x => x.Length >= 3).Distinct().Take(32).ToArray();
        return Corpus.Select(chunk => new { Chunk = chunk, Score = terms.Sum(term =>
                (chunk.Title + " " + chunk.Text).ToLowerInvariant().Split(term, StringSplitOptions.None).Length - 1) })
            .OrderByDescending(x => x.Score).ThenBy(x => x.Chunk.Id, StringComparer.Ordinal).Take(Math.Clamp(take, 1, 4)).Select(x => x.Chunk).ToArray();
    }

    public IReadOnlyList<PlantKnowledgeChunk> Resolve(IReadOnlyCollection<string> sourceIds) =>
        Corpus.Where(chunk => sourceIds.Contains(chunk.Id, StringComparer.Ordinal)).ToArray();
}
