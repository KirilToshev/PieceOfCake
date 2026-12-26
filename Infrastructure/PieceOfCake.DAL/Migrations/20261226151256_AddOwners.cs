using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261226151256_AddOwners : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "OwnerId",
            table: "Menus",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "OwnerId",
            table: "Dishes",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Menus_OwnerId",
            table: "Menus",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_Dishes_OwnerId",
            table: "Dishes",
            column: "OwnerId");

        migrationBuilder.AddForeignKey(
            name: "FK_Dishes_AspNetUsers_OwnerId",
            table: "Dishes",
            column: "OwnerId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Menus_AspNetUsers_OwnerId",
            table: "Menus",
            column: "OwnerId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Dishes_AspNetUsers_OwnerId",
            table: "Dishes");

        migrationBuilder.DropForeignKey(
            name: "FK_Menus_AspNetUsers_OwnerId",
            table: "Menus");

        migrationBuilder.DropIndex(
            name: "IX_Menus_OwnerId",
            table: "Menus");

        migrationBuilder.DropIndex(
            name: "IX_Dishes_OwnerId",
            table: "Dishes");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Menus");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Dishes");
    }
}
