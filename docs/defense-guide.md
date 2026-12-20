# 毕设报名管理系统答辩说明

## 1. 项目一句话介绍

本系统采用 ASP.NET Core MVC、Entity Framework Core 和 SQL Server，实现了毕业设计课题发布、学生报名、教师审核、唯一录取联动、教师办理退出、批次管理、RBAC0 权限控制、统计和审计日志。

系统按四层组织：

```text
BiShe.Domain          领域实体、枚举和权限码
BiShe.Application     DTO、服务接口和返回结果
BiShe.Infrastructure  EF Core、业务实现、事务与数据库初始化
BiShe.Web             MVC 控制器、Razor 页面、授权策略和前端资源
```

Web 控制器依赖应用层接口，基础设施层实现接口，领域层不依赖数据库或 Web。

---

## 2. 系统中有哪些类

### 2.1 领域实体类

位置：`src/BiShe.Domain/Entities.cs`

| 类 | 作用 | 关键关系 |
|---|---|---|
| `AppUser` | 系统用户 | 可关联多个角色、多个报名和审计日志 |
| `Role` | 角色 | 与用户、权限都是多对多 |
| `Permission` | 权限点 | 一个权限点可分配给多个角色 |
| `UserRole` | 用户角色关联类 | 联合主键 `UserId + RoleId` |
| `RolePermission` | 角色权限关联类 | 联合主键 `RoleId + PermissionId` |
| `Batch` | 毕业设计批次 | 一个批次包含多个课题 |
| `Topic` | 课题 | 属于一个批次，包含报名和指导教师关系 |
| `TopicTeacher` | 课题与教师的关系 | 当前业务只使用一名 `Primary + Accepted` 教师 |
| `Application` | 学生报名 | 包含报名、审核、退出及状态原因 |
| `AuditLog` | 操作审计日志 | 可关联操作用户 |

核心关系：

```text
AppUser 1 ── * UserRole * ── 1 Role
Role 1 ── * RolePermission * ── 1 Permission

Batch 1 ── * Topic
Topic 1 ── * TopicTeacher * ── 1 AppUser（指导教师）
Topic 1 ── * Application * ── 1 AppUser（学生）
AppUser 0..1 ── * Application（审核人 / 退出办理人）
AppUser 0..1 ── * AuditLog
```

实体类本身只保存状态和导航属性，不直接依赖数据库访问代码。

### 2.2 枚举与权限码

位置：`src/BiShe.Domain/Enums.cs`

| 类型 | 作用 |
|---|---|
| `ApplicationStatus` | 待审核、已录取、未通过、已撤回、已失效、已退出 |
| `TopicStatus` | 报名中、已关闭、已撤回 |
| `TeacherAssignmentRole` | 旧数据兼容字段，当前只使用 `Primary` |
| `InvitationStatus` | 旧数据兼容字段，当前只使用 `Accepted` |
| `PermissionCodes` | 维护系统权限码常量及权限目录 |

`PermissionCodes` 只定义“系统有哪些权限码”，不决定某个用户是否有权限。用户是否拥有权限由数据库中的 `RolePermissions` 决定。

### 2.3 应用接口和数据传输对象

位置：

- `src/BiShe.Application/Interfaces.cs`
- `src/BiShe.Application/Contracts.cs`

主要接口：

| 接口 | 职责 |
|---|---|
| `IAccountService` | 登录、改密、用户、角色和权限查询 |
| `IBatchService` | 批次维护和结果发布 |
| `ITopicService` | 课题发布、查询、编辑、关闭、撤回 |
| `IEnrollmentService` | 报名、审核、退出和最终归属 |
| `IDashboardService` | 工作台统计和待办 |
| `IStatisticsService` | 全局统计和名单导出 |
| `IAuditService` | 审计日志查询与写入 |

DTO 用于服务层与 Web 层之间传递数据，例如：

- `CurrentUserDto`
- `UserProfileDto`
- `TopicSummaryDto`
- `TopicDetailsDto`
- `ReviewApplicationDto`
- `MyApplicationDto`
- `DashboardDto`
- `StatisticsDto`
- `AuditLogDto`

`ServiceResult` 和 `ServiceResult<T>` 用于统一表示业务操作成功或失败，不把业务失败直接变成 HTTP 500。

### 2.4 基础设施实现类

位置：`src/BiShe.Infrastructure`

