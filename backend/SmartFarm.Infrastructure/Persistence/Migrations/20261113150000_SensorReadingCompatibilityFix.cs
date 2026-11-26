using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations;

public partial class SensorReadingCompatibilityFix : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.SensorReadings', N'MessageId') IS NULL
                ALTER TABLE [dbo].[SensorReadings] ADD [MessageId] uniqueidentifier NULL;

            IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SensorReadings_Devices_DeviceId')
                ALTER TABLE [dbo].[SensorReadings] DROP CONSTRAINT [FK_SensorReadings_Devices_DeviceId];

            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SensorReadings_Devices_DeviceId')
                ALTER TABLE [dbo].[SensorReadings] ADD CONSTRAINT [FK_SensorReadings_Devices_DeviceId]
                    FOREIGN KEY ([DeviceId]) REFERENCES [dbo].[Devices] ([Id]) ON DELETE NO ACTION;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SensorReadings_MessageId_SensorType' AND object_id = OBJECT_ID(N'[dbo].[SensorReadings]'))
                CREATE UNIQUE NONCLUSTERED INDEX [IX_SensorReadings_MessageId_SensorType]
                    ON [dbo].[SensorReadings] ([MessageId], [SensorType])
                    WHERE [MessageId] IS NOT NULL;

            IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SensorReadings_ReceivedAfterRecorded')
                ALTER TABLE [dbo].[SensorReadings] ADD CONSTRAINT [CK_SensorReadings_ReceivedAfterRecorded]
                    CHECK ([ReceivedAtUtc] >= [RecordedAtUtc]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_SensorReadings_ReceivedAfterRecorded",
            table: "SensorReadings");

        migrationBuilder.DropIndex(
            name: "IX_SensorReadings_MessageId_SensorType",
            table: "SensorReadings");

        migrationBuilder.DropForeignKey(
            name: "FK_SensorReadings_Devices_DeviceId",
            table: "SensorReadings");

        migrationBuilder.DropColumn(
            name: "MessageId",
            table: "SensorReadings");

        migrationBuilder.AddForeignKey(
            name: "FK_SensorReadings_Devices_DeviceId",
            table: "SensorReadings",
            column: "DeviceId",
            principalTable: "Devices",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
