using CommUnity.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CommUnity.Api.Migrations;

[DbContext(typeof(CommUnityDbContext))]
[Migration("20261109020000_AuditUsernames")]
public partial class AuditUsernames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE history
            SET ActorName = COALESCE(actor.Username, N'Former admin')
            FROM dbo.ModerationHistory AS history
            LEFT JOIN dbo.Users AS actor ON actor.Id = history.ActorUserId;
            """);

        migrationBuilder.Sql("""
            UPDATE history
            SET Target = COALESCE(targetUser.Username, N'Former member')
            FROM dbo.ModerationHistory AS history
            LEFT JOIN dbo.Users AS targetUser ON targetUser.Email = history.Target
            WHERE history.Action IN (N'Role changed', N'Account disabled',
                                     N'Account enabled', N'Password reset', N'Account deleted');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Original email snapshots cannot be reconstructed after accounts are deleted.
    }
}
