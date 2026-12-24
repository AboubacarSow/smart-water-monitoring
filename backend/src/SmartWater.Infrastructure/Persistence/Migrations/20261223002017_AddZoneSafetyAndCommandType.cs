using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartWater.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddZoneSafetyAndCommandType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActuatorStatus",
                table: "Valves",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeakStatus",
                table: "Valves",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RecoveryPending",
                table: "Valves",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ZoneState",
                table: "Valves",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "ValveCommands",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "SetState");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActuatorStatus",
                table: "Valves");

            migrationBuilder.DropColumn(
                name: "LeakStatus",
                table: "Valves");

            migrationBuilder.DropColumn(
                name: "RecoveryPending",
                table: "Valves");

            migrationBuilder.DropColumn(
                name: "ZoneState",
                table: "Valves");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "ValveCommands");
        }
    }
}
