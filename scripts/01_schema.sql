USE [BiSheEnrollment];
GO

CREATE TABLE [Batches] (
    [Id] uniqueidentifier NOT NULL,
    [AcademicYear] nvarchar(20) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [RegistrationStart] datetimeoffset NOT NULL,
    [RegistrationEnd] datetimeoffset NOT NULL,
    [ReviewStart] datetimeoffset NOT NULL,
    [ReviewEnd] datetimeoffset NOT NULL,
    [StudentApplicationLimit] int NOT NULL,
    [IsOpen] bit NOT NULL,
    [ResultsPublished] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Batches] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Permissions] (
    [Id] uniqueidentifier NOT NULL,
    [Code] nvarchar(80) NOT NULL,
    [Name] nvarchar(80) NOT NULL,
    [Group] nvarchar(40) NOT NULL,
    CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Roles] (
    [Id] uniqueidentifier NOT NULL,
    [Code] nvarchar(40) NOT NULL,
    [Name] nvarchar(60) NOT NULL,
    [Description] nvarchar(300) NULL,
    [IsSystem] bit NOT NULL,
    CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Users] (
    [Id] uniqueidentifier NOT NULL,
    [Account] nvarchar(40) NOT NULL,
    [Name] nvarchar(60) NOT NULL,
    [Email] nvarchar(120) NULL,
    [Major] nvarchar(80) NULL,
    [PasswordHash] nvarchar(300) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Topics] (
    [Id] uniqueidentifier NOT NULL,
    [BatchId] uniqueidentifier NOT NULL,
    [Title] nvarchar(150) NOT NULL,
    [Description] nvarchar(2000) NOT NULL,
    [Requirements] nvarchar(1000) NOT NULL,
    [Capacity] int NOT NULL,
    [Major] nvarchar(80) NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [ClosedAt] datetimeoffset NULL,
    CONSTRAINT [PK_Topics] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Topics_Batches_BatchId] FOREIGN KEY ([BatchId]) REFERENCES [Batches] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [RolePermissions] (
    [RoleId] uniqueidentifier NOT NULL,
    [PermissionId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
    CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AuditLogs] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NULL,
    [Action] nvarchar(80) NOT NULL,
    [EntityType] nvarchar(60) NOT NULL,
    [EntityId] nvarchar(80) NULL,
    [Detail] nvarchar(1000) NOT NULL,
    [IpAddress] nvarchar(80) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [UserRoles] (
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Applications] (
    [Id] uniqueidentifier NOT NULL,
    [TopicId] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [Statement] nvarchar(2000) NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [ReviewComment] nvarchar(500) NULL,
    [ReviewedBy] uniqueidentifier NULL,
    [ReviewedAt] datetimeoffset NULL,
    [StatusReason] nvarchar(300) NULL,
    [ExitedBy] uniqueidentifier NULL,
    [ExitedAt] datetimeoffset NULL,
    [ExitReason] nvarchar(500) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Applications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Applications_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Applications_Users_ExitedBy] FOREIGN KEY ([ExitedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Applications_Users_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Applications_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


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
GO


CREATE TABLE [TopicTeachers] (
    [Id] uniqueidentifier NOT NULL,
    [TopicId] uniqueidentifier NOT NULL,
    [TeacherId] uniqueidentifier NOT NULL,
    [AssignmentRole] nvarchar(20) NOT NULL,
    [InvitationStatus] nvarchar(20) NOT NULL,
    [InvitedAt] datetimeoffset NOT NULL,
    [RespondedAt] datetimeoffset NULL,
    CONSTRAINT [PK_TopicTeachers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TopicTeachers_Topics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [Topics] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_TopicTeachers_Users_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE INDEX [IX_Applications_ExitedBy] ON [Applications] ([ExitedBy]);
GO


CREATE INDEX [IX_Applications_ReviewedBy] ON [Applications] ([ReviewedBy]);
GO


CREATE UNIQUE INDEX [IX_Applications_TopicId_StudentId] ON [Applications] ([TopicId], [StudentId]);
GO


CREATE UNIQUE INDEX [UX_Applications_OneApprovedPerStudent] ON [Applications] ([StudentId]) WHERE [Status] = 'Approved';
GO


CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
GO


CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs] ([UserId]);
GO


CREATE UNIQUE INDEX [IX_Batches_AcademicYear] ON [Batches] ([AcademicYear]);
GO


CREATE UNIQUE INDEX [IX_Permissions_Code] ON [Permissions] ([Code]);
GO


CREATE INDEX [IX_RolePermissions_PermissionId] ON [RolePermissions] ([PermissionId]);
GO


CREATE UNIQUE INDEX [IX_Roles_Code] ON [Roles] ([Code]);
GO


CREATE INDEX [IX_Topics_BatchId_Status] ON [Topics] ([BatchId], [Status]);
GO


CREATE INDEX [IX_TopicInvitations_InvitedBy] ON [TopicInvitations] ([InvitedBy]);
GO


CREATE INDEX [IX_TopicInvitations_StudentId_Status] ON [TopicInvitations] ([StudentId], [Status]);
GO


CREATE UNIQUE INDEX [UX_TopicInvitations_OnePending] ON [TopicInvitations] ([TopicId], [StudentId]) WHERE [Status] = 'Pending';
GO


CREATE INDEX [IX_TopicTeachers_TeacherId] ON [TopicTeachers] ([TeacherId]);
GO


CREATE UNIQUE INDEX [IX_TopicTeachers_TopicId_TeacherId] ON [TopicTeachers] ([TopicId], [TeacherId]);
GO


CREATE INDEX [IX_UserRoles_RoleId] ON [UserRoles] ([RoleId]);
GO


CREATE UNIQUE INDEX [IX_Users_Account] ON [Users] ([Account]);
GO


