using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Editalize.Modules.Subscription.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FreePlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "subscription");

            migrationBuilder.CreateTable(
                name: "Plans",
                schema: "subscription",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    FlashcardGenerationLimit = table.Column<int>(type: "int", nullable: true),
                    EditalProcessingLimit = table.Column<int>(type: "int", nullable: true),
                    ExamProcessingLimit = table.Column<int>(type: "int", nullable: true),
                    AiUsageLimit = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserPlans",
                schema: "subscription",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPlans", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Code",
                schema: "subscription",
                table: "Plans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPlans_UserId",
                schema: "subscription",
                table: "UserPlans",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Plans",
                schema: "subscription");

            migrationBuilder.DropTable(
                name: "UserPlans",
                schema: "subscription");
        }
    }
}
