using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Editalize.Modules.Subscription.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContestQuota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ContestLimit",
                schema: "subscription",
                table: "Plans",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UsageBalances",
                schema: "subscription",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Resource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Consumed = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageBalances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UsageEntries",
                schema: "subscription",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Resource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UsageBalances_UserId_Resource",
                schema: "subscription",
                table: "UsageBalances",
                columns: new[] { "UserId", "Resource" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsageEntries_UserId_Resource_OccurredAt",
                schema: "subscription",
                table: "UsageEntries",
                columns: new[] { "UserId", "Resource", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UsageBalances",
                schema: "subscription");

            migrationBuilder.DropTable(
                name: "UsageEntries",
                schema: "subscription");

            migrationBuilder.DropColumn(
                name: "ContestLimit",
                schema: "subscription",
                table: "Plans");
        }
    }
}
