USE [BiSheEnrollment];
GO

-- 验证 1：每名学生最多一条 Approved。
SELECT [StudentId], COUNT(*) AS ApprovedCount
FROM [Applications]
WHERE [Status] = N'Approved'
GROUP BY [StudentId]
HAVING COUNT(*) > 1;

-- 验证 2：每个有效课题至少且仅有一名 Accepted 指导教师。
SELECT t.[Id], t.[Title],
       SUM(CASE WHEN tt.[AssignmentRole] = N'Primary' AND tt.[InvitationStatus] = N'Accepted' THEN 1 ELSE 0 END) AS PrimaryCount
FROM [Topics] t
LEFT JOIN [TopicTeachers] tt ON tt.[TopicId] = t.[Id]
WHERE t.[Status] <> N'Withdrawn'
GROUP BY t.[Id], t.[Title]
HAVING SUM(CASE WHEN tt.[AssignmentRole] = N'Primary' AND tt.[InvitationStatus] = N'Accepted' THEN 1 ELSE 0 END) <> 1;

-- 验证 3：课题录取人数不超过名额上限。
SELECT t.[Id], t.[Title], t.[Capacity],
       SUM(CASE WHEN a.[Status] = N'Approved' THEN 1 ELSE 0 END) AS ApprovedCount
FROM [Topics] t
LEFT JOIN [Applications] a ON a.[TopicId] = t.[Id]
GROUP BY t.[Id], t.[Title], t.[Capacity]
HAVING SUM(CASE WHEN a.[Status] = N'Approved' THEN 1 ELSE 0 END) > t.[Capacity];
GO
