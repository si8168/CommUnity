using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261130000001_AddReportDeletions")]
public sealed class AddReportDeletions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReportDeletions",
            columns: table => new
            {
                ReportId = table.Column<int>(type: "int", nullable: false),
                DeletedAtUtcTicks = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ReportDeletions", x => x.ReportId));

        migrationBuilder.CreateIndex(
            name: "IX_ReportDeletions_DeletedAtUtcTicks", table: "ReportDeletions",
            column: "DeletedAtUtcTicks");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "ReportDeletions");
}
