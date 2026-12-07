using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReminderEngine.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SoftDeleteRulesAndItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedUtc",
                table: "Rules",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedUtc",
                table: "Items",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletedUtc",
                table: "Rules");

            migrationBuilder.DropColumn(
                name: "DeletedUtc",
                table: "Items");
        }
    }
}
