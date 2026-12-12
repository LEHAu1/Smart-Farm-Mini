namespace SmartFarm.Domain.Entities;

public enum PlantDoctorChatRole : byte { User = 1, Assistant = 2 }

public sealed class PlantDoctorChatMessage
{
    private PlantDoctorChatMessage() { }
    public PlantDoctorChatMessage(Guid ownerId, Guid profileId, PlantDoctorChatRole role, string content,
        string sourceIdsJson, bool uncertain, DateTimeOffset createdAtUtc)
    {
        if (ownerId == Guid.Empty || profileId == Guid.Empty) throw new ArgumentException("Owner and profile are required.");
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        if (createdAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must be UTC.");
        if (string.IsNullOrWhiteSpace(content) || content.Length > 4000) throw new ArgumentException("Chat content is required and limited to 4000 characters.");
        if (sourceIdsJson.Length > 2000) throw new ArgumentException("Source list is too large.");
        Id = Guid.NewGuid(); OwnerId = ownerId; ProfileId = profileId; Role = role; Content = content.Trim(); SourceIdsJson = sourceIdsJson; IsUncertain = uncertain; CreatedAtUtc = createdAtUtc;
    }
    public Guid Id { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid ProfileId { get; private set; }
    public PlantDoctorChatRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string SourceIdsJson { get; private set; } = "[]";
    public bool IsUncertain { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
}
