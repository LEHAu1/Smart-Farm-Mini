using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Identity;

namespace SmartFarm.Infrastructure.Persistence.Configurations;

public sealed class CameraConfiguration : IEntityTypeConfiguration<Camera>
{
    public void Configure(EntityTypeBuilder<Camera> builder)
    {
        builder.ToTable("Cameras");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ProviderKey).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ConnectionStatus).HasConversion<byte>().HasDefaultValue(SmartFarm.Domain.Enums.CameraConnectionStatus.Disabled);
        builder.Property(x => x.IsEnabled).HasDefaultValue(false);
        builder.Property(x => x.IsDeleted).HasDefaultValue(false);
        builder.HasIndex(x => new { x.OwnerId, x.CreatedAtUtc, x.Id }).HasDatabaseName("IX_Cameras_Owner_Created");
        builder.HasIndex(x => new { x.AssociatedDeviceId, x.OwnerId }).HasDatabaseName("IX_Cameras_AssociatedDevice_Owner");
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Device>().WithMany().HasForeignKey(x => new { x.AssociatedDeviceId, x.OwnerId }).HasPrincipalKey(x => new { x.Id, x.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class CameraSnapshotConfiguration : IEntityTypeConfiguration<CameraSnapshot>
{
    public void Configure(EntityTypeBuilder<CameraSnapshot> builder)
    {
        builder.ToTable("CameraSnapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StorageFileName).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ByteLength).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.CaptureSource)
            .HasConversion(
                value => value == CameraSnapshotCaptureSource.ScreenCapture ? "SCREEN_CAPTURE" : "PROVIDER_CAPTURE",
                value => value == "SCREEN_CAPTURE" ? CameraSnapshotCaptureSource.ScreenCapture : CameraSnapshotCaptureSource.ProviderCapture)
            .HasMaxLength(32).HasDefaultValue(CameraSnapshotCaptureSource.ProviderCapture).IsRequired();
        builder.HasIndex(x => new { x.CameraId, x.CreatedAtUtc, x.Id }).HasDatabaseName("IX_CameraSnapshots_Camera_Created");
        builder.HasIndex(x => x.StorageFileName).IsUnique().HasDatabaseName("IX_CameraSnapshots_StorageFileName");
        builder.HasOne<Camera>().WithMany().HasForeignKey(x => x.CameraId).OnDelete(DeleteBehavior.Restrict);
    }
}