| 类 | 作用 |
|---|---|
| `AppDbContext` | EF Core 上下文，配置表、主外键、唯一索引和状态 |
| `DbInitializer` | 首次启动时建库并写入角色、权限、账号、批次、课题和报名 |
| `AccountService` | 实现登录、授权数据查询和用户角色维护 |
| `BatchService` | 实现批次和结果发布 |
| `TopicService` | 实现课题查询、维护和教师课题范围校验 |
| `EnrollmentService` | 实现报名、审核、唯一录取联动和退出事务 |
| `DashboardService` | 汇总当前用户的工作台指标 |
| `StatisticsService` | 统计与 CSV 导出 |
| `AuditService` | 查询并写入审计日志 |
| `PasswordHasher` | PBKDF2-SHA256 密码哈希和固定时间比较 |
| `DependencyInjection` | 注册全部服务实现 |

### 2.5 Web 控制器

位置：`src/BiShe.Web/Controllers`

| 控制器 | 作用 |
|---|---|
| `AppController` | 提供当前用户 ID、分页辅助和操作提示 |
| `AccountController` | 登录、登出、修改密码、个人信息 |
| `HomeController` | 工作台和错误页面 |
| `TopicsController` | 课题库、我的课题、详情、发布、编辑、关闭、撤回 |
| `ApplicationsController` | 我的报名、报名审核、退出记录、最终归属 |
| `StudentsController` | 教师查看指导的学生 |
| `AdminController` | 用户、角色、授权、批次、统计、日志 |

联合指导模块按教师要求删除，`JointController`、联合指导页面及对应权限已经移除。

### 2.6 授权相关类

位置：`src/BiShe.Web/Authorization/PermissionAuthorization.cs`

| 类 | 作用 |
|---|---|
| `PermissionRequirement` | 表示一个“必须拥有某权限码”的授权要求 |
| `RequirePermissionAttribute` | 在控制器或方法上声明权限 |
| `PermissionPolicyProvider` | 根据 `Permission:xxx` 策略名动态生成授权策略 |
| `PermissionAuthorizationHandler` | 查询用户权限并决定 `context.Succeed` |

### 2.7 ViewModel 和校验类

位置：`src/BiShe.Web/ViewModels/Forms.cs`

- `LoginViewModel`
- `ChangePasswordViewModel`
- `TopicFormViewModel`
- `CreateUserViewModel`
- `RoleFormViewModel`
- `BatchFormViewModel`

这些类通过 DataAnnotations 声明必填、长度、范围、邮箱和密码一致性规则。

---

## 3. RBAC0 权限模型

### 3.1 模型结构

```text
用户 AppUser
  → UserRoles
  → 角色 Role
  → RolePermissions
  → 权限点 Permission
```

用户与角色是多对多，角色与权限也是多对多；没有角色继承，没有角色互斥约束，符合 RBAC0。

一个用户可以同时拥有多个角色，其最终权限是多个角色权限的并集。

### 3.2 内置角色

| 角色 | 主要权限 |
|---|---|
| 管理员 | 用户、角色授权、批次、统计、日志、结果发布、退出记录 |
| 教师 | 发布和维护本人课题、审核报名、办理退出、查看指导的学生 |
| 学生 | 浏览课题、提交或撤回报名、查看我的报名和最终归属 |

管理员默认没有教师和学生的业务权限，这体现最小权限原则。如果管理员需要发布课题，可以额外分配教师角色。

### 3.3 查询当前用户权限

`AccountService.GetPermissionsAsync` 执行：

```csharp
var codes = await db.UserRoles
    .Where(x => x.UserId == userId && x.User.IsActive)
    .SelectMany(x => x.Role.RolePermissions)
    .Select(x => x.Permission.Code)
    .Distinct()
    .ToListAsync(ct);
```

关键点：

- 使用 `Distinct()` 合并多个角色权限。
- 同时检查 `User.IsActive`，停用账号不会获得权限。
- 每次授权查询都读取数据库，角色授权修改后下一次请求生效。
- Cookie 不保存角色名或权限集合，避免权限数据过期。

### 3.4 新增角色不需要改代码

管理员可以：

1. 在“角色与授权”创建新角色。
2. 勾选已有权限点。
3. 在“用户管理”中把新角色分配给用户。
4. 用户下一次请求自动获得权限。

新增一个完全新的业务权限点仍需要在代码中新增受保护接口和权限码，但任何已有权限点都可以动态分配给任意角色。

---

## 4. 权限如何在接口上声明

### 4.1 权限特性

控制器方法使用：

