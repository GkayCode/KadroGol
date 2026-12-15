IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [FirstName] nvarchar(80) NOT NULL,
        [LastName] nvarchar(80) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [ActorId] int NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AuditLogs_Users_ActorId] FOREIGN KEY ([ActorId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [Pitches] (
        [Id] int NOT NULL IDENTITY,
        [ManagerId] int NOT NULL,
        [Name] nvarchar(140) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [District] nvarchar(100) NOT NULL,
        [Address] nvarchar(500) NOT NULL,
        [PricePerHour] decimal(10,2) NOT NULL,
        [HasParking] bit NOT NULL,
        [HasShower] bit NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Pitches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Pitches_Users_ManagerId] FOREIGN KEY ([ManagerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [PlayerProfiles] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [AvatarUrl] nvarchar(2048) NULL,
        [Bio] nvarchar(1000) NULL,
        [GoalkeeperStar] int NOT NULL,
        [DefenderStar] int NOT NULL,
        [MidfielderStar] int NOT NULL,
        [ForwardStar] int NOT NULL,
        CONSTRAINT [PK_PlayerProfiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PlayerProfiles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [Matches] (
        [Id] int NOT NULL IDENTITY,
        [PitchId] int NOT NULL,
        [CreatorId] int NOT NULL,
        [MatchDateTime] datetimeoffset NOT NULL,
        [DurationMinutes] int NOT NULL,
        [TotalPrice] decimal(10,2) NOT NULL,
        [MaxPlayers] int NOT NULL,
        [CurrentPlayers] int NOT NULL,
        [RequestedPosition] nvarchar(40) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Matches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Matches_Pitches_PitchId] FOREIGN KEY ([PitchId]) REFERENCES [Pitches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Matches_Users_CreatorId] FOREIGN KEY ([CreatorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [MatchPlayers] (
        [Id] int NOT NULL IDENTITY,
        [MatchId] int NOT NULL,
        [UserId] int NOT NULL,
        [Team] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_MatchPlayers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MatchPlayers_Matches_MatchId] FOREIGN KEY ([MatchId]) REFERENCES [Matches] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MatchPlayers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE TABLE [MatchRequests] (
        [Id] int NOT NULL IDENTITY,
        [MatchId] int NOT NULL,
        [UserId] int NOT NULL,
        [RequestedPosition] nvarchar(40) NOT NULL,
        [Message] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_MatchRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MatchRequests_Matches_MatchId] FOREIGN KEY ([MatchId]) REFERENCES [Matches] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MatchRequests_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ActorId] ON [AuditLogs] ([ActorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Matches_CreatorId] ON [Matches] ([CreatorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Matches_PitchId_MatchDateTime] ON [Matches] ([PitchId], [MatchDateTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MatchPlayers_MatchId_UserId] ON [MatchPlayers] ([MatchId], [UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_MatchPlayers_UserId] ON [MatchPlayers] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MatchRequests_MatchId_UserId] ON [MatchRequests] ([MatchId], [UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_MatchRequests_UserId] ON [MatchRequests] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Pitches_ManagerId] ON [Pitches] ([ManagerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PlayerProfiles_UserId] ON [PlayerProfiles] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209083436_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209083436_InitialCreate', N'10.0.0');
END;

COMMIT;
GO

