USE [BiSheEnrollment];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @AdminUserId uniqueidentifier = '20000000-0000-0000-0000-000000000001';
DECLARE @Teacher1Id uniqueidentifier = '20000000-0000-0000-0000-000000000101';
DECLARE @Teacher2Id uniqueidentifier = '20000000-0000-0000-0000-000000000102';
DECLARE @Teacher3Id uniqueidentifier = '20000000-0000-0000-0000-000000000103';
DECLARE @Student1Id uniqueidentifier = '20000000-0000-0000-0000-000000000201';
DECLARE @Student2Id uniqueidentifier = '20000000-0000-0000-0000-000000000202';
DECLARE @Student3Id uniqueidentifier = '20000000-0000-0000-0000-000000000203';
DECLARE @Student4Id uniqueidentifier = '20000000-0000-0000-0000-000000000204';
DECLARE @Student5Id uniqueidentifier = '20000000-0000-0000-0000-000000000205';
DECLARE @AdminRoleId uniqueidentifier = '30000000-0000-0000-0000-000000000001';
DECLARE @TeacherRoleId uniqueidentifier = '30000000-0000-0000-0000-000000000002';
DECLARE @StudentRoleId uniqueidentifier = '30000000-0000-0000-0000-000000000003';
DECLARE @BatchId uniqueidentifier = '40000000-0000-0000-0000-000000000001';
DECLARE @Topic1Id uniqueidentifier = '50000000-0000-0000-0000-000000000001';
DECLARE @Topic2Id uniqueidentifier = '50000000-0000-0000-0000-000000000002';
DECLARE @Topic3Id uniqueidentifier = '50000000-0000-0000-0000-000000000003';
DECLARE @Topic4Id uniqueidentifier = '50000000-0000-0000-0000-000000000004';
DECLARE @Topic5Id uniqueidentifier = '50000000-0000-0000-0000-000000000005';
DECLARE @Topic6Id uniqueidentifier = '50000000-0000-0000-0000-000000000006';
DECLARE @Now datetimeoffset = SYSDATETIMEOFFSET();

-- 权限点目录
INSERT INTO [Permissions] ([Id], [Code], [Name], [Group]) VALUES
('10000000-0000-0000-0000-000000000001', N'Dashboard.View', N'查看工作台', N'基础'),
('10000000-0000-0000-0000-000000000002', N'Topics.View', N'浏览课题', N'课题'),
('10000000-0000-0000-0000-000000000003', N'Topics.Create', N'发布课题', N'课题'),
('10000000-0000-0000-0000-000000000004', N'Topics.ManageOwn', N'管理本人参与课题', N'课题'),
('10000000-0000-0000-0000-000000000005', N'Topics.Withdraw', N'撤回课题', N'课题'),
('10000000-0000-0000-0000-000000000006', N'Applications.Submit', N'提交报名', N'报名'),
('10000000-0000-0000-0000-000000000007', N'Applications.WithdrawOwn', N'撤回待审核报名', N'报名'),
('10000000-0000-0000-0000-000000000008', N'Applications.ViewOwn', N'查看本人报名', N'报名'),
('10000000-0000-0000-0000-000000000009', N'Applications.Review', N'审核报名', N'审核'),
('10000000-0000-0000-0000-000000000010', N'Applications.Exit', N'办理退出', N'审核'),
('10000000-0000-0000-0000-000000000011', N'StudentResult.View', N'查看毕设归属', N'学生'),
('10000000-0000-0000-0000-000000000012', N'TeacherStudents.View', N'查看指导的学生', N'教师'),
('10000000-0000-0000-0000-000000000013', N'Users.Manage', N'维护用户', N'系统'),
('10000000-0000-0000-0000-000000000014', N'Roles.Manage', N'维护角色与授权', N'系统'),
('10000000-0000-0000-0000-000000000015', N'Batches.Manage', N'维护批次', N'系统'),
('10000000-0000-0000-0000-000000000016', N'Statistics.View', N'查看全局统计', N'统计'),
('10000000-0000-0000-0000-000000000017', N'Logs.View', N'查看操作日志', N'系统'),
('10000000-0000-0000-0000-000000000018', N'Joint.Invite', N'邀请联合指导', N'联合指导'),
('10000000-0000-0000-0000-000000000019', N'Joint.Respond', N'处理联合指导邀请', N'联合指导'),
('10000000-0000-0000-0000-000000000020', N'Joint.Manage', N'维护联合指导教师', N'联合指导'),
('10000000-0000-0000-0000-000000000021', N'Results.Publish', N'发布最终结果', N'统计'),
('10000000-0000-0000-0000-000000000022', N'ExitRecords.View', N'查看退出记录', N'统计');

