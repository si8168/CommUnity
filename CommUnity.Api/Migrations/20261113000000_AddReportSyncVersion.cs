using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261113000000_AddReportSyncVersion")]
public partial class AddReportSyncVersion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "LastChangedUtcTicks",
            table: "Reports",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.CreateIndex(
            name: "IX_Reports_LastChangedUtcTicks",
            table: "Reports",
            column: "LastChangedUtcTicks");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Reports_LastChangedUtcTicks",
            table: "Reports");
        migrationBuilder.DropColumn(name: "LastChangedUtcTicks", table: "Reports");
    }
}