```csharp
[RequirePermission(PermissionCodes.ApplicationsReview)]
public async Task<IActionResult> ReviewQueue(...)
```

`PermissionCodes.ApplicationsReview` 的值是：

```text
Applications.Review
```

`RequirePermissionAttribute` 构造函数设置：

```csharp
Code = code;
Policy = "Permission:" + code;
```

因此上面的声明等价于：

```csharp
[Authorize(Policy = "Permission:Applications.Review")]
```

其他接口示例：

```csharp
[RequirePermission(PermissionCodes.UsersManage)]        // 用户管理
[RequirePermission(PermissionCodes.TopicsCreate)]       // 发布课题
[RequirePermission(PermissionCodes.ApplicationsSubmit)] // 学生提交报名
[RequirePermission(PermissionCodes.ApplicationsExit)]   // 教师办理退出
```

### 4.2 为什么不能只隐藏菜单

页面菜单也根据权限集合显示，但它只负责用户体验。

如果学生手工访问 `/Admin/Users` 或伪造 POST 请求，服务端仍会执行授权策略并拒绝。界面隐藏不能代替服务端授权。

---

## 5. 请求如何被拦截

### 5.1 服务注册

在 `Program.cs` 中注册：

```csharp
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(...);

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```

### 5.2 中间件顺序

```csharp
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
```

处理过程：

1. `UseAuthentication` 解析 `BiShe.Auth` Cookie，生成 `HttpContext.User`。
2. 路由匹配到控制器方法，读取 `[RequirePermission]` 元数据。
3. `UseAuthorization` 调用 `PermissionPolicyProvider` 生成策略。
4. 授权服务调用 `PermissionAuthorizationHandler`。
5. 全部要求满足后，才调用控制器方法。

### 5.3 策略内容

`PermissionPolicyProvider` 生成：

```csharp
new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .AddRequirements(new PermissionRequirement(code))
    .Build();
```

策略包含两个要求：

1. 必须已经登录。
2. 必须具备指定权限码。

### 5.4 权限处理器

`PermissionAuthorizationHandler` 的核心代码：

```csharp
if (context.User.Identity?.IsAuthenticated != true)
{
    return;
}

var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
if (!Guid.TryParse(userIdValue, out var userId))
{
    return;
}

var permissions = await accounts.GetPermissionsAsync(userId);

if (permissions.Contains(requirement.Code))
{
    context.Succeed(requirement);
}
```

没有权限时不调用 `Fail()`，而是直接返回。由于没有任何处理器调用 `Succeed()`，该 `PermissionRequirement` 仍然未满足，整条策略不通过。

---

## 6. 权限通过的完整代码链路

以教师查看报名审核列表为例：

```text
GET /Applications/ReviewQueue
  → Cookie 认证解析用户
  → 发现 RequirePermission("Applications.Review")
  → PermissionPolicyProvider 生成策略
  → PermissionAuthorizationHandler 解析用户 ID
  → IAccountService.GetPermissionsAsync(userId)
  → 查询 UserRoles → RolePermissions → Permissions
  → 权限集合包含 Applications.Review
  → context.Succeed(requirement)
  → 授权通过
  → ApplicationsController.ReviewQueue 执行
  → IEnrollmentService.GetReviewQueueAsync
  → 只查询当前教师参与课题的报名
  → 返回页面
```

这里实际上有两层控制：

```text
第一层 RBAC：是否拥有 Applications.Review 权限
第二层数据范围：该报名是否属于当前教师负责的课题
```

服务层还会过滤：

```csharp
x.Topic.Teachers.Any(t =>
    t.TeacherId == teacherId &&
    t.AssignmentRole == TeacherAssignmentRole.Primary &&
    t.InvitationStatus == InvitationStatus.Accepted)
```

所以即使教师拥有审核权限，也看不到其他教师课题的报名。

---

## 7. 权限不通过的三条代码链路

### 7.1 没有登录

```text
请求受保护接口
  → 没有有效 Cookie
  → RequireAuthenticatedUser 不满足
  → AuthorizationResult 为 Challenged
  → CookieAuthenticationHandler 执行 Challenge
  → 302 跳转 /Account/Login?ReturnUrl=原地址
```

### 7.2 已登录但没有接口权限

例如教师访问 `/Admin/Users`：

