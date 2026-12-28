using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Software : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SoftwareType",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Medium",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SoftwareLanguage",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SoftwareVersion",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SoftwareType",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "Medium",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "SoftwareLanguage",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "SoftwareVersion",
                table: "HardwareItems");
        }
    }
}
