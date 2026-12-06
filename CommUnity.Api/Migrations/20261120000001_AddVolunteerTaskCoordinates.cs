using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261120000001_AddVolunteerTaskCoordinates")]
public sealed class AddVolunteerTaskCoordinates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Latitude", table: "VolunteerTasks", type: "float", nullable: true);
        migrationBuilder.AddColumn<double>(
            name: "Longitude", table: "VolunteerTasks", type: "float", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Latitude", table: "VolunteerTasks");
        migrationBuilder.DropColumn(name: "Longitude", table: "VolunteerTasks");
    }
}
