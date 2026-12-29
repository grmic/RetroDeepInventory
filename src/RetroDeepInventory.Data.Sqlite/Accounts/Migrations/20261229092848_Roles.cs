using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetroDeepInventory.Data.Sqlite.Accounts.Migrations
{
    /// <inheritdoc />
    public partial class Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RoleId",
                table: "Accounts",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    Rights = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "Name", "Rights" },
                values: new object[,]
                {
                    { new Guid("0190a000-0000-7000-8000-000000000001"), null, 127 },
                    { new Guid("0190a000-0000-7000-8000-000000000002"), null, 48 },
                    { new Guid("0190a000-0000-7000-8000-000000000003"), null, 112 },
                });

            // 1 : Administration, 2 : Lecteur et utilisateur IA, sinon Consultation, le rôle le plus limité.
            migrationBuilder.Sql("""
                UPDATE "Accounts" SET "RoleId" = '0190A000-0000-7000-8000-00000000000' || CASE "Role" WHEN 1 THEN '1' WHEN 2 THEN '3' ELSE '2' END;
                """);

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Accounts");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_RoleId",
                table: "Accounts",
                column: "RoleId");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Roles_RoleId",
                table: "Accounts",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "Accounts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE "Accounts" SET "Role" = CASE "RoleId"
                    WHEN '0190A000-0000-7000-8000-000000000001' THEN 1 WHEN '0190A000-0000-7000-8000-000000000003' THEN 2 ELSE 0 END;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Roles_RoleId",
                table: "Accounts");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_RoleId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "RoleId",
                table: "Accounts");
        }
    }
}
