BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127000000_AddUserPointsBalance'
)
BEGIN
    ALTER TABLE [Users] ADD [PointsBalance] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127000000_AddUserPointsBalance'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127000000_AddUserPointsBalance', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127000001_AddRewardActions'
)
BEGIN
    CREATE TABLE [RewardActions] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ActionKey] nvarchar(120) NOT NULL,
        [IsActive] bit NOT NULL,
        [HasRolled] bit NOT NULL,
        [LastRequestId] uniqueidentifier NOT NULL,
        [LastDelta] int NOT NULL,
        CONSTRAINT [PK_RewardActions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RewardActions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127000001_AddRewardActions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_RewardActions_UserId_ActionKey] ON [RewardActions] ([UserId], [ActionKey]) WHERE [UserId] IS NOT NULL AND [ActionKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127000001_AddRewardActions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127000001_AddRewardActions', N'9.0.0');
END;

COMMIT;
GO