-- 内置角色
INSERT INTO [Roles] ([Id], [Code], [Name], [Description], [IsSystem]) VALUES
(@AdminRoleId, N'ADMIN', N'管理员', N'负责系统配置、授权、批次与统计。', 1),
(@TeacherRoleId, N'TEACHER', N'教师', N'发布课题、审核报名并参与联合指导。', 1),
(@StudentRoleId, N'STUDENT', N'学生', N'浏览课题、提交报名并查看最终归属。', 1);

-- 角色授权（RBAC0：角色与权限通过数据配置）
INSERT INTO [RolePermissions] ([RoleId], [PermissionId])
SELECT @AdminRoleId, p.[Id] FROM [Permissions] p
WHERE p.[Code] IN (
    N'Dashboard.View', N'Topics.View', N'Users.Manage', N'Roles.Manage', N'Batches.Manage',
    N'Statistics.View', N'Logs.View', N'Results.Publish', N'ExitRecords.View'
);

INSERT INTO [RolePermissions] ([RoleId], [PermissionId])
SELECT @TeacherRoleId, p.[Id] FROM [Permissions] p
WHERE p.[Code] IN (
    N'Dashboard.View', N'Topics.View', N'Topics.Create', N'Topics.ManageOwn', N'Topics.Withdraw',
    N'Applications.Review', N'Applications.Exit', N'TeacherStudents.View',
    N'Joint.Invite', N'Joint.Respond', N'Joint.Manage'
);

INSERT INTO [RolePermissions] ([RoleId], [PermissionId])
SELECT @StudentRoleId, p.[Id] FROM [Permissions] p
WHERE p.[Code] IN (
    N'Dashboard.View', N'Topics.View', N'Applications.Submit', N'Applications.WithdrawOwn',
    N'Applications.ViewOwn', N'StudentResult.View'
);

-- 测试账号：密码均使用 PBKDF2-SHA256（120000 次迭代，随机盐由应用生成）
INSERT INTO [Users] ([Id], [Account], [Name], [Email], [Major], [PasswordHash], [IsActive], [CreatedAt]) VALUES
(@AdminUserId, N'admin', N'教务管理员', N'admin@example.edu.cn', NULL,
 N'PBKDF2-SHA256$120000$QmlTaGVBZG1pblNhbHQwMQ==$YeZxNwk//WT+QBk9dEgdqwgDSn+iR/cNzq/b5Ii2uEI=', 1, @Now),
(@Teacher1Id, N't1001', N'陈立新', N't1001@example.edu.cn', NULL,
 N'PBKDF2-SHA256$120000$QmlTaGVUZWFjaGVyU2x0$4WQrEsXRJnt0/rmAPHKfi7gYMpRgVFEYQloDljhktag=', 1, @Now),
(@Teacher2Id, N't1002', N'周敏', N't1002@example.edu.cn', NULL,
 N'PBKDF2-SHA256$120000$QmlTaGVUZWFjaGVyU2x0$4WQrEsXRJnt0/rmAPHKfi7gYMpRgVFEYQloDljhktag=', 1, @Now),
(@Teacher3Id, N't1003', N'吴海峰', N't1003@example.edu.cn', NULL,
 N'PBKDF2-SHA256$120000$QmlTaGVUZWFjaGVyU2x0$4WQrEsXRJnt0/rmAPHKfi7gYMpRgVFEYQloDljhktag=', 1, @Now),
(@Student1Id, N's2023001', N'林安然', NULL, N'计算机科学与技术',
 N'PBKDF2-SHA256$120000$QmlTaGVTdHVkZW50U2x0$TmBKRCijRtPNuUH1zpIF2FtY6M947QOqJpdteaOe+5M=', 1, @Now),
(@Student2Id, N's2023002', N'赵子昂', NULL, N'软件工程',
 N'PBKDF2-SHA256$120000$QmlTaGVTdHVkZW50U2x0$TmBKRCijRtPNuUH1zpIF2FtY6M947QOqJpdteaOe+5M=', 1, @Now),
(@Student3Id, N's2023003', N'孙嘉言', NULL, N'人工智能',
 N'PBKDF2-SHA256$120000$QmlTaGVTdHVkZW50U2x0$TmBKRCijRtPNuUH1zpIF2FtY6M947QOqJpdteaOe+5M=', 1, @Now),
