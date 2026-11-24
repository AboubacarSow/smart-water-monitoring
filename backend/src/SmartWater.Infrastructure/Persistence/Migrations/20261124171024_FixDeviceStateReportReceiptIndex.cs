using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartWater.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixDeviceStateReportReceiptIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeviceStateReportReceipts_DeviceId_ZoneId",
                table: "DeviceStateReportReceipts");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceStateReportReceipts_DeviceId_ZoneId",
                table: "DeviceStateReportReceipts",
                columns: new[] { "DeviceId", "ZoneId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeviceStateReportReceipts_DeviceId_ZoneId",
                table: "DeviceStateReportReceipts");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceStateReportReceipts_DeviceId_ZoneId",
                table: "DeviceStateReportReceipts",
                columns: new[] { "DeviceId", "ZoneId" },
                unique: true);
        }
    }
}
