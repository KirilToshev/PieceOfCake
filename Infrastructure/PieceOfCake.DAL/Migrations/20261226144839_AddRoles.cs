using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261226144839_AddRoles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "AspNetRoles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
            values: new object[,]
            {
                { new Guid("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01"), "0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01", "admin", "ADMIN" },
                { new Guid("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02"), "5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02", "reviewer", "REVIEWER" }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "AspNetRoles",
            keyColumn: "Id",
            keyValue: new Guid("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01"));

        migrationBuilder.DeleteData(
            table: "AspNetRoles",
            keyColumn: "Id",
            keyValue: new Guid("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02"));
    }
}
