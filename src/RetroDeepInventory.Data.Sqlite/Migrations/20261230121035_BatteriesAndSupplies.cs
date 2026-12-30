using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class BatteriesAndSupplies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Battery",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BatteryCount",
                table: "HardwareItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasSupply",
                table: "HardwareItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SupplyConnector",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplyReference",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplyVoltage",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Battery",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "BatteryCount",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "HasSupply",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "SupplyConnector",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "SupplyReference",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "SupplyVoltage",
                table: "HardwareItems");
        }
    }
}
