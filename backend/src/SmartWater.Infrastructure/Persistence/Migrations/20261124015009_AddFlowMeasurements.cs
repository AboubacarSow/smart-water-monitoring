using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartWater.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFlowMeasurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FlowMeasurements",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ZoneId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlowRateLitersPerMinute = table.Column<double>(type: "double precision", nullable: false),
                    TotalVolumeLiters = table.Column<double>(type: "double precision", nullable: false),
                    MeasuredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FlowMeasurements", x => x.MessageId);
                    table.ForeignKey(
                        name: "FK_FlowMeasurements_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FlowMeasurements_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FlowMeasurements_DeviceId",
                table: "FlowMeasurements",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_FlowMeasurements_ZoneId",
                table: "FlowMeasurements",
                column: "ZoneId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FlowMeasurements");
        }
    }
}
