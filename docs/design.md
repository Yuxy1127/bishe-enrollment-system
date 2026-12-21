# 毕设报名管理系统设计文档

## 1. 架构与分层

系统采用 ASP.NET Core MVC + SQL Server，按依赖方向分为四个项目：

| 层 | 项目 | 职责 |
|---|---|---|
| 领域层 | `BiShe.Domain` | 实体、枚举、权限点常量、状态定义，不依赖 Web 或数据库 |
| 应用层 | `BiShe.Application` | DTO、服务契约、`ServiceResult`，定义用例边界 |
| 基础设施层 | `BiShe.Infrastructure` | EF Core 映射、SQL Server 事务、查询、PBKDF2 密码哈希、种子数据 |
| 展示层 | `BiShe.Web` | MVC 控制器、权限策略、表单校验、Razor 页面、CSS/JS |

Web 只依赖应用接口；应用接口由基础设施实现。角色名称不参与授权判断，所有功能入口通过权限点判断。

### 1.1 一条跨层调用数据流

以“教师审核通过一份报名”为例：

1. 浏览器向 `POST /Applications/Review` 提交报名 ID、审核结果和意见。
2. `ApplicationsController.Review` 上的 `RequirePermission(Applications.Review)` 触发 `PermissionAuthorizationHandler`。
3. 权限处理器通过 `IAccountService` 查询 `UserRoles → RolePermissions → Permissions`，确认当前用户拥有 `Applications.Review`。
4. 控制器调用 `IEnrollmentService.ReviewAsync`。
5. `EnrollmentService` 开启 `Serializable` 事务；SQL Server 下使用 `UPDLOCK, ROWLOCK` 锁定报名和课题记录。
6. 服务检查当前教师是该课题的已接受指导教师，再校验审核时间、报名状态、课题名额和学生的已有录取。
7. 通过后写入 `Applications.Status = Approved`，并把该学生其余 `Pending` 报名更新为 `Invalidated`，原因写为“已被其他课题录取”。
8. 同一事务写入 `AuditLogs`，提交后返回结果。
9. 控制器写入提示信息并重定向，页面重新读取审核列表。

## 2. 类图

![系统核心实体类图](diagrams/system-class-diagram.png)

高清源文件：

- [PNG 图片](diagrams/system-class-diagram.png)
- [SVG 矢量图](diagrams/system-class-diagram.svg)

对应的 Mermaid 源如下：

```mermaid
classDiagram
    class AppUser {
      +Guid Id
      +string Account
      +string Name
      +string PasswordHash
      +bool IsActive
    }
    class Role {
      +Guid Id
      +string Code
      +string Name
    }
    class Permission {
      +Guid Id
      +string Code
      +string Name
    }
    class UserRole
    class RolePermission
    class Batch {
      +Guid Id
      +string AcademicYear
      +DateTimeOffset RegistrationStart
      +DateTimeOffset RegistrationEnd
      +int StudentApplicationLimit
    }
    class Topic {
      +Guid Id
      +string Title
      +int Capacity
      +TopicStatus Status
    }
    class TopicTeacher {
      +Guid TopicId
      +Guid TeacherId
    }
    class Application {
      +ApplicationStatus Status
      +string Statement
      +string ReviewComment
      +string ExitReason
    }
    class TopicInvitation {
      +Guid TopicId
      +Guid StudentId
      +Guid InvitedBy
      +TopicInvitationStatus Status
      +string Message
      +DateTimeOffset? ResolvedAt
    }
    class AuditLog {
      +string Action
      +string EntityType
      +string Detail
    }

    AppUser "1" -- "*" UserRole
    Role "1" -- "*" UserRole
    Role "1" -- "*" RolePermission
    Permission "1" -- "*" RolePermission
    Batch "1" -- "*" Topic
    Topic "1" -- "*" TopicTeacher
    AppUser "1" -- "*" TopicTeacher : 教师
    Topic "1" -- "*" Application
    AppUser "1" -- "*" Application : 学生
    Topic "1" -- "*" TopicInvitation
    AppUser "1" -- "*" TopicInvitation : 被邀请学生
    AppUser "1" -- "*" TopicInvitation : 邀请教师
    AppUser "0..1" -- "*" Application : 审核/退出办理
    AppUser "0..1" -- "*" AuditLog
```

