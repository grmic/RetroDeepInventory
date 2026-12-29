using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class ManualReferenceDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "EnteredOn",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasOriginalManual",
                table: "HardwareItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ManualConditionId",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reference",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "UpdatedOn",
                table: "HardwareItems",
                type: "TEXT",
                nullable: true);

            // Les fiches plus anciennes retrouvent leur jour de saisie. Celui de leur dernière mise à jour est inconnu.
            migrationBuilder.Sql("""UPDATE "HardwareItems" SET "EnteredOn" = rdi_day_of_id("Id");""");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareItems_ManualConditionId",
                table: "HardwareItems",
                column: "ManualConditionId");

            migrationBuilder.AddForeignKey(
                name: "FK_HardwareItems_Conditions_ManualConditionId",
                table: "HardwareItems",
                column: "ManualConditionId",
                principalTable: "Conditions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HardwareItems_Conditions_ManualConditionId",
                table: "HardwareItems");

            migrationBuilder.DropIndex(
                name: "IX_HardwareItems_ManualConditionId",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "EnteredOn",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "HasOriginalManual",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "ManualConditionId",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "Reference",
                table: "HardwareItems");

            migrationBuilder.DropColumn(
                name: "UpdatedOn",
                table: "HardwareItems");
        }
    }
}
