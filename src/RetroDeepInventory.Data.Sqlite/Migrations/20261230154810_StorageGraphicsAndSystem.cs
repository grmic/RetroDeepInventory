using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class StorageGraphicsAndSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GraphicsCard",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperatingSystem",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorageDevices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Order = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", nullable: true),
                    Interface = table.Column<string>(type: "TEXT", nullable: true),
                    Capacity = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageDevices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorageDevices_HardwareItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "HardwareItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorageDevices_ItemId",
                table: "StorageDevices",
                column: "ItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorageDevices");

            migrationBuilder.DropColumn(
                name: "GraphicsCard",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "OperatingSystem",
                table: "HardwareItems");
        }
    }
}
