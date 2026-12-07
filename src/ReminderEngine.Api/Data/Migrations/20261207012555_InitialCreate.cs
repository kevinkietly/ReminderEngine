using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReminderEngine.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OwnerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OwnerEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    OwnerPhone = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    TimeZoneId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    SendAt = table.Column<TimeOnly>(type: "time", nullable: false),
                    ConditionType = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    ConditionField = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    ConditionDays = table.Column<int>(type: "int", nullable: true),
                    ConditionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Channel = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Template = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rules", x => x.Id);
                    table.CheckConstraint("CK_Rules_Channel", "[Channel] IN ('Email', 'Sms')");
                    table.CheckConstraint("CK_Rules_ConditionShape", "([ConditionType] IN ('DaysBeforeDate', 'DaysAfterDate') AND [ConditionField] IS NOT NULL AND [ConditionDays] IS NOT NULL AND [ConditionDays] >= 0 AND [ConditionDate] IS NULL) OR ([ConditionType] = 'OnFixedDate' AND [ConditionDate] IS NOT NULL AND [ConditionField] IS NULL AND [ConditionDays] IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "ItemDates",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Field = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemDates", x => new { x.ItemId, x.Field });
                    table.ForeignKey(
                        name: "FK_ItemDates_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rules_IsEnabled",
                table: "Rules",
                column: "IsEnabled");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItemDates");

            migrationBuilder.DropTable(
                name: "Rules");

            migrationBuilder.DropTable(
                name: "Items");
        }
    }
}
