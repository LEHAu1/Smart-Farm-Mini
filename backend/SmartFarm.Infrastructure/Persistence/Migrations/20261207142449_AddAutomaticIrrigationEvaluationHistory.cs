using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddAutomaticIrrigationEvaluationHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IrrigationEvaluationHistory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EvaluatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                BucketStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Decision = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ReasonCodesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                SoilMoisture = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                SoilMoistureAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                WaterLevel = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                WaterLevelAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                IsDryRun = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                CommandCreated = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IrrigationEvaluationHistory", x => x.Id);
                table.CheckConstraint("CK_IrrEvalHistory_DryRunOnly", "[IsDryRun] = 1 AND [CommandCreated] = 0");
                table.ForeignKey(
                    name: "FK_IrrigationEvaluationHistory_Devices_DeviceId",
                    column: x => x.DeviceId,
                    principalTable: "Devices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_IrrigationEvaluationHistory_IrrigationRules_RuleId",
                    column: x => x.RuleId,
                    principalTable: "IrrigationRules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IrrEvalHistory_Device_EvaluatedAt",
            table: "IrrigationEvaluationHistory",
            columns: new[] { "DeviceId", "EvaluatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_IrrEvalHistory_Rule_Bucket",
            table: "IrrigationEvaluationHistory",
            columns: new[] { "RuleId", "BucketStartUtc" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "IrrigationEvaluationHistory");
    }
}
