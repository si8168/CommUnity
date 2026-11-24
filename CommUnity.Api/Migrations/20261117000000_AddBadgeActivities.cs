using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261117000000_AddBadgeActivities")]
public sealed class AddBadgeActivities : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BadgeActivities",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BadgeActivities", activity => activity.Id);
                table.ForeignKey(
                    name: "FK_BadgeActivities_Users_UserId",
                    column: activity => activity.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Volunteer tasks created before this migration have no author field.
        migrationBuilder.Sql("""
            INSERT INTO [BadgeActivities] ([UserId], [Kind])
            SELECT u.[Id], 1
            FROM [Messages] m INNER JOIN [Users] u ON LOWER(m.[SenderEmail]) = LOWER(u.[Email])
            UNION ALL
            SELECT u.[Id], 2
            FROM [Reports] r INNER JOIN [Users] u ON r.[UserId] = u.[Id]
            UNION ALL
            SELECT u.[Id], 3
            FROM [CareRequests] c INNER JOIN [Users] u ON LOWER(c.[RequesterEmail]) = LOWER(u.[Email]);
            """);

        migrationBuilder.CreateIndex(
            name: "IX_BadgeActivities_UserId_Kind",
            table: "BadgeActivities",
            columns: new[] { "UserId", "Kind" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "BadgeActivities");
    }
}
