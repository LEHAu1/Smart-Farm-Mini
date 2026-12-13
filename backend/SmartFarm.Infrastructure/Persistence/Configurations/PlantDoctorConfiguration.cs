using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFarm.Domain.Entities;

namespace SmartFarm.Infrastructure.Persistence.Configurations;

public sealed class PlantProfileConfiguration : IEntityTypeConfiguration<PlantProfile>
{
    public void Configure(EntityTypeBuilder<PlantProfile> b)
    {
        b.ToTable("PlantProfiles"); b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(80).IsRequired(); b.Property(x => x.Species).HasMaxLength(120).IsRequired();
        b.Property(x => x.Variety).HasMaxLength(80); b.Property(x => x.CareNotes).HasMaxLength(2000);
        b.Property(x => x.PreferredTemperatureMinC).HasPrecision(6, 2); b.Property(x => x.PreferredTemperatureMaxC).HasPrecision(6, 2);
        b.Property(x => x.PreferredHumidityMinPercent).HasPrecision(6, 2); b.Property(x => x.PreferredHumidityMaxPercent).HasPrecision(6, 2);
        b.Property(x => x.IsDeleted).HasDefaultValue(false);
        b.HasOne<Device>().WithMany().HasForeignKey(x => new { x.DeviceId, x.OwnerId }).HasPrincipalKey(x => new { x.Id, x.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OwnerId, x.CreatedAtUtc, x.Id }).HasDatabaseName("IX_PlantProfiles_Owner_Created");
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class PlantDoctorScanConfiguration : IEntityTypeConfiguration<PlantDoctorScan>
{
    public void Configure(EntityTypeBuilder<PlantDoctorScan> b)
    {
        b.ToTable("PlantDoctorScans"); b.HasKey(x => x.Id);
        b.Property(x => x.Mode).HasConversion<byte>(); b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.ImageQualityCode).HasMaxLength(24).IsRequired();
        b.Property(x => x.Summary).HasMaxLength(1000).IsRequired(); b.Property(x => x.ObservationsJson).HasMaxLength(8000).IsRequired();
        b.Property(x => x.RecommendationsJson).HasMaxLength(8000).IsRequired(); b.Property(x => x.SourceIdsJson).HasMaxLength(2000).IsRequired();
        b.Property(x => x.TelemetryJson).HasMaxLength(8000).IsRequired(); b.Property(x => x.ModelTag).HasMaxLength(100).IsRequired(); b.Property(x => x.PromptRevision).HasMaxLength(50).IsRequired();
        b.Property(x => x.BlurVariance).HasPrecision(12, 3); b.Property(x => x.Brightness).HasPrecision(7, 3); b.Property(x => x.ChangeScore).HasPrecision(7, 5); b.Property(x => x.Confidence).HasPrecision(7, 5);
        b.HasOne<PlantProfile>().WithMany().HasForeignKey(x => new { x.ProfileId, x.OwnerId }).HasPrincipalKey(x => new { x.Id, x.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CameraSnapshot>().WithMany().HasForeignKey(x => x.SnapshotId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OwnerId, x.ProfileId, x.CreatedAtUtc, x.Id }).HasDatabaseName("IX_PlantDoctorScans_Owner_Profile_Created");
    }
}

public sealed class PlantDoctorAlertConfiguration : IEntityTypeConfiguration<PlantDoctorAlert>
{
    public void Configure(EntityTypeBuilder<PlantDoctorAlert> b)
    {
        b.ToTable("PlantDoctorAlerts"); b.HasKey(x => x.Id); b.Property(x => x.RuleCode).HasMaxLength(60).IsRequired();
        b.Property(x => x.Severity).HasConversion<byte>(); b.Property(x => x.Title).HasMaxLength(160).IsRequired(); b.Property(x => x.Evidence).HasMaxLength(1000).IsRequired();
        b.HasOne<PlantProfile>().WithMany().HasForeignKey(x => new { x.ProfileId, x.OwnerId }).HasPrincipalKey(x => new { x.Id, x.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.IsResolved);
        b.HasIndex(x => new { x.OwnerId, x.ProfileId, x.ObservedAtUtc, x.Id }).HasDatabaseName("IX_PlantDoctorAlerts_Owner_Profile_Time");
        b.HasIndex(x => new { x.OwnerId, x.ProfileId, x.RuleCode, x.ResolvedAtUtc }).IsUnique().HasDatabaseName("IX_PlantDoctorAlerts_ActiveRule").HasFilter("[ResolvedAtUtc] IS NULL");
    }
}

public sealed class PlantDoctorChatMessageConfiguration : IEntityTypeConfiguration<PlantDoctorChatMessage>
{
    public void Configure(EntityTypeBuilder<PlantDoctorChatMessage> b)
    {
        b.ToTable("PlantDoctorChatMessages"); b.HasKey(x => x.Id); b.Property(x => x.Role).HasConversion<byte>();
        b.Property(x => x.Content).HasMaxLength(4000).IsRequired(); b.Property(x => x.SourceIdsJson).HasMaxLength(2000).IsRequired();
        b.HasOne<PlantProfile>().WithMany().HasForeignKey(x => new { x.ProfileId, x.OwnerId }).HasPrincipalKey(x => new { x.Id, x.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OwnerId, x.ProfileId, x.CreatedAtUtc, x.Id }).HasDatabaseName("IX_PlantDoctorChat_Owner_Profile_Time");
    }
}
