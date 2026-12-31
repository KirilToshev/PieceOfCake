using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261231075310_AddProductOwnerAndVisibility : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Products_Name",
            table: "Products");

        migrationBuilder.AddColumn<Guid>(
            name: "OwnerId",
            table: "Products",
            type: "uniqueidentifier",
            nullable: true);

        // Everyone can already see and use the existing products, so those become public. Nobody knows who added them.
        // The default is also for the previous version of the Web API, which still runs for a moment after the migration.
        migrationBuilder.AddColumn<string>(
            name: "Visibility",
            table: "Products",
            type: "varchar(20)",
            unicode: false,
            maxLength: 20,
            nullable: false,
            defaultValue: "Public");

        migrationBuilder.CreateIndex(
            name: "IX_Products_Name",
            table: "Products",
            column: "Name",
            unique: true,
            filter: "[Visibility] = 'Public'");

        migrationBuilder.CreateIndex(
            name: "IX_Products_OwnerId_Name",
            table: "Products",
            columns: new[] { "OwnerId", "Name" },
            unique: true,
            filter: "[Visibility] = 'Private' AND [OwnerId] IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_Products_AspNetUsers_OwnerId",
            table: "Products",
            column: "OwnerId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Products_AspNetUsers_OwnerId",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Products_Name",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Products_OwnerId_Name",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "Visibility",
            table: "Products");

        // Fails when private products have the same name as others. Rename or delete those first.
        migrationBuilder.CreateIndex(
            name: "IX_Products_Name",
            table: "Products",
            column: "Name",
            unique: true);
    }
}
