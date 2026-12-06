using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261111000000_RestoreReportMapLocation")]
public partial class RestoreReportMapLocation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Latitude",
            table: "Reports",
            type: "float",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Longitude",
            table: "Reports",
            type: "float",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Votes",
            table: "Reports",
            type: "int",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Latitude", table: "Reports");
        migrationBuilder.DropColumn(name: "Longitude", table: "Reports");
        migrationBuilder.DropColumn(name: "Votes", table: "Reports");
    }
}
