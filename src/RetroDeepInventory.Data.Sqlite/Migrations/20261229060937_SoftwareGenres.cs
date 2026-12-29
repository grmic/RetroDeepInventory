using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class SoftwareGenres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SoftwareType",
                table: "HardwareModels",
                newName: "SoftwareTypeId");

            migrationBuilder.AddColumn<Guid>(
                name: "SoftwareGenreId",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SoftwareGenres",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoftwareGenres", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SoftwareTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoftwareTypes", x => x.Id);
                });

            // La colonne contient encore le texte saisi : il devient une entrée de la nouvelle liste.
            migrationBuilder.Sql("""
                INSERT INTO "SoftwareTypes" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key"
                FROM (
                    SELECT substr(trim("SoftwareTypeId"), 1, 100) AS "Name", rdi_normalize(substr(trim("SoftwareTypeId"), 1, 100)) AS "Key"
                    FROM "HardwareModels" WHERE trim("SoftwareTypeId") <> '')
                GROUP BY "Key";
                """);
            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "SoftwareTypeId" = (
                    SELECT "Id" FROM "SoftwareTypes"
                    WHERE "NormalizedName" = rdi_normalize(substr(trim("HardwareModels"."SoftwareTypeId"), 1, 100)))
                WHERE "SoftwareTypeId" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_SoftwareGenreId",
                table: "HardwareModels",
                column: "SoftwareGenreId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_SoftwareTypeId",
                table: "HardwareModels",
                column: "SoftwareTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SoftwareGenres_NormalizedName",
                table: "SoftwareGenres",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SoftwareTypes_NormalizedName",
                table: "SoftwareTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_SoftwareGenres_SoftwareGenreId",
                table: "HardwareModels",
                column: "SoftwareGenreId",
                principalTable: "SoftwareGenres",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_SoftwareTypes_SoftwareTypeId",
                table: "HardwareModels",
                column: "SoftwareTypeId",
                principalTable: "SoftwareTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_SoftwareGenres_SoftwareGenreId",
                table: "HardwareModels");

            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_SoftwareTypes_SoftwareTypeId",
                table: "HardwareModels");

            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "SoftwareTypeId" = (
                    SELECT "Name" FROM "SoftwareTypes" WHERE "Id" = "HardwareModels"."SoftwareTypeId");
                """);

            migrationBuilder.DropTable(
                name: "SoftwareGenres");

            migrationBuilder.DropTable(
                name: "SoftwareTypes");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_SoftwareGenreId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_SoftwareTypeId",
                table: "HardwareModels");

            migrationBuilder.DropColumn(
                name: "SoftwareGenreId",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "SoftwareTypeId",
                table: "HardwareModels",
                newName: "SoftwareType");
        }
    }
}
