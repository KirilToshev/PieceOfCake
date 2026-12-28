using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261228195852_ReplaceReviewerWithClaims : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Before the role goes, because that also removes who has it.
        migrationBuilder.Sql("""
            INSERT INTO AspNetUserClaims (UserId, ClaimType, ClaimValue)
            SELECT UserId, N'canReview', N'true'
            FROM AspNetUserRoles
            WHERE RoleId = '5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02';
            """);

        migrationBuilder.DeleteData(
            table: "AspNetRoles",
            keyColumn: "Id",
            keyValue: new Guid("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02"));

        migrationBuilder.InsertData(
            table: "AspNetRoleClaims",
            columns: new[] { "Id", "ClaimType", "ClaimValue", "RoleId" },
            values: new object[,]
            {
                { 1, "canEdit", "true", new Guid("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01") },
                { 2, "canReview", "true", new Guid("0b0c7a3e-3d0e-4a39-9d3c-6f4c0c3f6a01") }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "AspNetRoleClaims",
            keyColumn: "Id",
            keyValue: 1);

        migrationBuilder.DeleteData(
            table: "AspNetRoleClaims",
            keyColumn: "Id",
            keyValue: 2);

        migrationBuilder.InsertData(
            table: "AspNetRoles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
            values: new object[] { new Guid("5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02"), "5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02", "reviewer", "REVIEWER" });

        // The earlier version doesn't know claims, so nobody can keep canEdit.
        migrationBuilder.Sql("""
            INSERT INTO AspNetUserRoles (UserId, RoleId)
            SELECT DISTINCT UserId, CAST('5f0a2f0b-8f5e-4f6e-8a55-2b1f6f0c9d02' AS uniqueidentifier)
            FROM AspNetUserClaims
            WHERE ClaimType = N'canReview';

            DELETE FROM AspNetUserClaims
            WHERE ClaimType IN (N'canEdit', N'canReview');
            """);
    }
}
