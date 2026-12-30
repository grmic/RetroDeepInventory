using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Works : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels");

            migrationBuilder.AddColumn<string>(
                name: "Authors",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Dimensions",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Edition",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PageCount",
                table: "HardwareModels",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WorkTypeId",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsComplete",
                table: "HardwareItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Languages",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MissingParts",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkFormat",
                table: "HardwareItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTypes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "ManufacturerId" },
                unique: true,
                filter: "\"Kind\" NOT IN (3, 4)");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId_WorkTypeId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "ManufacturerId", "WorkTypeId" },
                unique: true,
                filter: "\"Kind\" = 4");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_WorkTypeId",
                table: "HardwareModels",
                column: "WorkTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTypes_NormalizedName",
                table: "WorkTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_WorkTypes_WorkTypeId",
                table: "HardwareModels",
                column: "WorkTypeId",
                principalTable: "WorkTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_WorkTypes_WorkTypeId",
                table: "HardwareModels");

            migrationBuilder.DropTable(
                name: "WorkTypes");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId_WorkTypeId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_WorkTypeId",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "Authors",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "Dimensions",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "Edition",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "PageCount",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "WorkTypeId",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "IsComplete",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "Languages",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "MissingParts",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "WorkFormat",
                table: "HardwareItems");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "ManufacturerId" },
                unique: true,
                filter: "\"Kind\" <> 3");
        }
    }
}
