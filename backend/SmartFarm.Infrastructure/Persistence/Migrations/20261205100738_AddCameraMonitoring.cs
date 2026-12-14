using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFarm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCameraMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Devices_Id_OwnerId",
                table: "Devices",
                columns: new[] { "Id", "OwnerId" });

            migrationBuilder.CreateTable(
                name: "Cameras",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociatedDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ConnectionStatus = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)3),
                    LastSuccessfulContactUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LatestSnapshotAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cameras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cameras_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cameras_Devices_AssociatedDeviceId_OwnerId",
                        columns: x => new { x.AssociatedDeviceId, x.OwnerId },
                        principalTable: "Devices",
                        principalColumns: new[] { "Id", "OwnerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CameraSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CameraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageFileName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ByteLength = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CameraSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CameraSnapshots_Cameras_CameraId",
                        column: x => x.CameraId,
                        principalTable: "Cameras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cameras_AssociatedDevice_Owner",
                table: "Cameras",
                columns: new[] { "AssociatedDeviceId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Cameras_Owner_Created",
                table: "Cameras",
                columns: new[] { "OwnerId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CameraSnapshots_Camera_Created",
                table: "CameraSnapshots",
                columns: new[] { "CameraId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CameraSnapshots_StorageFileName",
                table: "CameraSnapshots",
                column: "StorageFileName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CameraSnapshots");

            migrationBuilder.DropTable(
                name: "Cameras");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Devices_Id_OwnerId",
                table: "Devices");
        }
    }
}
