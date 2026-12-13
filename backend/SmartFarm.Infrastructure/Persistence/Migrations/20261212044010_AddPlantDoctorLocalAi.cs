using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantDoctorLocalAi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlantProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Species = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Variety = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CareNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PreferredTemperatureMinC = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    PreferredTemperatureMaxC = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    PreferredHumidityMinPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    PreferredHumidityMaxPercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantProfiles", x => x.Id);
                    table.UniqueConstraint("AK_PlantProfiles_Id_OwnerId", x => new { x.Id, x.OwnerId });
                    table.ForeignKey(
                        name: "FK_PlantProfiles_Devices_DeviceId_OwnerId",
                        columns: x => new { x.DeviceId, x.OwnerId },
                        principalTable: "Devices",
                        principalColumns: new[] { "Id", "OwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantDoctorAlerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Severity = table.Column<byte>(type: "tinyint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Evidence = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ObservedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantDoctorAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlantDoctorAlerts_PlantProfiles_ProfileId_OwnerId",
                        columns: x => new { x.ProfileId, x.OwnerId },
                        principalTable: "PlantProfiles",
                        principalColumns: new[] { "Id", "OwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantDoctorChatMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<byte>(type: "tinyint", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SourceIdsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsUncertain = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantDoctorChatMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlantDoctorChatMessages_PlantProfiles_ProfileId_OwnerId",
                        columns: x => new { x.ProfileId, x.OwnerId },
                        principalTable: "PlantProfiles",
                        principalColumns: new[] { "Id", "OwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantDoctorScans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CameraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mode = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    BlurVariance = table.Column<double>(type: "float(12)", precision: 12, scale: 3, nullable: false),
                    Brightness = table.Column<double>(type: "float(7)", precision: 7, scale: 3, nullable: false),
                    ChangeScore = table.Column<double>(type: "float(7)", precision: 7, scale: 5, nullable: false),
                    Confidence = table.Column<double>(type: "float(7)", precision: 7, scale: 5, nullable: true),
                    ImageWidth = table.Column<int>(type: "int", nullable: false),
                    ImageHeight = table.Column<int>(type: "int", nullable: false),
                    ImageQualityCode = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsUncertain = table.Column<bool>(type: "bit", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ObservationsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    RecommendationsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    SourceIdsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TelemetryJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    ModelTag = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PromptRevision = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DurationMs = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantDoctorScans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlantDoctorScans_CameraSnapshots_SnapshotId",
                        column: x => x.SnapshotId,
                        principalTable: "CameraSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantDoctorScans_PlantProfiles_ProfileId_OwnerId",
                        columns: x => new { x.ProfileId, x.OwnerId },
                        principalTable: "PlantProfiles",
                        principalColumns: new[] { "Id", "OwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorAlerts_ActiveRule",
                table: "PlantDoctorAlerts",
                columns: new[] { "OwnerId", "ProfileId", "RuleCode", "ResolvedAtUtc" },
                unique: true,
                filter: "[ResolvedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorAlerts_Owner_Profile_Time",
                table: "PlantDoctorAlerts",
                columns: new[] { "OwnerId", "ProfileId", "ObservedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorAlerts_ProfileId_OwnerId",
                table: "PlantDoctorAlerts",
                columns: new[] { "ProfileId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorChat_Owner_Profile_Time",
                table: "PlantDoctorChatMessages",
                columns: new[] { "OwnerId", "ProfileId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorChatMessages_ProfileId_OwnerId",
                table: "PlantDoctorChatMessages",
                columns: new[] { "ProfileId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorScans_Owner_Profile_Created",
                table: "PlantDoctorScans",
                columns: new[] { "OwnerId", "ProfileId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorScans_ProfileId_OwnerId",
                table: "PlantDoctorScans",
                columns: new[] { "ProfileId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantDoctorScans_SnapshotId",
                table: "PlantDoctorScans",
                column: "SnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantProfiles_DeviceId_OwnerId",
                table: "PlantProfiles",
                columns: new[] { "DeviceId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlantProfiles_Owner_Created",
                table: "PlantProfiles",
                columns: new[] { "OwnerId", "CreatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlantDoctorAlerts");

            migrationBuilder.DropTable(
                name: "PlantDoctorChatMessages");

            migrationBuilder.DropTable(
                name: "PlantDoctorScans");

            migrationBuilder.DropTable(
                name: "PlantProfiles");
        }
    }
}
