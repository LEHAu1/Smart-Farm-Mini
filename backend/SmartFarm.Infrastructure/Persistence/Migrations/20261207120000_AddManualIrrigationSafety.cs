using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartFarm.Infrastructure.Persistence.Data;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SmartFarmDbContext))]
[Migration("20261207120000_AddManualIrrigationSafety")]
public sealed class AddManualIrrigationSafety : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "IdempotencyKey", table: "DeviceCommands", type: "nvarchar(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "IrrigationLogId", table: "DeviceCommands", type: "uniqueidentifier", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "DeviceReportedCompleted", table: "IrrigationLogs", type: "bit", nullable: false, defaultValue: false);

        migrationBuilder.DropIndex(name: "IX_IrrigRules_OneActivePerDevice", table: "IrrigationRules");
        migrationBuilder.AlterColumn<bool>(name: "IsEnabled", table: "IrrigationRules", type: "bit", nullable: false,
            defaultValue: false, oldClrType: typeof(bool), oldType: "bit", oldDefaultValue: true);
        migrationBuilder.CreateIndex(name: "IX_IrrigRules_OneActivePerDevice", table: "IrrigationRules",
            column: "DeviceId", unique: true, filter: "[IsEnabled] = 1");

        migrationBuilder.CreateIndex(name: "IX_DeviceCommands_DeviceId_IdempotencyKey", table: "DeviceCommands",
            columns: new[] { "DeviceId", "IdempotencyKey" }, unique: true, filter: "[IdempotencyKey] IS NOT NULL");
        migrationBuilder.CreateIndex(name: "IX_DeviceCommands_IrrigationLog_Action", table: "DeviceCommands",
            columns: new[] { "IrrigationLogId", "Action" }, unique: true, filter: "[IrrigationLogId] IS NOT NULL");
        migrationBuilder.CreateIndex(name: "IX_IrrigLogs_OneActiveSessionPerDevice", table: "IrrigationLogs",
            column: "DeviceId", unique: true, filter: "[Status] IN (1, 5, 6)");
        migrationBuilder.AddForeignKey(name: "FK_DeviceCommands_IrrigationLogs_IrrigationLogId", table: "DeviceCommands",
            column: "IrrigationLogId", principalTable: "IrrigationLogs", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_DeviceCommands_IrrigationLogs_IrrigationLogId", table: "DeviceCommands");
        migrationBuilder.DropIndex(name: "IX_DeviceCommands_DeviceId_IdempotencyKey", table: "DeviceCommands");
        migrationBuilder.DropIndex(name: "IX_DeviceCommands_IrrigationLog_Action", table: "DeviceCommands");
        migrationBuilder.DropIndex(name: "IX_IrrigLogs_OneActiveSessionPerDevice", table: "IrrigationLogs");
        migrationBuilder.DropColumn(name: "IdempotencyKey", table: "DeviceCommands");
        migrationBuilder.DropColumn(name: "IrrigationLogId", table: "DeviceCommands");
        migrationBuilder.DropColumn(name: "DeviceReportedCompleted", table: "IrrigationLogs");
        migrationBuilder.DropIndex(name: "IX_IrrigRules_OneActivePerDevice", table: "IrrigationRules");
        migrationBuilder.AlterColumn<bool>(name: "IsEnabled", table: "IrrigationRules", type: "bit", nullable: false,
            defaultValue: true, oldClrType: typeof(bool), oldType: "bit", oldDefaultValue: false);
        migrationBuilder.CreateIndex(name: "IX_IrrigRules_OneActivePerDevice", table: "IrrigationRules",
            column: "DeviceId", unique: true, filter: "[IsEnabled] = 1");
    }
}