(@Student4Id, N's2023004', N'许清和', NULL, N'数据科学与大数据技术',
 N'PBKDF2-SHA256$120000$QmlTaGVTdHVkZW50U2x0$TmBKRCijRtPNuUH1zpIF2FtY6M947QOqJpdteaOe+5M=', 1, @Now),
(@Student5Id, N's2023005', N'沈知行', NULL, N'计算机科学与技术',
 N'PBKDF2-SHA256$120000$QmlTaGVTdHVkZW50U2x0$TmBKRCijRtPNuUH1zpIF2FtY6M947QOqJpdteaOe+5M=', 1, @Now);

INSERT INTO [UserRoles] ([UserId], [RoleId]) VALUES
(@AdminUserId, @AdminRoleId),
(@Teacher1Id, @TeacherRoleId),
(@Teacher2Id, @TeacherRoleId),
(@Teacher3Id, @TeacherRoleId),
(@Student1Id, @StudentRoleId),
(@Student2Id, @StudentRoleId),
(@Student3Id, @StudentRoleId),
(@Student4Id, @StudentRoleId),
(@Student5Id, @StudentRoleId);

-- 当前开放批次
INSERT INTO [Batches] (
    [Id], [AcademicYear], [Name], [RegistrationStart], [RegistrationEnd],
    [ReviewStart], [ReviewEnd], [StudentApplicationLimit], [IsOpen], [ResultsPublished], [CreatedAt]
) VALUES (
    @BatchId, N'2026-2027', N'2026-2027 学年本科毕业设计',
    DATEADD(day, -7, @Now), DATEADD(day, 30, @Now),
    DATEADD(day, -3, @Now), DATEADD(day, 45, @Now),
    3, 1, 0, @Now
);

-- 课题
INSERT INTO [Topics] ([Id], [BatchId], [Title], [Description], [Requirements], [Capacity], [Major], [Status], [CreatedAt], [UpdatedAt], [ClosedAt]) VALUES
(@Topic1Id, @BatchId, N'面向校园场景的多模态智能问答系统',
 N'围绕校园规章制度、课程信息与生活服务，构建可检索、可溯源的问答原型。',
 N'熟悉 C# 或 Python，掌握基础前端技术；每周至少参加一次项目讨论。',
 2, N'计算机科学与技术', N'Published', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), NULL),
(@Topic2Id, @BatchId, N'毕业设计报名流程的数据一致性研究',
 N'以师生双选为背景，研究并发报名、唯一录取与状态联动的实现方法。',
 N'具备数据库基础，能够阅读并解释事务隔离相关代码。',
 2, N'软件工程', N'Published', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), NULL),
(@Topic3Id, @BatchId, N'面向实验教学的轻量级知识图谱构建',
 N'抽取实验课程中的概念与依赖关系，形成可查询的知识图谱。',
 N'了解图数据库或 RDF，有较强的数据整理能力。',
 1, N'人工智能', N'Published', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), NULL),
(@Topic4Id, @BatchId, N'高校学情数据的可视化分析平台',
 N'设计交互式学情看板，支持课程、班级与时间维度的对比分析。',
 N'熟悉数据可视化和 SQL，能够完成基本的数据清洗。',
 3, N'数据科学与大数据技术', N'Published', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), NULL),
(@Topic5Id, @BatchId, N'可解释的课程推荐算法研究',
 N'结合学生画像与课程先修关系，研究兼顾准确率和解释性的推荐方法。',
 N'具备机器学习基础，能够独立完成实验与结果分析。',
 2, N'计算机科学与技术', N'Published', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), NULL),
(@Topic6Id, @BatchId, N'软件工程实践中的代码审查辅助工具',
 N'通过静态分析与审查记录，为课程项目提供可操作的代码质量建议。',
 N'熟悉 Git 与至少一种静态分析工具。',
 2, N'软件工程', N'Closed', DATEADD(day, -6, @Now), DATEADD(day, -1, @Now), DATEADD(day, -1, @Now));

