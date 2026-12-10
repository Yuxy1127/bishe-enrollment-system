using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

public sealed class DbInitializer(AppDbContext db)
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        var now = DateTimeOffset.Now;
        var permissions = PermissionCodes.All.Select(x => new Permission
        {
            Code = x.Code,
            Name = x.Name,
            Group = x.Group
        }).ToList();
        await db.Permissions.AddRangeAsync(permissions, ct);

        var adminRole = new Role { Code = "ADMIN", Name = "管理员", Description = "负责系统配置、授权、批次与统计。", IsSystem = true };
        var teacherRole = new Role { Code = "TEACHER", Name = "教师", Description = "发布课题、审核报名并参与联合指导。", IsSystem = true };
        var studentRole = new Role { Code = "STUDENT", Name = "学生", Description = "浏览课题、提交报名并查看最终归属。", IsSystem = true };
        await db.Roles.AddRangeAsync([adminRole, teacherRole, studentRole], ct);

        void Grant(Role role, params string[] codes)
        {
            foreach (var permission in permissions.Where(x => codes.Contains(x.Code)))
            {
                db.RolePermissions.Add(new RolePermission { Role = role, Permission = permission });
            }
        }

        Grant(adminRole,
            PermissionCodes.DashboardView, PermissionCodes.TopicsView, PermissionCodes.UsersManage,
            PermissionCodes.RolesManage, PermissionCodes.BatchesManage, PermissionCodes.StatisticsView,
            PermissionCodes.LogsView, PermissionCodes.ResultsPublish, PermissionCodes.ExitRecordsView);
        Grant(teacherRole,
            PermissionCodes.DashboardView, PermissionCodes.TopicsView, PermissionCodes.TopicsCreate,
            PermissionCodes.TopicsManageOwn, PermissionCodes.TopicsWithdraw, PermissionCodes.ApplicationsReview,
            PermissionCodes.ApplicationsExit, PermissionCodes.TeacherStudentsView, PermissionCodes.JointInvite,
            PermissionCodes.JointRespond, PermissionCodes.JointManage);
        Grant(studentRole,
            PermissionCodes.DashboardView, PermissionCodes.TopicsView, PermissionCodes.ApplicationsSubmit,
            PermissionCodes.ApplicationsWithdrawOwn, PermissionCodes.ApplicationsViewOwn, PermissionCodes.StudentResultView);

        var adminPassword = PasswordHasher.Hash("Admin@123");
        var teacherPassword = PasswordHasher.Hash("Teacher@123");
        var studentPassword = PasswordHasher.Hash("Student@123");

        var admin = new AppUser { Account = "admin", Name = "教务管理员", Email = "admin@example.edu.cn", PasswordHash = adminPassword };
        var t1 = new AppUser { Account = "t1001", Name = "陈立新", Email = "t1001@example.edu.cn", PasswordHash = teacherPassword };
        var t2 = new AppUser { Account = "t1002", Name = "周敏", Email = "t1002@example.edu.cn", PasswordHash = teacherPassword };
        var t3 = new AppUser { Account = "t1003", Name = "吴海峰", Email = "t1003@example.edu.cn", PasswordHash = teacherPassword };
        var s1 = new AppUser { Account = "s2023001", Name = "林安然", Major = "计算机科学与技术", PasswordHash = studentPassword };
        var s2 = new AppUser { Account = "s2023002", Name = "赵子昂", Major = "软件工程", PasswordHash = studentPassword };
        var s3 = new AppUser { Account = "s2023003", Name = "孙嘉言", Major = "人工智能", PasswordHash = studentPassword };
        var s4 = new AppUser { Account = "s2023004", Name = "许清和", Major = "数据科学与大数据技术", PasswordHash = studentPassword };
        var s5 = new AppUser { Account = "s2023005", Name = "沈知行", Major = "计算机科学与技术", PasswordHash = studentPassword };
        await db.Users.AddRangeAsync([admin, t1, t2, t3, s1, s2, s3, s4, s5], ct);

        db.UserRoles.AddRange(
            new UserRole { User = admin, Role = adminRole },
            new UserRole { User = t1, Role = teacherRole },
            new UserRole { User = t2, Role = teacherRole },
            new UserRole { User = t3, Role = teacherRole },
            new UserRole { User = s1, Role = studentRole },
            new UserRole { User = s2, Role = studentRole },
            new UserRole { User = s3, Role = studentRole },
            new UserRole { User = s4, Role = studentRole },
            new UserRole { User = s5, Role = studentRole });

        var batch = new Batch
        {
            AcademicYear = "2026-2027",
            Name = "2026-2027 学年本科毕业设计",
            RegistrationStart = now.AddDays(-7),
            RegistrationEnd = now.AddDays(30),
            ReviewStart = now.AddDays(-3),
            ReviewEnd = now.AddDays(45),
            StudentApplicationLimit = 3,
            IsOpen = true
        };
        await db.Batches.AddAsync(batch, ct);

        Topic NewTopic(string title, string description, string requirements, int capacity, string major, AppUser primary, params AppUser[] joints)
        {
            var topic = new Topic
            {
                Batch = batch,
                Title = title,
                Description = description,
                Requirements = requirements,
                Capacity = capacity,
                Major = major,
                Status = TopicStatus.Published,
                CreatedAt = now.AddDays(-6),
                UpdatedAt = now.AddDays(-1)
            };
            db.TopicTeachers.Add(new TopicTeacher
            {
                Topic = topic,
                Teacher = primary,
                AssignmentRole = TeacherAssignmentRole.Primary,
                InvitationStatus = InvitationStatus.Accepted,
                InvitedAt = now.AddDays(-6),
                RespondedAt = now.AddDays(-6)
            });
            foreach (var joint in joints)
            {
                db.TopicTeachers.Add(new TopicTeacher
                {
                    Topic = topic,
                    Teacher = joint,
                    AssignmentRole = TeacherAssignmentRole.Joint,
                    InvitationStatus = InvitationStatus.Accepted,
                    InvitedAt = now.AddDays(-5),
                    RespondedAt = now.AddDays(-5)
                });
            }
            return topic;
        }

        var topic1 = NewTopic(
            "面向校园场景的多模态智能问答系统",
            "围绕校园规章制度、课程信息与生活服务，构建可检索、可溯源的问答原型。",
            "熟悉 C# 或 Python，掌握基础前端技术；每周至少参加一次项目讨论。",
            2, "计算机科学与技术", t1, t2);
        var topic2 = NewTopic(
            "毕业设计报名流程的数据一致性研究",
            "以师生双选为背景，研究并发报名、唯一录取与状态联动的实现方法。",
            "具备数据库基础，能够阅读并解释事务隔离相关代码。",
            2, "软件工程", t2);
        var topic3 = NewTopic(
            "面向实验教学的轻量级知识图谱构建",
            "抽取实验课程中的概念与依赖关系，形成可查询的知识图谱。",
            "了解图数据库或 RDF，有较强的数据整理能力。",
            1, "人工智能", t3);
        var topic4 = NewTopic(
            "高校学情数据的可视化分析平台",
            "设计交互式学情看板，支持课程、班级与时间维度的对比分析。",
            "熟悉数据可视化和 SQL，能够完成基本的数据清洗。",
            3, "数据科学与大数据技术", t1);
        var topic5 = NewTopic(
            "可解释的课程推荐算法研究",
            "结合学生画像与课程先修关系，研究兼顾准确率和解释性的推荐方法。",
            "具备机器学习基础，能够独立完成实验与结果分析。",
            2, "计算机科学与技术", t3, t1);
        var closedTopic = NewTopic(
            "软件工程实践中的代码审查辅助工具",
            "通过静态分析与审查记录，为课程项目提供可操作的代码质量建议。",
            "熟悉 Git 与至少一种静态分析工具。",
            2, "软件工程", t2);
        closedTopic.Status = TopicStatus.Closed;
        closedTopic.ClosedAt = now.AddDays(-1);
        await db.Topics.AddRangeAsync([topic1, topic2, topic3, topic4, topic5, closedTopic], ct);

        var pendingInvite = new TopicTeacher
        {
            Topic = topic4,
            Teacher = t3,
            AssignmentRole = TeacherAssignmentRole.Joint,
            InvitationStatus = InvitationStatus.Pending,
            InvitedAt = now.AddHours(-18)
        };
        db.TopicTeachers.Add(pendingInvite);

        db.Applications.AddRange(
            new DomainApplication
            {
                Topic = topic1, Student = s1, Status = ApplicationStatus.Approved,
                Statement = "参与过校学生会信息化项目，希望将检索与问答技术应用到真实校园服务中。",
                ReviewedBy = t1.Id, Reviewer = t1, ReviewedAt = now.AddDays(-2), CreatedAt = now.AddDays(-4)
            },
            new DomainApplication
            {
                Topic = topic1, Student = s2, Status = ApplicationStatus.Pending,
                Statement = "有 ASP.NET Core 项目经验，愿意负责后端接口和评测数据整理。", CreatedAt = now.AddDays(-3)
            },
            new DomainApplication
            {
                Topic = topic1, Student = s3, Status = ApplicationStatus.Pending,
                Statement = "修读过自然语言处理课程，希望重点参与意图识别模块。", CreatedAt = now.AddDays(-2)
            },
            new DomainApplication
            {
                Topic = topic2, Student = s4, Status = ApplicationStatus.Rejected,
                Statement = "希望从数据库事务与并发控制的角度完成研究。",
                ReviewComment = "当前基础尚不足以支撑该方向，建议先补充数据库课程项目。",
                ReviewedBy = t2.Id, Reviewer = t2, ReviewedAt = now.AddDays(-1), CreatedAt = now.AddDays(-3)
            },
            new DomainApplication
            {
                Topic = topic2, Student = s5, Status = ApplicationStatus.Pending,
                Statement = "已修读数据库系统，能够完成并发压力和异常恢复测试。", CreatedAt = now.AddHours(-9)
            },
            new DomainApplication
            {
                Topic = topic4, Student = s2, Status = ApplicationStatus.Pending,
                Statement = "熟悉 ECharts 和 Power BI，希望参与从数据清洗到看板呈现的完整流程。", CreatedAt = now.AddHours(-5)
            });

        db.AuditLogs.AddRange(
            new AuditLog
            {
                User = t1, Action = "审核通过", EntityType = "Application", EntityId = "seed-app-1",
                Detail = "陈立新审核通过林安然对“面向校园场景的多模态智能问答系统”的报名。", CreatedAt = now.AddDays(-2)
            },
            new AuditLog
            {
                User = t2, Action = "审核不通过", EntityType = "Application", EntityId = "seed-app-4",
                Detail = "周敏审核许清和的报名，并填写了审核意见。", CreatedAt = now.AddDays(-1)
            },
            new AuditLog
            {
                User = t1, Action = "邀请联合指导", EntityType = "Topic", EntityId = topic1.Id.ToString(),
                Detail = "邀请周敏联合指导“面向校园场景的多模态智能问答系统”。", CreatedAt = now.AddDays(-5)
            });

        await db.SaveChangesAsync(ct);
    }
}