关系基数说明：

- 用户与角色多对多，角色与权限多对多，符合 RBAC0。
- 一个批次包含多个课题，一个课题属于一个批次。
- 一个课题由一名指导教师负责；`TopicTeacher(TopicId, TeacherId)` 唯一约束保留课题与教师的关联关系。
- 一个课题有多份报名；同一学生对同一课题最多一份报名。
- 一名学生最多一条 `Approved` 报名，由 SQL Server 过滤唯一索引保证。

## 3. 状态机

### 3.1 报名状态

```mermaid
stateDiagram-v2
    [*] --> Pending: 学生在开放期内提交
    Pending --> Withdrawn: 学生主动撤回
    Pending --> Approved: 教师审核通过
    Pending --> Rejected: 教师审核不通过
    Pending --> Invalidated: 被其他课题录取
    Pending --> Invalidated: 课题撤回
    Approved --> Exited: 指导教师办理退出
    Withdrawn --> [*]
    Rejected --> [*]
    Invalidated --> [*]
    Exited --> [*]
```

`Withdrawn` 与 `Invalidated` 分开存储，界面分别显示“已撤回”和“已失效”，不会混淆。

### 3.2 课题状态

```mermaid
stateDiagram-v2
    [*] --> Published: 教师发布
    Published --> Closed: 教师手动关闭
    Published --> Withdrawn: 教师撤回
    Closed --> Withdrawn: 无人录取时可撤回
    Published --> [*]
    Closed --> [*]
    Withdrawn --> [*]
```

“已满额”是计算状态，由 `ApprovedCount >= Capacity` 得出；服务端在提交与审核时都会重新校验，不能依赖界面显示。

## 4. 角色—权限矩阵

| 权限点 | 管理员 | 教师 | 学生 |
|---|:---:|:---:|:---:|
| Dashboard.View | ✓ | ✓ | ✓ |
| Topics.View | ✓ | ✓ | ✓ |
| Topics.Create |  | ✓ |  |
| Topics.ManageOwn |  | ✓ |  |
| Topics.Withdraw |  | ✓ |  |
| Topics.InviteStudent |  | ✓ |  |
| Invitations.ViewOwn |  |  | ✓ |
| Invitations.Respond |  |  | ✓ |
| Applications.Submit |  |  | ✓ |
| Applications.WithdrawOwn |  |  | ✓ |
| Applications.ViewOwn |  |  | ✓ |
| Applications.Review |  | ✓ |  |
| Applications.Exit |  | ✓ |  |
| StudentResult.View |  |  | ✓ |
| TeacherStudents.View |  | ✓ |  |
| Users.Manage | ✓ |  |  |
| Roles.Manage | ✓ |  |  |
| Batches.Manage | ✓ |  |  |
| Statistics.View | ✓ |  |  |
| Logs.View | ✓ |  |  |
| Results.Publish | ✓ |  |  |
| ExitRecords.View | ✓ |  |  |

矩阵来自数据库中的 `RolePermissions`，不在代码中按角色名判断。管理员新增角色后，可在“角色与授权”页面勾选权限并立即生效。

## 5. 非功能性需求

