using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261113000001_RestoreReportSubmissionDate")]
public partial class RestoreReportSubmissionDate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "DateSubmitted",
            table: "Reports",
            type: "datetime2",
            nullable: false,
            defaultValue: DateTime.MinValue);

        migrationBuilder.Sql("UPDATE [Reports] SET [DateSubmitted] = [DateCreated]");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DateSubmitted", table: "Reports");
    }
}