-- 主指导与联合指导关系
INSERT INTO [TopicTeachers] ([Id], [TopicId], [TeacherId], [AssignmentRole], [InvitationStatus], [InvitedAt], [RespondedAt]) VALUES
('60000000-0000-0000-0000-000000000001', @Topic1Id, @Teacher1Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000002', @Topic1Id, @Teacher2Id, N'Joint', N'Accepted', DATEADD(day, -5, @Now), DATEADD(day, -5, @Now)),
('60000000-0000-0000-0000-000000000003', @Topic2Id, @Teacher2Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000004', @Topic3Id, @Teacher3Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000005', @Topic4Id, @Teacher1Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000006', @Topic5Id, @Teacher3Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000007', @Topic5Id, @Teacher1Id, N'Joint', N'Accepted', DATEADD(day, -5, @Now), DATEADD(day, -5, @Now)),
('60000000-0000-0000-0000-000000000008', @Topic6Id, @Teacher2Id, N'Primary', N'Accepted', DATEADD(day, -6, @Now), DATEADD(day, -6, @Now)),
('60000000-0000-0000-0000-000000000009', @Topic4Id, @Teacher3Id, N'Joint', N'Pending', DATEADD(hour, -18, @Now), NULL);

-- 示例报名。筛选唯一索引限定每名学生最多一条 Approved 记录。
INSERT INTO [Applications] (
    [Id], [TopicId], [StudentId], [Statement], [Status], [ReviewComment], [ReviewedBy],
    [ReviewedAt], [StatusReason], [ExitedBy], [ExitedAt], [ExitReason], [CreatedAt]
) VALUES
('70000000-0000-0000-0000-000000000001', @Topic1Id, @Student1Id,
 N'参与过校学生会信息化项目，希望将检索与问答技术应用到真实校园服务中。',
 N'Approved', NULL, @Teacher1Id, DATEADD(day, -2, @Now), NULL, NULL, NULL, NULL, DATEADD(day, -4, @Now)),
('70000000-0000-0000-0000-000000000002', @Topic1Id, @Student2Id,
 N'有 ASP.NET Core 项目经验，愿意负责后端接口和评测数据整理。',
 N'Pending', NULL, NULL, NULL, NULL, NULL, NULL, NULL, DATEADD(day, -3, @Now)),
('70000000-0000-0000-0000-000000000003', @Topic1Id, @Student3Id,
 N'修读过自然语言处理课程，希望重点参与意图识别模块。',
 N'Pending', NULL, NULL, NULL, NULL, NULL, NULL, NULL, DATEADD(day, -2, @Now)),
('70000000-0000-0000-0000-000000000004', @Topic2Id, @Student4Id,
 N'希望从数据库事务与并发控制的角度完成研究。',
 N'Rejected', N'当前基础尚不足以支撑该方向，建议先补充数据库课程项目。', @Teacher2Id,
 DATEADD(day, -1, @Now), NULL, NULL, NULL, NULL, DATEADD(day, -3, @Now)),
('70000000-0000-0000-0000-000000000005', @Topic2Id, @Student5Id,
 N'已修读数据库系统，能够完成并发压力和异常恢复测试。',
 N'Pending', NULL, NULL, NULL, NULL, NULL, NULL, NULL, DATEADD(hour, -9, @Now)),
('70000000-0000-0000-0000-000000000006', @Topic4Id, @Student2Id,
 N'熟悉 ECharts 和 Power BI，希望参与从数据清洗到看板呈现的完整流程。',
 N'Pending', NULL, NULL, NULL, NULL, NULL, NULL, NULL, DATEADD(hour, -5, @Now));

-- 初始审计记录
INSERT INTO [AuditLogs] ([Id], [UserId], [Action], [EntityType], [EntityId], [Detail], [IpAddress], [CreatedAt]) VALUES
('80000000-0000-0000-0000-000000000001', @Teacher1Id, N'审核通过', N'Application',
 N'70000000-0000-0000-0000-000000000001', N'陈立新审核通过林安然对“面向校园场景的多模态智能问答系统”的报名。', NULL, DATEADD(day, -2, @Now)),
('80000000-0000-0000-0000-000000000002', @Teacher2Id, N'审核不通过', N'Application',
 N'70000000-0000-0000-0000-000000000004', N'周敏审核许清和的报名，并填写了审核意见。', NULL, DATEADD(day, -1, @Now)),
('80000000-0000-0000-0000-000000000003', @Teacher1Id, N'邀请联合指导', N'Topic',
 N'50000000-0000-0000-0000-000000000001', N'邀请周敏联合指导“面向校园场景的多模态智能问答系统”。', NULL, DATEADD(day, -5, @Now));

COMMIT TRANSACTION;
GO

SELECT N'用户' AS [对象], COUNT(*) AS [数量] FROM [Users]
UNION ALL SELECT N'角色', COUNT(*) FROM [Roles]
UNION ALL SELECT N'权限点', COUNT(*) FROM [Permissions]
UNION ALL SELECT N'课题', COUNT(*) FROM [Topics]
UNION ALL SELECT N'报名', COUNT(*) FROM [Applications];
GO
