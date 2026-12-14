using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Cấu hình Fluent API cho DeviceCommand.
    /// BUG-01 ĐÃ FIX: CommandCode KHÔNG có IsUnique() — đây là loại lệnh, không phải ID.
    /// </summary>
    public class DeviceCommandConfiguration : IEntityTypeConfiguration<DeviceCommand>
    {
        public void Configure(EntityTypeBuilder<DeviceCommand> builder)
        {
            builder.ToTable("DeviceCommands");

            builder.HasKey(c => c.Id);

            builder.Property(c => c.DeviceId)
                .IsRequired();

            // CommandCode — loại lệnh (ví dụ: START_PUMP), KHÔNG Unique
            builder.Property(c => c.CommandCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(c => c.Action)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(c => c.Payload);

            builder.Property(c => c.IdempotencyKey).HasMaxLength(64);
            builder.Property(c => c.IrrigationLogId);

            // Enum lưu TINYINT
            builder.Property(c => c.Status)
                .IsRequired()
                .HasConversion<byte>()
                .HasDefaultValue(CommandStatus.Pending);

            builder.Property(c => c.CreatedAtUtc)
                .IsRequired();

            builder.Property(c => c.ExpiresAtUtc)
                .IsRequired();

            builder.Property(c => c.DispatchLeaseOwnerId);

            builder.Property(c => c.DispatchLeaseUntilUtc);

            builder.Property(c => c.DispatchAttemptCount)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(c => c.AcknowledgedAtUtc);

            builder.Property(c => c.CompletedAtUtc);

            builder.Property(c => c.ErrorMessage)
                .HasMaxLength(1000);

            builder.HasOne<Device>()
                .WithMany()
                .HasForeignKey(c => c.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<IrrigationLog>()
                .WithMany()
                .HasForeignKey(c => c.IrrigationLogId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(c => new { c.DeviceId, c.IdempotencyKey })
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL")
                .HasDatabaseName("IX_DeviceCommands_DeviceId_IdempotencyKey");

            builder.HasIndex(c => new { c.IrrigationLogId, c.Action })
                .IsUnique()
                .HasFilter("[IrrigationLogId] IS NOT NULL")
                .HasDatabaseName("IX_DeviceCommands_IrrigationLog_Action");

            // Index tra lệnh đang Pending của thiết bị
            builder.HasIndex(c => new { c.DeviceId, c.Status })
                .HasDatabaseName("IX_DevCmds_DeviceId_Status");

            // Supports per-command lease acquisition while scanning pending commands.
            builder.HasIndex(c => new { c.DeviceId, c.Status, c.DispatchLeaseUntilUtc, c.CreatedAtUtc })
                .HasDatabaseName("IX_DevCmds_DispatchLease");

            // Filtered index cho cleanup lệnh cũ Completed/Failed
            builder.HasIndex(c => c.CreatedAtUtc)
                .HasFilter("[Status] IN (3, 4)")
                .HasDatabaseName("IX_DevCmds_CreatedAt_Done");

            // CHECK constraint
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_DevCmds_Status", "[Status] BETWEEN 1 AND 4");
            });
        }
    }
}
