using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class PlatformsAndMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "Medium",
                table: "HardwareItems",
                newName: "MediumId");

            migrationBuilder.AddColumn<Guid>(
                name: "PlatformId",
                table: "HardwareModels",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Platforms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Platforms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SoftwareMedia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoftwareMedia", x => x.Id);
                });

            // La colonne contient encore le texte saisi : il devient une entrée de la nouvelle liste.
            migrationBuilder.Sql("""
                INSERT INTO "SoftwareMedia" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key"
                FROM (
                    SELECT substr(trim("MediumId"), 1, 100) AS "Name", rdi_normalize(substr(trim("MediumId"), 1, 100)) AS "Key"
                    FROM "HardwareItems" WHERE trim("MediumId") <> '')
                GROUP BY "Key";
                """);
            migrationBuilder.Sql("""
                UPDATE "HardwareItems" SET "MediumId" = (
                    SELECT "Id" FROM "SoftwareMedia"
                    WHERE "NormalizedName" = rdi_normalize(substr(trim("HardwareItems"."MediumId"), 1, 100)))
                WHERE "MediumId" IS NOT NULL;
                """);

            // Un logiciel compatible avec une seule machine ou une seule famille est fait pour elle. Sinon, l'utilisateur choisira.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "SinglePlatform" AS
                SELECT "Model", "Name", rdi_normalize("Name") AS "Key"
                FROM (
                    SELECT "row"."ModelId" AS "Model", substr(trim(min(coalesce("row"."MachineName", "family"."Name"))), 1, 100) AS "Name"
                    FROM "Compatibilities" AS "row"
                    JOIN "HardwareModels" AS "model" ON "model"."Id" = "row"."ModelId" AND "model"."Kind" = 3
                    LEFT JOIN "Families" AS "family" ON "family"."Id" = "row"."FamilyId"
                    GROUP BY "row"."ModelId" HAVING count(*) = 1)
                WHERE "Name" <> '';
                """);
            migrationBuilder.Sql("""
                INSERT INTO "Platforms" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key" FROM "SinglePlatform" GROUP BY "Key";
                """);
            migrationBuilder.Sql("""
                UPDATE "HardwareModels" SET "PlatformId" = (
                    SELECT "Platforms"."Id" FROM "SinglePlatform" JOIN "Platforms" ON "Platforms"."NormalizedName" = "SinglePlatform"."Key"
                    WHERE "SinglePlatform"."Model" = "HardwareModels"."Id");
                """);
            migrationBuilder.Sql("""DROP TABLE "SinglePlatform";""");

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

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_PlatformId",
                table: "HardwareModels",
                column: "PlatformId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareItems_MediumId",
                table: "HardwareItems",
                column: "MediumId");

            migrationBuilder.CreateIndex(
                name: "IX_Platforms_NormalizedName",
                table: "Platforms",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SoftwareMedia_NormalizedName",
                table: "SoftwareMedia",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareItems_SoftwareMedia_MediumId",
                table: "HardwareItems",
                column: "MediumId",
                principalTable: "SoftwareMedia",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareModels_Platforms_PlatformId",
                table: "HardwareModels",
                column: "PlatformId",
                principalTable: "Platforms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareItems_SoftwareMedia_MediumId",
                table: "HardwareItems");

            migrationBuilder.DropForeignKey(
                name: "FK_HardwareModels_Platforms_PlatformId",
                table: "HardwareModels");

            migrationBuilder.Sql("""
                UPDATE "HardwareItems" SET "MediumId" = (
                    SELECT "Name" FROM "SoftwareMedia" WHERE "Id" = "HardwareItems"."MediumId");
                """);

            migrationBuilder.DropTable(
                name: "Platforms");

            migrationBuilder.DropTable(
                name: "SoftwareMedia");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey_PlatformId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareModels_PlatformId",
                table: "HardwareModels");

            migrationBuilder.DropIndex(
                name: "IX_HardwareItems_MediumId",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "PlatformId",
                table: "HardwareModels");

            migrationBuilder.RenameColumn(
                name: "MediumId",
                table: "HardwareItems",
                newName: "Medium");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareModels_Kind_NormalizedKey",
                table: "HardwareModels",
                columns: new[] { "Kind", "NormalizedKey" },
                unique: true);
        }
    }
}
