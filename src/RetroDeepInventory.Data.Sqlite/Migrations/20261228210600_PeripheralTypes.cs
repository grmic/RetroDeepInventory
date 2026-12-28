using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class PeripheralTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PeripheralType",
                table: "HardwareModels",
                newName: "PeripheralTypeId");

            migrationBuilder.CreateTable(
                name: "PeripheralTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeripheralTypes", x => x.Id);
                });

            // La colonne contient encore le texte saisi : il devient une entrée de la nouvelle liste.
            migrationBuilder.Sql("""
                INSERT INTO "PeripheralTypes" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key"
                FROM (
                    SELECT substr(trim("PeripheralTypeId"), 1, 100) AS "Name", rdi_normalize(substr(trim("PeripheralTypeId"), 1, 100)) AS "Key"
                    FROM "HardwareModels" WHERE trim("PeripheralTypeId") <> '')
                GROUP BY "Key";
                """);
            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "PeripheralTypeId" = (
                    SELECT "Id" FROM "PeripheralTypes"
                    WHERE "NormalizedName" = rdi_normalize(substr(trim("HardwareModels"."PeripheralTypeId"), 1, 100)))
                WHERE "PeripheralTypeId" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_PeripheralTypeId",
                table: "HardwareModels",
                column: "PeripheralTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PeripheralTypes_NormalizedName",
                table: "PeripheralTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_PeripheralTypes_PeripheralTypeId",
                table: "HardwareModels",
                column: "PeripheralTypeId",
                principalTable: "PeripheralTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_PeripheralTypes_PeripheralTypeId",
                table: "HardwareModels");

            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "PeripheralTypeId" = (
                    SELECT "Name" FROM "PeripheralTypes" WHERE "Id" = "HardwareModels"."PeripheralTypeId");
                """);

            migrationBuilder.DropTable(
                name: "PeripheralTypes");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_PeripheralTypeId",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "PeripheralTypeId",
                table: "HardwareModels",
                newName: "PeripheralType");
        }
    }
}
