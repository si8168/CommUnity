using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261110000000_ReportVotingAndHistory")]
public partial class ReportVotingAndHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReportVotes",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                ReportId = table.Column<int>(type: "int", nullable: false),
                VoterEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                DateVotedUtcTicks = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportVotes", x => x.Id);
                table.ForeignKey("FK_ReportVotes_Reports_ReportId", x => x.ReportId, "Reports", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReportStatusChanges",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                ReportId = table.Column<int>(type: "int", nullable: false),
                PreviousStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                NewStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                ChangedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                ChangedAtUtcTicks = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportStatusChanges", x => x.Id);
                table.ForeignKey("FK_ReportStatusChanges_Reports_ReportId", x => x.ReportId, "Reports", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_ReportVotes_ReportId_VoterEmail", "ReportVotes", new[] { "ReportId", "VoterEmail" }, unique: true);
        migrationBuilder.CreateIndex("IX_ReportStatusChanges_ReportId", "ReportStatusChanges", "ReportId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("ReportStatusChanges");
        migrationBuilder.DropTable("ReportVotes");
    }
}