| 质量特性 | 非功能性需求 | 可验证判据 |
|---|---|---|
| 性能效率 | 课题列表与筛选页在 1000 个课题、5000 份报名数据下可用 | Chrome/Edge 本地环境首屏服务端响应不超过 2 秒；列表每页 8 条；`Topics(BatchId, Status)`、报名状态字段有索引 |
| 可靠性 | 并发审核同一学生时最多一条成功 | 两名教师同时审核同一学生不同课题，数据库过滤唯一索引 `UX_Applications_OneApprovedPerStudent` 与事务保证只有一条 `Approved`；失败方收到并发冲突提示 |
| 可靠性 | 并发报名和审核不能突破课题名额 | SQL Server 事务隔离级别为 `Serializable`，关键课题行使用 `UPDLOCK, ROWLOCK`；20 路并发测试后 `ApprovedCount <= Capacity` |
| 安全性 | 密码不得明文存储 | 数据库仅保存 `PBKDF2-SHA256$120000$盐$哈希`；SHA-256、120000 次迭代、16 字节随机盐 |
| 安全性 | 越权访问被服务端拒绝 | 非该课题教师访问报名审核接口返回拒绝，不返回其他课题数据；页面菜单隐藏不作为授权依据 |
| 安全性 | 审核与退出可追溯到人 | 每次审核通过、审核不通过、办理退出写入 `AuditLogs`，包含执行人、对象、时间、详情 |
| 易用性 | 登录后完成一次审核不超过 4 次点击 | 登录 → “报名审核” → “审核” → 确认，共 4 次点击 |
| 可维护性 | 新增角色并授权无需修改或重新编译代码 | 管理员创建角色并勾选权限后，新账号分配该角色即可访问对应功能 |
| 兼容性 | Chrome / Edge 最新版在 1366×768 和 390×844 下无横向滚动 | Playwright 已检查登录、工作台、课题库、统计、审核和移动端页面，`document.body.scrollWidth <= window.innerWidth` |
| 可移植性 | 按 README 在 30 分钟内完成部署 | 安装 .NET 9 SDK 与 SQL Server；执行 3 个 SQL 脚本；修改连接串后 `dotnet run` 即可 |

## 6. 设计规范

| 编号 | 规范 | 实现位置 |
|---|---|---|
| UI-01 | 应用使用固定左侧导航（桌面 238px）和顶部上下文栏，内容区最大宽度 1560px | `_Layout.cshtml`、`.app-shell`、`.sidebar` |
| UI-02 | 所有列表页按“搜索/筛选 → 表格 → 分页”排列；每页 8 条课题 | `Topics/Index.cshtml`、`.filter-panel`、`.table-panel`、`.pagination` |
| UI-03 | 表格仅用于展示数据，不用于页面布局；页面主体使用 Grid/Flex | 所有 `Views/*.cshtml` 与 `site.css` |
| UI-04 | 表单统一使用两列网格，介绍/要求字段跨两列；输入、失焦和提交时即时显示校验反馈 | `_TopicForm.cshtml`、`.form-grid`、`site.js`、DataAnnotations |
| UI-05 | 破坏性操作必须先弹出确认对话框，确认后才提交 | `data-confirm` 表单与 `#confirmDialog`，见 `site.js` |
| UI-06 | 报名状态使用固定颜色徽标：待审核金色、已录取绿色、未通过红色、失效棕金色、退出灰紫色 | `AppUi.ApplicationStatusClass`、`.status-*` |
| UI-07 | 时间统一显示为 `yyyy-MM-dd HH:mm`，空值显示 `—` | `AppUi.DateTimeText`、`AppUi.ShortDate` |
| UI-08 | 没有数据时展示带标题与说明的空态，不显示空表格 | `_EmptyState.cshtml`、`.empty-state` |
| UI-09 | 表格操作入口集中在末列，文字链接以动词开头；纯图标按钮必须带 `title` | `Topics/Index.cshtml`、`Admin/Users.cshtml`、`.cell-actions` |
| UI-10 | 390px 以下隐藏桌面侧栏，使用遮罩抽屉导航；表格在组件内部横向滚动，页面本身不横向滚动 | `site.js`、`.sidebar-scrim`、`.table-wrap`、响应式 CSS |
| UI-11 | 全站使用同一组色彩、字号与间距令牌；表面圆角不超过 8px | `site.css` 中的 `:root` 变量 |

