using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReminderEngine.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClaimLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LeaseExpiresUtc",
                table: "Sends",
                type: "datetimeoffset",
                nullable: true);

            // Claims left over from before leases existed get a lease that ended when they were claimed,
            // so the first run after this migration recovers them (or abandons them if they're too old).
            migrationBuilder.Sql("UPDATE [Sends] SET [LeaseExpiresUtc] = [UpdatedUtc] WHERE [Status] = 'Claimed';");

            migrationBuilder.CreateIndex(
                name: "IX_Sends_Status_LeaseExpiresUtc",
                table: "Sends",
                columns: new[] { "Status", "LeaseExpiresUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sends_Status_LeaseExpiresUtc",
                table: "Sends");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresUtc",
                table: "Sends");
        }
    }
}
