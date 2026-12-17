using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Editalize.Modules.Concursos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpportunityCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CatalogOpportunityId",
                schema: "concursos",
                table: "Contests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Opportunities",
                schema: "concursos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MatchKey = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    Institution = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Acronym = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Sphere = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    State = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    City = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Board = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NoticeNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    StatusHint = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Vacancies = table.Column<int>(type: "int", nullable: true),
                    ReserveList = table.Column<bool>(type: "bit", nullable: true),
                    SalaryMin = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    SalaryMax = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeeMin = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeeMax = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Education = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    RegistrationStart = table.Column<DateOnly>(type: "date", nullable: true),
                    RegistrationEnd = table.Column<DateOnly>(type: "date", nullable: true),
                    ExamDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NoticeUrl = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SearchText = table.Column<string>(type: "nvarchar(900)", maxLength: 900, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Opportunities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityImports",
                schema: "concursos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    Inserted = table.Column<int>(type: "int", nullable: false),
                    Updated = table.Column<int>(type: "int", nullable: false),
                    Unchanged = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityImports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpportunitySources",
                schema: "concursos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Institution = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Acronym = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Sphere = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    State = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    City = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Board = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NoticeNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    StatusHint = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Vacancies = table.Column<int>(type: "int", nullable: true),
                    ReserveList = table.Column<bool>(type: "bit", nullable: true),
                    SalaryMin = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    SalaryMax = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeeMin = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeeMax = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Education = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    RegistrationStart = table.Column<DateOnly>(type: "date", nullable: true),
                    RegistrationEnd = table.Column<DateOnly>(type: "date", nullable: true),
                    ExamDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NoticeUrl = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RecordUrl = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    HomeUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    License = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CollectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunitySources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpportunitySources_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalSchema: "concursos",
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contests_OwnerId_CatalogOpportunityId",
                schema: "concursos",
                table: "Contests",
                columns: new[] { "OwnerId", "CatalogOpportunityId" },
                unique: true,
                filter: "[CatalogOpportunityId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_Board",
                schema: "concursos",
                table: "Opportunities",
                column: "Board");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_MatchKey",
                schema: "concursos",
                table: "Opportunities",
                column: "MatchKey");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_State",
                schema: "concursos",
                table: "Opportunities",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_Year",
                schema: "concursos",
                table: "Opportunities",
                column: "Year");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityImports_FinishedAt",
                schema: "concursos",
                table: "OpportunityImports",
                column: "FinishedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunitySources_OpportunityId",
                schema: "concursos",
                table: "OpportunitySources",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunitySources_SourceCode_SourceKey",
                schema: "concursos",
                table: "OpportunitySources",
                columns: new[] { "SourceCode", "SourceKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpportunityImports",
                schema: "concursos");

            migrationBuilder.DropTable(
                name: "OpportunitySources",
                schema: "concursos");

            migrationBuilder.DropTable(
                name: "Opportunities",
                schema: "concursos");

            migrationBuilder.DropIndex(
                name: "IX_Contests_OwnerId_CatalogOpportunityId",
                schema: "concursos",
                table: "Contests");

            migrationBuilder.DropColumn(
                name: "CatalogOpportunityId",
                schema: "concursos",
                table: "Contests");
        }
    }
}