```text
Cookie 有效
  → RequirePermission("Users.Manage")
  → 查询权限集合
  → 不包含 Users.Manage
  → 没有调用 context.Succeed
  → AuthorizationResult 为 Forbidden
  → CookieAuthenticationHandler 执行 Forbid
  → 302 跳转 /Account/AccessDenied
  → AdminController.Users 不会执行
```

### 7.3 有接口权限，但没有课题数据范围

例如教师 `t1003` 有 `Applications.Review`，但试图审核其他教师的报名：

```text
RBAC 授权通过
  → ApplicationsController.Review 执行
  → EnrollmentService.ReviewAsync
  → 查询当前教师是否是该课题的 Primary + Accepted 教师
  → 没有找到关系
  → return ServiceResult.Fail("您无权审核该课题的报名。")
  → 控制器 Flash(result) 写入 TempData
  → 重定向回审核列表
  → 页面显示错误 Toast
```

这条链路不是 403，因为接口权限已经通过，失败发生在业务层的数据权限校验。

---

## 8. 核心代码解释与设计取舍

### 8.1 登录与密码

代码位置：

- `AccountController.Login`
- `PasswordHasher`

流程：

1. 根据账号查询启用用户。
2. 使用 PBKDF2 验证密码。
3. 写入 Cookie Claims：用户 ID、姓名、账号、专业。
4. Cookie 使用 HttpOnly、SameSite=Lax、8 小时滑动过期。

取舍：

- 没有把角色和权限写进 Cookie，确保权限修改后立即生效。
- 每次请求都会查询一次权限，增加一次数据库查询，但安全性和实时性更高。
- 当前规模下角色权限查询成本可接受；如果用户量很大，可以加短时间缓存并在授权变更时主动清理。

### 8.2 报名提交

代码位置：`EnrollmentService.SubmitAsync`

校验顺序：

1. 个人陈述长度。
2. 课题存在且状态为报名中。
3. 批次开放且处于报名时间。
4. 学生账号有效。
5. 学生专业与课题面向专业匹配。
6. 学生没有已录取或已退出记录。
7. 没有重复报名同一课题。
8. 当前有效志愿数小于批次上限。
9. 课题审核通过人数小于名额。
10. 写入报名和审计日志。

并发处理：

- 开启 `Serializable` 事务。
- SQL Server 下使用 `UPDLOCK, ROWLOCK` 锁定课题行。
- `Applications(TopicId, StudentId)` 唯一索引防止重复报名。

取舍：

- 页面先判断专业并隐藏按钮用于提升体验，但服务层必须重新判断，防止直接构造请求绕过页面。
- 事务保证名额和报名状态一致；唯一索引作为数据库最后防线。

### 8.3 审核通过与 R5 唯一归属

代码位置：`EnrollmentService.ReviewAsync`

通过时执行：

1. 锁定报名记录。
2. 确认审核教师是该课题的 `Primary + Accepted` 教师。
3. 确认报名仍为待审核。
4. 确认在审核开放期。
5. 锁定课题记录。
6. 确认学生专业仍然匹配。
7. 统计已通过人数，确认没有超过名额。
8. 确认该学生没有被其他课题录取。
9. 当前报名改为 `Approved`。
10. 该学生其他待审核报名改为 `Invalidated`，原因写为“已被其他课题录取”。
11. 写入审计日志。

三重保护：

- 业务层事务：联动修改当前报名和其他待审核报名。
- 数据库过滤唯一索引：

```sql
CREATE UNIQUE INDEX UX_Applications_OneApprovedPerStudent
ON Applications(StudentId)
WHERE Status = 'Approved';
```

- 异常处理：捕获 `DbUpdateException`，提示并发冲突并让用户刷新重试。

如果两名教师并发通过同一学生的不同报名：

```text
两个事务都进入审核
→ 事务与行锁减少冲突
→ 即使都到达写入阶段，过滤唯一索引只允许一条 Approved
→ 另一事务触发唯一索引异常并回滚
```

这种设计不依赖页面操作顺序，满足 T4 数据完整性要求。

### 8.4 名额上限与 R7

提交报名和审核通过时都重新统计该课题 `Approved` 人数。

审核通过时锁定课题行，防止两个并发事务同时读到“剩余 1 个名额”并同时通过。

取舍：

- 待审核报名可以暂时多于名额，最终审核通过人数绝不能超过名额。
- 报名阶段也检查已通过人数，满额后自动停止接收新报名。
- “已满额”是计算状态，不依赖某个缓存字段，避免统计值不一致。

### 8.5 退出办理与 R6

代码位置：`EnrollmentService.ExitAsync`

校验：

