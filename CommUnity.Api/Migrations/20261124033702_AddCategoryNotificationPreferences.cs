using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommUnity.Api.Migrations
{
    public partial class AddCategoryNotificationPreferences : Migration
    {
        private const string MarkerName = "CommUnityCategoryNotificationPreferences";
        private const string MarkerValue = "20261124033702";

        private static readonly string[] PreferenceColumns =
        [
            "CareRequestsEmailEnabled",
            "CareRequestsPushEnabled",
            "MessagesEmailEnabled",
            "MessagesPushEnabled",
            "ReportsEmailEnabled",
            "ReportsPushEnabled",
            "VolunteerTasksEmailEnabled",
            "VolunteerTasksPushEnabled"
        ];

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var column in PreferenceColumns)
            {
                migrationBuilder.Sql($"""
                    IF NOT EXISTS (
                        SELECT 1 FROM sys.columns
                        WHERE object_id = OBJECT_ID(N'dbo.Users', N'U') AND name = N'{column}')
                    BEGIN
                        ALTER TABLE [dbo].[Users] ADD [{column}] bit NOT NULL
                            CONSTRAINT [DF_Users_{column}_CategoryPreferences] DEFAULT CAST(0 AS bit);
                        EXEC sys.sp_addextendedproperty
                            @name = N'{MarkerName}', @value = N'{MarkerValue}',
                            @level0type = N'SCHEMA', @level0name = N'dbo',
                            @level1type = N'TABLE', @level1name = N'Users',
                            @level2type = N'COLUMN', @level2name = N'{column}';
                    END
                    ELSE IF EXISTS (
                        SELECT 1 FROM sys.columns
                        WHERE object_id = OBJECT_ID(N'dbo.Users', N'U') AND name = N'{column}'
                          AND (system_type_id <> 104 OR is_nullable <> 0 OR is_computed <> 0))
                    BEGIN
                        ;THROW 51000, 'Users.{column} exists with an incompatible definition.', 1;
                    END
                    """);
            }
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var column in PreferenceColumns.Reverse())
            {
                migrationBuilder.Sql($"""
                    IF EXISTS (
                        SELECT 1
                        FROM sys.extended_properties AS ep
                        INNER JOIN sys.columns AS c
                            ON c.object_id = ep.major_id AND c.column_id = ep.minor_id
                        WHERE ep.class = 1
                          AND ep.major_id = OBJECT_ID(N'dbo.Users', N'U')
                          AND ep.name = N'{MarkerName}'
                          AND CONVERT(nvarchar(128), ep.value) = N'{MarkerValue}'
                          AND c.name = N'{column}')
                    BEGIN
                        ALTER TABLE [dbo].[Users] DROP CONSTRAINT [DF_Users_{column}_CategoryPreferences];
                        ALTER TABLE [dbo].[Users] DROP COLUMN [{column}];
                    END
                    """);
            }
        }
    }
}
