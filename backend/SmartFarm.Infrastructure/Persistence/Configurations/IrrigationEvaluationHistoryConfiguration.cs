using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFarm.Domain.Entities;

namespace SmartFarm.Infrastructure.Persistence.Configurations;

public sealed class IrrigationEvaluationHistoryConfiguration : IEntityTypeConfiguration<IrrigationEvaluationHistory>
{
    public void Configure(EntityTypeBuilder<IrrigationEvaluationHistory> builder)
    {
        builder.ToTable("IrrigationEvaluationHistory", table =>
        {
            table.HasCheckConstraint("CK_IrrEvalHistory_DryRunOnly", "[IsDryRun] = 1 AND [CommandCreated] = 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Decision).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReasonCodesJson).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SoilMoisture).HasPrecision(5, 2);
        builder.Property(x => x.WaterLevel).HasPrecision(5, 2);
        builder.Property(x => x.IsDryRun).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CommandCreated).IsRequired().HasDefaultValue(false);
        builder.HasOne<IrrigationRule>().WithMany().HasForeignKey(x => x.RuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Device>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.RuleId, x.BucketStartUtc }).IsUnique().HasDatabaseName("IX_IrrEvalHistory_Rule_Bucket");
        builder.HasIndex(x => new { x.DeviceId, x.EvaluatedAtUtc }).HasDatabaseName("IX_IrrEvalHistory_Device_EvaluatedAt");
    }
}