1. 只有 `Approved` 状态的报名可以退出。
2. 当前用户必须是该课题的 `Primary + Accepted` 教师。
3. 退出理由至少 5 个字符。
4. 保存办理人、办理时间、退出原因。
5. 状态改为 `Exited`，写入审计日志。

前端：

- 学生端没有任何退出按钮。
- 教师可以在“报名审核 → 已录取 → 退出”办理。
- 教师也可以在“我的课题 → 课题详情 → 办理退出”直接办理。

取舍：

- 不让学生在审核通过后自行撤回，避免绕过线下沟通。
- 退出通过服务层状态校验和权限校验，不能通过直接修改 URL 绕过。
- 退出后名额按通过人数重新计算，自然释放。

### 8.6 教师课题数据范围

教师拥有 `Applications.Review` 只是功能权限。

每次课题查询、编辑、审核和退出都会检查 `TopicTeacher`：

```csharp
x.TeacherId == teacherId &&
x.AssignmentRole == TeacherAssignmentRole.Primary &&
x.InvitationStatus == InvitationStatus.Accepted
```

作用：

- 防止修改他人课题。
- 防止查看他人报名名单。
- 防止审核他人课题的报名。
- 防止为他人课题办理退出。

取舍：

- 不在控制器里只按课题 ID 查询，而是在服务层带上教师 ID 条件。
- 找不到对应关系时返回拒绝或空集合，不返回其他课题数据。

### 8.7 专业限制

代码位置：

- `TopicsController.Details`
- `EnrollmentService.SubmitAsync`
- `EnrollmentService.ReviewAsync`

三层校验：

1. 详情页判断学生专业，不匹配时不显示报名按钮并提示原因。
2. 提交报名时再次判断。
3. 审核通过前再次判断，防止历史遗留不匹配数据被通过。

取舍：

- 前端判断用于用户体验。
- 服务层判断用于安全。
- 审核时再次判断用于处理历史数据或绕过接口的数据。

### 8.8 列表搜索、分页和空态

已实现统一列表规范：

- 搜索或筛选条件保留在查询字符串。
- 用户管理、操作日志、报名审核、我的报名、指导的学生、退出记录均支持分页。
- 课题库和我的课题每页 8 条。
- 没有数据时使用 `_EmptyState` 显示原因。

取舍：

- 当前列表分页在控制器中对结果进行分页，适合课程项目数据规模，代码简单。
- 如果数据增长到数十万条，应将分页下推到数据库 `Skip/Take`，避免一次加载完整列表。

### 8.9 客户端即时校验

没有引入 jQuery Validation，使用原生 JavaScript 实现：

- 读取 ASP.NET Core DataAnnotations 输出的 `data-val-*`。
- 支持必填、长度、范围、邮箱、密码一致性。
- 支持 HTML5 `required`、`minlength`、`maxlength`、`min`、`max`。
- 输入、失焦和提交时即时更新错误。
- 提交前校验失败会阻止提交和确认弹窗。

取舍：

- 不依赖 jQuery，页面体积小。
- 没有第三方客户端校验库，很多通用规则由自己的脚本实现。
- 服务端 ModelState 和服务层校验仍然保留，客户端校验不是安全边界。

### 8.10 联合指导模块删除

当前版本按最新要求删除了联合指导：

- 删除联合指导页面、控制器、接口和权限点。
- 删除邀请、接受、拒绝、移除和移交逻辑。
- `TopicTeacher` 查询只接受 `Primary + Accepted`。
- 每个课题只保留一名指导教师。

取舍：

- 降低教师权限传播和邀请状态管理复杂度。
- 如果原评分表仍要求 R8，需要教师确认已变更要求；否则应恢复联合指导。

### 8.11 SQL Server 与 SQLite

正式配置使用 SQL Server：

- SQL Server 提供 `Serializable`、`UPDLOCK/ROWLOCK` 和过滤唯一索引。
- 提供建库、建表、种子和迁移脚本。

SQLite 只作为离线演示开关：

- 便于没有 SQL Server 时查看界面和流程。
- 不完全等价于 SQL Server 的行锁和并发能力。
- 正式验收应使用 SQL Server。

### 8.12 Excel 导出

系统导出带 UTF-8 BOM 的 CSV 文件，可直接用 Excel 打开。

取舍：

- 不依赖 ClosedXML/EPPlus，避免额外包和许可证。
- 如果必须生成 `.xlsx` 二进制工作簿，需要增加相应库或自行实现 OpenXML 导出。

