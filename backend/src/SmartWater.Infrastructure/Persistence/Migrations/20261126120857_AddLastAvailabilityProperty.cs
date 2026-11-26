using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartWater.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLastAvailabilityProperty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProcessedMessages_DeviceId_MessageType",
                table: "ProcessedMessages");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastAvailabilityReportedAt",
                table: "Devices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedMessages_DeviceId_ZoneId_MessageType",
                table: "ProcessedMessages",
                columns: new[] { "DeviceId", "ZoneId", "MessageType" });

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedMessages_ZoneId",
                table: "ProcessedMessages",
                column: "ZoneId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessedMessages_Zones_ZoneId",
                table: "ProcessedMessages",
                column: "ZoneId",
                principalTable: "Zones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProcessedMessages_Zones_ZoneId",
                table: "ProcessedMessages");

            migrationBuilder.DropIndex(
                name: "IX_ProcessedMessages_DeviceId_ZoneId_MessageType",
                table: "ProcessedMessages");

            migrationBuilder.DropIndex(
                name: "IX_ProcessedMessages_ZoneId",
                table: "ProcessedMessages");

            migrationBuilder.DropColumn(
                name: "LastAvailabilityReportedAt",
                table: "Devices");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedMessages_DeviceId_MessageType",
                table: "ProcessedMessages",
                columns: new[] { "DeviceId", "MessageType" });
        }
    }
}
