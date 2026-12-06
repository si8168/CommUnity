using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261117000001_AddReportVotingBadge")]
public sealed class AddReportVotingBadge : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ReportId",
            table: "BadgeActivities",
            type: "int",
            nullable: true);

        migrationBuilder.Sql("""
            INSERT INTO [BadgeActivities] ([UserId], [Kind], [ReportId])
            SELECT DISTINCT u.[Id], 5, v.[ReportId]
            FROM [ReportVotes] v INNER JOIN [Users] u ON LOWER(v.[VoterEmail]) = LOWER(u.[Email]);
            """);

        migrationBuilder.CreateIndex(
            name: "IX_BadgeActivities_UserId_Kind_ReportId",
            table: "BadgeActivities",
            columns: new[] { "UserId", "Kind", "ReportId" },
            unique: true,
            filter: "[ReportId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM [BadgeActivities] WHERE [Kind] = 5;");

        migrationBuilder.DropIndex(
            name: "IX_BadgeActivities_UserId_Kind_ReportId",
            table: "BadgeActivities");

        migrationBuilder.DropColumn(name: "ReportId", table: "BadgeActivities");
    }
}
