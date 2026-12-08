using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddTelemetryAlertResolutionAndActiveIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "ResolutionType",
            table: "Alerts",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ConditionRecoveredAtUtc",
            table: "Alerts",
            type: "datetimeoffset",
            nullable: true);

        // Do not delete or rewrite existing alerts. If historical duplicate active
        // rows exist, stop and require explicit data review before creating the guard.
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1
                FROM [dbo].[Alerts]
                WHERE [IsResolved] = 0
                GROUP BY [DeviceId], [AlertCode]
                HAVING COUNT_BIG(*) > 1
            )
            BEGIN
                ;THROW 51000, 'Cannot create active-alert uniqueness index: duplicate unresolved DeviceId/AlertCode rows require review.', 1;
            END;
            """);

        migrationBuilder.CreateIndex(
            name: "UX_Alerts_Active_DeviceId_AlertCode",
            table: "Alerts",
            columns: new[] { "DeviceId", "AlertCode" },
            unique: true,
            filter: "[IsResolved] = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "UX_Alerts_Active_DeviceId_AlertCode",
            table: "Alerts");

        migrationBuilder.DropColumn(name: "ResolutionType", table: "Alerts");
        migrationBuilder.DropColumn(name: "ConditionRecoveredAtUtc", table: "Alerts");
    }
}