---

## 9. 数据库约束与并发控制汇总

| 约束/机制 | 位置 | 解决的问题 |
|---|---|---|
| `Users.Account` 唯一索引 | `AppDbContext` | 账号不重复 |
| `TopicTeachers(TopicId, TeacherId)` 唯一 | `AppDbContext` | 教师与课题关系不重复 |
| `Applications(TopicId, StudentId)` 唯一 | `AppDbContext` | 同题不重复报名 |
| `UX_Applications_OneApprovedPerStudent` | 过滤唯一索引 | 每名学生最多一条录取 |
| 种子数据唯一键 | `DbInitializer`、SQL 种子 | 批次、账号、角色种子不重复 |
| `Serializable` 事务 | `SubmitAsync`、`ReviewAsync`、`ExitAsync` | 多表状态一致性 |
| `UPDLOCK, ROWLOCK` | 审核、报名、退出 | 防止并发超额和重复审核 |
| 过滤唯一索引异常处理 | `ReviewAsync` | 冲突时提示刷新并回滚 |

---

## 10. 常见答辩问答

### 问：为什么不在代码中判断 `role == "教师"`？

答：角色和权限必须是可配置数据。代码只判断权限码，不判断角色名称。新增角色并分配权限后不需要修改代码。

### 问：只隐藏菜单够不够？

答：不够。菜单只是界面体验，所有控制器方法都使用 `[RequirePermission]`，服务端授权中间件会拦截伪造请求。

### 问：管理员为什么没有直接拥有教师权限？

答：遵循最小权限原则。管理员负责系统配置，不自动拥有业务操作权。需要时可以给管理员额外分配教师角色。

### 问：为什么有接口权限还要做课题归属校验？

答：RBAC 只回答“能不能使用审核功能”，不能回答“能审核哪个课题”。课题归属校验负责数据范围，防止跨课题访问。

### 问：两个教师同时通过同一个学生怎么办？

答：使用 Serializable 事务与课题行锁，并通过学生过滤唯一索引只允许一条 `Approved`。冲突事务回滚并返回并发冲突提示。

### 问：两个学生同时争抢最后一个名额怎么办？

答：审核通过时锁定课题记录，再统计已通过人数；人数达到名额后不允许继续通过。数据库唯一索引和事务保证状态一致。

### 问：学生为什么不能自行退出？

答：R6 要求退出必须由指导教师线下确认后办理。学生角色没有 `Applications.Exit` 权限，前端也没有退出入口；服务层再次校验退出者是否为该课题教师。

### 问：账号停用后旧 Cookie 还有效吗？

答：Cookie 可能仍存在，但权限查询会检查 `User.IsActive`，停用用户查询不到权限，后续受保护请求会被拒绝。

### 问：角色权限修改后为什么要重新登录吗？

答：不需要。Cookie 只保存用户 ID 等身份信息，每次受保护请求都会重新查询数据库权限。

### 问：新增一个角色要改代码吗？

答：不需要。管理员创建角色、勾选权限、分配角色即可。只有新增一种全新的接口能力时，才需要在代码中增加接口和权限码。

### 问：为什么同时使用事务和唯一索引？

答：事务负责多个表之间的业务状态联动，唯一索引是数据库层最后防线。即使应用层出现并发漏洞，数据库仍能阻止重复录取。

### 问：为什么把业务失败放在 ServiceResult 中？

答：登录和接口权限失败由 ASP.NET Core 授权框架处理；名额不足、专业不匹配、状态错误属于业务失败，使用 `ServiceResult.Fail` 返回并显示 Toast，便于给用户明确提示。

---

## 11. 答辩讲解顺序建议

1. 先用四层结构介绍项目。
2. 讲 RBAC0 的 5 个实体和用户—角色—权限查询。
3. 打开一个教师的“报名审核”控制器，指出 `[RequirePermission]`。
4. 讲 `PermissionPolicyProvider` 和 `PermissionAuthorizationHandler`。
5. 分别说明未登录、无权限、无课题数据范围三条失败链路。
6. 讲 `ReviewAsync` 的事务、行锁、唯一索引和 R5 联动。
7. 讲退出由教师办理、学生端无入口。
8. 最后说明 SQL Server 正式模式、搜索分页空态和客户端即时校验。

核心回答原则：

> 接口权限由 RBAC 数据决定，数据范围由服务层课题归属决定，关键并发由数据库事务和唯一索引兜底。
