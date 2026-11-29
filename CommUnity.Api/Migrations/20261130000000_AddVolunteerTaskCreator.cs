using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261130000000_AddVolunteerTaskCreator")]
public sealed class AddVolunteerTaskCreator : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "CreatorEmail", table: "VolunteerTasks", type: "nvarchar(256)",
            maxLength: 256, nullable: false, defaultValue: "");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "CreatorEmail", table: "VolunteerTasks");
}
