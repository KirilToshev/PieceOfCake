using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PieceOfCake.DAL.Migrations;

/// <inheritdoc />
public partial class _20261231112403_AddDishReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ApprovalRequestedAt",
            table: "Dishes",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RejectionReason",
            table: "Dishes",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReviewedAt",
            table: "Dishes",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ReviewerId",
            table: "Dishes",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Dishes_ReviewerId",
            table: "Dishes",
            column: "ReviewerId");

        migrationBuilder.AddForeignKey(
            name: "FK_Dishes_AspNetUsers_ReviewerId",
            table: "Dishes",
            column: "ReviewerId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        // Until now, every change made a dish a draft, also when it stayed public. Reviewers can only reject an active one.
        migrationBuilder.Sql("UPDATE Dishes SET DishState = 4 WHERE Visibility = 'Public';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Dishes_AspNetUsers_ReviewerId",
            table: "Dishes");

        migrationBuilder.DropIndex(
            name: "IX_Dishes_ReviewerId",
            table: "Dishes");

        migrationBuilder.DropColumn(
            name: "ApprovalRequestedAt",
            table: "Dishes");

        migrationBuilder.DropColumn(
            name: "RejectionReason",
            table: "Dishes");

        migrationBuilder.DropColumn(
            name: "ReviewedAt",
            table: "Dishes");

        migrationBuilder.DropColumn(
            name: "ReviewerId",
            table: "Dishes");
    }
}
