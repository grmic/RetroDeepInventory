using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Manufacturers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_PlatformId",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "Manufacturer",
                table: "HardwareModels",
                newName: "ManufacturerId");

            migrationBuilder.CreateTable(
                name: "Manufacturers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Manufacturers", x => x.Id);
                });

            // La colonne contient encore le texte saisi : il devient une entrée de la nouvelle liste.
            migrationBuilder.Sql("""
                INSERT INTO "Manufacturers" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key"
                FROM (
                    SELECT trim(substr(trim("ManufacturerId"), 1, 100)) AS "Name", rdi_normalize(substr(trim("ManufacturerId"), 1, 100)) AS "Key"
                    FROM "HardwareModels" WHERE trim("ManufacturerId") <> '')
                GROUP BY "Key";
                """);

            // Le fabricant sort de la clé : renommer une entrée de la liste ne touche plus aux modèles.
            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "NormalizedKey" = rdi_normalize("Name"), "ManufacturerId" = (
                    SELECT "Id" FROM "Manufacturers"
                    WHERE "NormalizedName" = rdi_normalize(substr(trim(coalesce("HardwareModels"."ManufacturerId", '')), 1, 100)));
                """);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "ManufacturerId" },
                unique: true,
                filter: "\"Kind\" <> 3");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId_PlatformId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "ManufacturerId", "PlatformId" },
                unique: true,
                filter: "\"Kind\" = 3");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_ManufacturerId",
                table: "HardwareModels",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Manufacturers_NormalizedName",
                table: "Manufacturers",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_Manufacturers_ManufacturerId",
                table: "HardwareModels",
                column: "ManufacturerId",
                principalTable: "Manufacturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_Manufacturers_ManufacturerId",
                table: "HardwareModels");

            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET
                    "NormalizedKey" = coalesce((SELECT "NormalizedName" FROM "Manufacturers" WHERE "Id" = "HardwareModels"."ManufacturerId"), '')
                        || char(10) || "NormalizedKey",
                    "ManufacturerId" = (SELECT "Name" FROM "Manufacturers" WHERE "Id" = "HardwareModels"."ManufacturerId");
                """);

            migrationBuilder.DropTable(
                name: "Manufacturers");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_ManufacturerId_PlatformId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_ManufacturerId",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "ManufacturerId",
                table: "HardwareModels",
                newName: "Manufacturer");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey" },
                unique: true,
                filter: "\"Kind\" <> 3");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_PlatformId",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey", "PlatformId" },
                unique: true,
                filter: "\"Kind\" = 3");
        }
    }
}
