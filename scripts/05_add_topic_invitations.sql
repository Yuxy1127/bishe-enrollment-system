USE [BiSheEnrollment];
GO

IF OBJECT_ID(N'[TopicInvitations]', N'U') IS NULL
BEGIN
    CREATE TABLE [TopicInvitations] (
        [Id] uniqueidentifier NOT NULL,
        [TopicId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [InvitedBy] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Message] nvarchar(500) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [ResolvedAt] datetimeoffset NULL,
        CONSTRAINT [PK_TopicInvitations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TopicInvitations_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TopicInvitations_Users_InvitedBy] FOREIGN KEY ([InvitedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TopicInvitations_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TopicInvitations_InvitedBy'
      AND object_id = OBJECT_ID(N'[TopicInvitations]')
)
BEGIN
    CREATE INDEX [IX_TopicInvitations_InvitedBy] ON [TopicInvitations] ([InvitedBy]);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_TopicInvitations_StudentId_Status'
      AND object_id = OBJECT_ID(N'[TopicInvitations]')
)
BEGIN
    CREATE INDEX [IX_TopicInvitations_StudentId_Status] ON [TopicInvitations] ([StudentId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_TopicInvitations_OnePending'
      AND object_id = OBJECT_ID(N'[TopicInvitations]')
)
BEGIN
    CREATE UNIQUE INDEX [UX_TopicInvitations_OnePending]
    ON [TopicInvitations] ([TopicId], [StudentId])
    WHERE [Status] = 'Pending';
END;
GO

INSERT INTO [Permissions] ([Id], [Code], [Name], [Group])
SELECT N'10000000-0000-0000-0000-000000000023', N'Topics.InviteStudent', N'邀请学生进入课题', N'课题'
WHERE NOT EXISTS (SELECT 1 FROM [Permissions] WHERE [Code] = N'Topics.InviteStudent');

INSERT INTO [Permissions] ([Id], [Code], [Name], [Group])
SELECT N'10000000-0000-0000-0000-000000000024', N'Invitations.ViewOwn', N'查看本人邀请', N'报名'
WHERE NOT EXISTS (SELECT 1 FROM [Permissions] WHERE [Code] = N'Invitations.ViewOwn');

INSERT INTO [Permissions] ([Id], [Code], [Name], [Group])
SELECT N'10000000-0000-0000-0000-000000000025', N'Invitations.Respond', N'处理本人邀请', N'报名'
WHERE NOT EXISTS (SELECT 1 FROM [Permissions] WHERE [Code] = N'Invitations.Respond');
GO

INSERT INTO [RolePermissions] ([RoleId], [PermissionId])
SELECT r.[Id], p.[Id]
FROM [Roles] r
JOIN [Permissions] p ON p.[Code] = N'Topics.InviteStudent'
WHERE r.[Code] = N'TEACHER'
  AND NOT EXISTS (
      SELECT 1 FROM [RolePermissions] rp
      WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id]
  );

INSERT INTO [RolePermissions] ([RoleId], [PermissionId])
SELECT r.[Id], p.[Id]
FROM [Roles] r
JOIN [Permissions] p ON p.[Code] IN (N'Invitations.ViewOwn', N'Invitations.Respond')
WHERE r.[Code] = N'STUDENT'
  AND NOT EXISTS (
      SELECT 1 FROM [RolePermissions] rp
      WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id]
  );
GO
