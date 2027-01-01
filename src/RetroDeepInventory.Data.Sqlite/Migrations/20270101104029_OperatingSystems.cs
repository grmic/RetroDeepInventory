using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class OperatingSystems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "OperatingSystem",
                table: "HardwareItems",
                newName: "OperatingSystemId");

            migrationBuilder.AddColumn<Guid>(
                name: "OperatingSystemId",
                table: "Compatibilities",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperatingSystems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingSystems", x => x.Id);
                });

            // La colonne contient encore le texte saisi : il devient une entrée de la nouvelle liste.
            migrationBuilder.Sql("""
                INSERT INTO "OperatingSystems" ("Id", "Name", "NormalizedName")
                SELECT rdi_new_id(), min("Name"), "Key"
                FROM (
                    SELECT trim(substr(trim("OperatingSystemId"), 1, 100)) AS "Name", rdi_normalize(substr(trim("OperatingSystemId"), 1, 100)) AS "Key"
                    FROM "HardwareItems" WHERE trim("OperatingSystemId") <> '')
                GROUP BY "Key";
                """);

            migrationBuilder.Sql("""
                UPDATE "HardwareItems" SET "OperatingSystemId" = (
                    SELECT "Id" FROM "OperatingSystems"
                    WHERE "NormalizedName" = rdi_normalize(substr(trim("HardwareItems"."OperatingSystemId"), 1, 100)))
                WHERE "OperatingSystemId" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareItems_OperatingSystemId",
                table: "HardwareItems",
                column: "OperatingSystemId");

            migrationBuilder.CreateIndex(
                name: "IX_Compatibilities_OperatingSystemId",
                table: "Compatibilities",
                column: "OperatingSystemId");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingSystems_NormalizedName",
                table: "OperatingSystems",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Compatibilities_OperatingSystems_OperatingSystemId",
                table: "Compatibilities",
                column: "OperatingSystemId",
                principalTable: "OperatingSystems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareItems_OperatingSystems_OperatingSystemId",
                table: "HardwareItems",
                column: "OperatingSystemId",
                principalTable: "OperatingSystems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Compatibilities_OperatingSystems_OperatingSystemId",
                table: "Compatibilities");

            migrationBuilder.DropForeignKey(
                name: "FK_HardwareItems_OperatingSystems_OperatingSystemId",
                table: "HardwareItems");

            migrationBuilder.Sql("""
                UPDATE "HardwareItems" SET "OperatingSystemId" = (
                    SELECT "Name" FROM "OperatingSystems" WHERE "Id" = "HardwareItems"."OperatingSystemId");
                """);

            migrationBuilder.DropTable(
                name: "OperatingSystems");

            migrationBuilder.DropIndex(
                name: "IX_HardwareItems_OperatingSystemId",
                table: "HardwareItems");

            migrationBuilder.DropIndex(
                name: "IX_Compatibilities_OperatingSystemId",
                table: "Compatibilities");

            migrationBuilder.DropColumn(
                name: "OperatingSystemId",
                table: "Compatibilities");

            migrationBuilder.RenameColumn(
                name: "OperatingSystemId",
                table: "HardwareItems",
                newName: "OperatingSystem");
        }
    }
}
