using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261109010000_ModerationWorkflow")]
public partial class ModerationWorkflow : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReportedContent",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ReporterUserId = table.Column<int>(type: "int", nullable: false),
                SubjectType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                SubjectId = table.Column<int>(type: "int", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ResolutionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ReportedContent", x => x.Id));

        migrationBuilder.CreateTable(
            name: "ModerationHistory",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ActorUserId = table.Column<int>(type: "int", nullable: false),
                ActorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Target = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ModerationHistory", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_ReportedContent_Status_CreatedAtUtc", table: "ReportedContent", columns: new[] { "Status", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_ModerationHistory_CreatedAtUtc", table: "ModerationHistory", column: "CreatedAtUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ReportedContent");
        migrationBuilder.DropTable(name: "ModerationHistory");
    }
}
