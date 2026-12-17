using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Editalize.Modules.Concursos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContestCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "concursos");

            migrationBuilder.CreateTable(
                name: "Contests",
                schema: "concursos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Institution = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Board = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Role = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    ExamDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Situation = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contests", x => x.Id);
                    table.CheckConstraint("CK_Contests_Situation", "[Situation] IN ('Preparing', 'RegistrationOpen', 'WaitingExam', 'ExamDone', 'Closed')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contests_OwnerId_ArchivedAt_UpdatedAt",
                schema: "concursos",
                table: "Contests",
                columns: new[] { "OwnerId", "ArchivedAt", "UpdatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Contests",
                schema: "concursos");
        }
    }
}
