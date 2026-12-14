USE [BiSheEnrollment];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- 先移除已删除权限点的角色关联，再移除权限点。
DELETE rp
FROM [RolePermissions] rp
INNER JOIN [Permissions] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] IN (N'Joint.Invite', N'Joint.Respond', N'Joint.Manage');

DELETE FROM [Permissions]
WHERE [Code] IN (N'Joint.Invite', N'Joint.Respond', N'Joint.Manage');

-- 仅保留主指导教师记录。
DELETE FROM [TopicTeachers]
WHERE [AssignmentRole] <> N'Primary'
   OR [InvitationStatus] <> N'Accepted';

COMMIT TRANSACTION;
GO