## 7. 业务流程约束的实现位置

| 规则 | 实现位置 | 保障方式 |
|---|---|---|
| R1 批次开放期 | `EnrollmentService.SubmitAsync`、`ReviewAsync` | 服务端比较当前时间与批次起止时间；批次关闭时拒绝 |
| R2 发布课题必填项 | `TopicService.ValidateTopic`、`TopicFormViewModel` | 服务端和表单双重校验；名额必须为正整数 |
| R3 报名限制 | `EnrollmentService.SubmitAsync`、`TopicsController.Details` | 校验批次、重复报名、学生志愿数、课题状态、已录取状态和学生专业是否匹配课题面向专业；页面同步说明不匹配原因 |
| R4 审核 | `EnrollmentService.ReviewAsync` | 只允许该课题已接受指导教师审核；审核通过前再次校验学生专业匹配；记录意见、审核人和时间 |
| R5 唯一归属 | `EnrollmentService.ReviewAsync`、`AppDbContext` | Serializable 事务联动失效其他待审核记录；过滤唯一索引限制每名学生一条 Approved |
| R6 退出 | `EnrollmentService.ExitAsync` | 仅指导教师接口存在；学生端没有退出入口；要求退出理由并记录办理人 |
| R7 名额上限 | `EnrollmentService.SubmitAsync`、`ReviewAsync`、`LockTopicAsync` | 提交和审核均统计 Approved；课题目录行锁串行化同一课题并发出价 |
| R9 权限边界 | `TopicService.GetDetailsAsync`、`EnrollmentService.*` | 所有教师操作同时校验权限点和 `TopicTeacher` 课题范围；跨课题返回拒绝 |
| R10 教师邀请 | `TopicInvitationService` | 教师邀请本人课题学生；学生接受后才生成 Approved 报名；不受报名截止时间限制；自动占用名额并按 R5 失效其他待审核报名；拒绝或取消后可重新邀请 |

## 8. 数据库完整性

- `Users.Account` 唯一。
- `Permissions.Code`、`Roles.Code`、`Batches.AcademicYear` 唯一。
- `TopicTeachers(TopicId, TeacherId)` 唯一；当前业务只保留该课题唯一的一名 `Primary + Accepted` 指导教师关系。
- `Applications(TopicId, StudentId)` 唯一，禁止同一学生对同一课题重复报名。
- `UX_Applications_OneApprovedPerStudent` 是带 `Status = 'Approved'` 过滤条件的唯一索引，保证每名学生最多一条录取。
- `UX_TopicInvitations_OnePending` 只限制同一课题、同一学生的 `Pending` 邀请唯一，拒绝或取消后可重新发送邀请。
- 主外键完整；课题删除会级联报名和指导关系；学生与审核人外键使用限制删除，避免历史丢失。
- R5 与 R7 的并发关键操作在 `Serializable` 事务内执行；SQL Server 使用 `UPDLOCK, ROWLOCK` 锁定 `Applications` 与 `Topics` 行。

## 9. 安全设计

- Cookie 认证使用 HttpOnly、SameSite=Lax，8 小时滑动过期。
- 密码使用 PBKDF2-SHA256，120000 次迭代，随机 16 字节盐，固定时间比较。
- 所有功能动作由服务器端权限策略保护；权限每次从数据库角色—权限关系读取。
- 教师课题范围由服务层二次校验，不能仅依赖前端按钮。
- 所有修改动作要求 ASP.NET Core 防伪令牌。
- 登录、审核、退出、授权、批次与课题操作写入审计日志。

## 10. 教师与学生专用入口

- 教师通过“我的课题”页面集中查看本人负责的课题，并从课题详情直接处理待审核报名和已录取退出。
- 退出办理继续由 `ApplicationsExit` 权限和 `Primary + Accepted` 课题归属双重校验。
- 学生通过右上角“个人信息”页面查看账号、姓名、专业、邮箱和角色。
