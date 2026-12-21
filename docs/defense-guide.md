# 毕设报名管理系统答辩文档

本文档按照老师提出的 6 项检查内容重新整理，目标是在现场检查时能够快速打开文件、指出代码、说明设计意图并回答问题。

项目一句话介绍：

> 本系统采用 ASP.NET Core MVC、Entity Framework Core 和 SQL Server，实现毕业设计批次管理、课题发布、学生报名、教师审核、唯一录取联动、教师办理退出、RBAC0 权限控制和审计日志。

系统分为四层：

```text
BiShe.Domain          领域实体、枚举、权限码
BiShe.Application     DTO、服务接口、ServiceResult
BiShe.Infrastructure  EF Core、业务实现、事务、数据库初始化
BiShe.Web             MVC 控制器、Razor 页面、授权策略、CSS/JavaScript
```

核心原则：

```text
接口权限由 RBAC 权限码决定
数据范围由服务层课题归属决定
并发一致性由事务、行锁和唯一索引兜底
```

## 0. 老师检查项速查

| 检查项 | 本文档位置 | 现场打开的文件 |
|---|---|---|
| 1. 核心功能性需求 | 第 1 节 | `EnrollmentService.cs`、`AppDbContext.cs` |
| 2. 可量化非功能需求 | 第 2 节 | `PasswordHasher.cs`、`DbInitializer.cs` |
| 3. 设计规范及至少 5 段代码 | 第 3 节 | `site.css`、`site.js`、`AppUi.cs`、`_EmptyState.cshtml` |
| 4. 数据库设计与 E-R 图 | 第 4 节 | `database-er-diagram.svg`、`Entities.cs`、`AppDbContext.cs` |
| 5. 认证授权注册、注入和链路 | 第 5 节 | `Program.cs`、`DependencyInjection.cs`、`PermissionAuthorization.cs` |
| 6. 第三方组件与许可证 | 第 6 节 | `BiShe.Infrastructure.csproj`、`THIRD_PARTY_NOTICES.md`、`lucide-LICENSE.txt` |

---

## 1. 核心功能性需求：R5 唯一录取联动

### 1.1 为什么选择它

本系统的核心业务不是简单的增删改查，而是“学生报名、教师审核、唯一录取和状态联动”。其中 R5 唯一录取联动最能体现业务价值、数据一致性和并发控制能力。

它可以同时检查以下设计：

- 业务状态机：`Pending -> Approved`、`Pending -> Invalidated`。
- 服务层数据范围：只有本课题的 `Primary + Accepted` 教师可以审核。
- 并发控制：`Serializable` 事务和 SQL Server 行锁。
- 数据库兜底：过滤唯一索引 `UX_Applications_OneApprovedPerStudent`。
- 审计追踪：审核通过和联动失效记录可追溯。

### 1.2 需求描述

> 功能编号：F-R5
>
> 功能名称：唯一录取联动
>
> 使用角色：指导教师、学生、管理员（查看结果和日志）
>
> 前置条件：批次处于审核开放期；课题有效；报名状态为待审核；审核教师是本课题的有效指导教师。

当指导教师审核通过学生的某一份报名时，系统必须保证该学生最多只有一个有效录取结果，并自动处理该学生的其他待审核报名。

### 1.3 主流程

1. 教师进入“报名审核”，系统只返回当前教师有效指导课题下的报名。
2. 教师点击审核通过。
3. 服务端再次确认当前教师是该课题的 `Primary + Accepted` 教师。
4. 服务端确认报名仍为 `Pending`，批次处于审核开放期。
5. 服务端锁定课题记录，重新检查学生专业、课题名额和学生是否已被其他课题录取。
6. 当前报名状态改为 `Approved`，记录审核人、审核时间和审核意见。
7. 同一学生的其他 `Pending` 报名改为 `Invalidated`，原因写为“已被其他课题录取”。
8. 同一事务写入审计日志并提交。
9. 学生端“我的报名”显示已录取和已失效状态；管理员可在操作日志中查看记录。

状态变化：

```text
Pending -> Approved
Pending -> Invalidated（其他待审核报名）
```

### 1.4 异常和边界条件

| 场景 | 结果 |
|---|---|
| 审核人不是本课题教师 | 返回“您无权审核该课题的报名” |
| 报名已被处理 | 返回“该报名已处理，请刷新列表” |
| 不在审核开放期 | 拒绝审核 |
| 学生专业与课题面向专业不匹配 | 拒绝审核通过 |
| 课题名额已满 | 拒绝审核通过 |
| 学生已被其他课题录取 | 拒绝重复录取 |
| 两名教师并发通过同一学生 | 事务与过滤唯一索引阻止第二条 `Approved`，失败方返回并发冲突提示 |

### 1.5 验收标准

1. 审核通过一份报名后，该报名状态必须为 `Approved`。
2. 同一学生的其他 `Pending` 报名必须为 `Invalidated`，原因为“已被其他课题录取”。
3. 数据库中同一学生的 `Approved` 记录数量不得超过 1。
4. 非本课题教师即使拥有 `Applications.Review` 权限，也不能审核该报名。
5. 只有成功提交的事务产生审核日志；失败请求不能留下半提交数据。

### 1.6 关键代码

位置：`src/BiShe.Infrastructure/EnrollmentService.cs`，方法 `ReviewAsync`。

```csharp
var application = await LockApplicationAsync(applicationId, ct);
if (application is null)
{
    return ServiceResult.Fail("报名记录不存在。");
}

// RBAC 只决定教师能否调用审核接口，这里继续校验数据范围。
var assignment = await db.TopicTeachers.AsNoTracking()
    .SingleOrDefaultAsync(x =>
        x.TopicId == application.TopicId &&
        x.TeacherId == reviewerId &&
        x.AssignmentRole == TeacherAssignmentRole.Primary &&
        x.InvitationStatus == InvitationStatus.Accepted, ct);
if (assignment is null)
{
    return ServiceResult.Fail("您无权审核该课题的报名。");
}
```

唯一归属联动：

```csharp
application.Status = ApplicationStatus.Approved;
application.ReviewedBy = reviewerId;
application.ReviewedAt = now;

var otherPending = await db.Applications
    .Where(x =>
        x.StudentId == application.StudentId &&
        x.Id != application.Id &&
        x.Status == ApplicationStatus.Pending)
    .ToListAsync(ct);

foreach (var other in otherPending)
{
    other.Status = ApplicationStatus.Invalidated;
    other.StatusReason = "已被其他课题录取";
}
```

数据库最后防线：`src/BiShe.Infrastructure/AppDbContext.cs`。

```csharp
entity.HasIndex(x => x.StudentId)
    .IsUnique()
    .HasFilter(filteredIndex)
    .HasDatabaseName("UX_Applications_OneApprovedPerStudent");
```

SQL Server 下生成带过滤条件的唯一索引：

```sql
CREATE UNIQUE INDEX UX_Applications_OneApprovedPerStudent
ON Applications(StudentId)
WHERE Status = 'Approved';
```

### 1.7 现场口述稿

> 我们选择的核心功能性需求是 R5 唯一录取联动。教师审核通过一份报名后，当前报名变为已录取，同一学生的其他待审核报名会自动变为已失效。这个功能不仅修改一张表，还涉及课题归属、名额、学生专业、事务、行锁、数据库过滤唯一索引和审计日志，所以最能体现系统完整业务链路。

### 1.8 新增流程：教师邀请学生进入课题

规则：

1. 教师只能邀请自己负责课题的学生，不能直接把学生加入。
2. 学生必须在“我的邀请”中选择接受或拒绝。
3. 接受邀请不受报名截止时间限制，但批次必须开放、结果未发布、课题必须是报名中状态。
4. 学生接受后自动生成一条 `Approved` 报名，占用课题名额，并使该学生其他 `Pending` 报名失效。
5. 学生拒绝或教师取消后，教师可以再次发送邀请。

状态机：

```text
Pending -> Accepted：学生接受，自动生成 Approved 报名并执行 R5 联动
Pending -> Rejected：学生拒绝
Pending -> Cancelled：教师取消
Rejected / Cancelled -> 可重新发送新的 Pending 邀请
```

数据库约束：

```sql
CREATE UNIQUE INDEX UX_TopicInvitations_OnePending
ON TopicInvitations(TopicId, StudentId)
WHERE Status = 'Pending';
```

核心服务：`src/BiShe.Infrastructure/TopicInvitationService.cs`。

页面入口：

- 教师：`我的课题` 同级菜单“邀请学生”。
- 学生：左侧“我的邀请”。

---

## 2. 可量化非功能需求：口令安全存储

### 2.1 选择原因

报名系统保存账号和身份信息，密码泄露会直接危及账号、审核、授权和审计日志安全。因此选择安全性中的“口令不可逆安全存储”作为本次答辩的非功能性需求。

它非常重要，而且可以完全量化：

- 使用固定算法和固定安全参数。
- 数据库中不存在明文密码。
- 同一密码每次生成的哈希不同。
- 错误密码验证失败，正确密码验证成功。
- 密码比较使用固定时间算法。

### 2.2 需求定义

> 编号：NFR-SEC-01
>
> 质量特性：安全性
>
> 需求：系统不得明文或可逆加密保存用户密码，必须使用带随机盐的慢哈希算法。

量化判据：

| 指标 | 量化目标 |
|---|---|
| 哈希算法 | `PBKDF2-SHA256` |
| 迭代次数 | `120,000` 次 |
| 随机盐长度 | `16` 字节，即 128 位 |
| 派生密钥长度 | `32` 字节，即 256 位 |
| 数据库明文密码数 | `0` |
| 不符合规定格式的密码哈希 | `0` |
| 同一密码连续哈希两次 | 结果必须不同 |
| 正确密码验证 | 必须返回 `true` |
| 错误密码验证 | 必须返回 `false` |
| 哈希比较方式 | `FixedTimeEquals` 固定时间比较 |

### 2.3 实现代码

文件：`src/BiShe.Infrastructure/PasswordHasher.cs`。

```csharp
private const int Iterations = 120_000;
private const int SaltSize = 16;
private const int KeySize = 32;

public static string Hash(string password)
{
    var salt = RandomNumberGenerator.GetBytes(SaltSize);
    var hash = Rfc2898DeriveBytes.Pbkdf2(
        password,
        salt,
        Iterations,
        HashAlgorithmName.SHA256,
        KeySize);

    return $"PBKDF2-SHA256${Iterations}$" +
           $"{Convert.ToBase64String(salt)}$" +
           $"{Convert.ToBase64String(hash)}";
}
```

验证代码：

```csharp
var actual = Rfc2898DeriveBytes.Pbkdf2(
    password,
    salt,
    iterations,
    HashAlgorithmName.SHA256,
    expected.Length);

return CryptographicOperations.FixedTimeEquals(actual, expected);
```

存储格式：

```text
PBKDF2-SHA256$120000$Base64随机盐$Base64DerivedKey
```

每次调用 `Hash` 都使用 `RandomNumberGenerator.GetBytes(16)` 生成新的随机盐，因此相同密码不会得到相同哈希。

### 2.4 如何检测

#### 步骤 1：核对算法与安全参数

打开 `PasswordHasher.cs`，检查：

```text
算法：PBKDF2-SHA256
迭代：120,000
盐：16 字节随机数
密钥：32 字节
比较：CryptographicOperations.FixedTimeEquals
```

#### 步骤 2：检查数据库中密码格式

在 SQL Server 执行：

```sql
SELECT COUNT(*) AS InvalidHashCount
FROM Users
WHERE PasswordHash NOT LIKE 'PBKDF2-SHA256$120000$%$%';
```

期望结果：

```text
InvalidHashCount = 0
```

检查是否存在明显明文密码：

```sql
SELECT COUNT(*) AS PlainTextCount
FROM Users
WHERE PasswordHash IN ('Admin@123', 'Teacher@123', 'Student@123');
```

期望结果：

```text
PlainTextCount = 0
```

演示账号初始密码公开写在 README 中用于验收，但数据库只保存它们的 PBKDF2 哈希，不保存明文。

#### 步骤 3：执行哈希与验证测试

```csharp
var first = PasswordHasher.Hash("Test@123");
var second = PasswordHasher.Hash("Test@123");

Assert.NotEqual(first, second);
Assert.True(PasswordHasher.Verify("Test@123", first));
Assert.False(PasswordHasher.Verify("Wrong@123", first));
Assert.False(PasswordHasher.Verify("Test@123", "not-a-valid-hash"));
```

判据：

```text
相同密码生成不同哈希：通过
正确密码验证：true
错误密码验证：false
非法哈希格式：返回 false，不抛异常
```

#### 步骤 4：检查改密流程

在“修改密码”页面修改一次密码，再执行格式查询。新密码仍必须以 `PBKDF2-SHA256$120000$` 开头。

### 2.5 现场回答模板

> 我们选择的非功能性需求是口令安全存储。量化指标是：使用 PBKDF2-SHA256、120000 次迭代、16 字节随机盐、32 字节密钥，数据库明文密码数为 0，不符合格式的哈希数为 0，同一密码两次哈希结果不同，并使用 FixedTimeEquals 固定时间比较。检测时先检查代码常量，再用 SQL 查询所有 Users.PasswordHash 是否符合规定格式，最后执行相同密码双哈希、正确密码验证和错误密码验证四项测试。

---

## 3. 设计规范：统一设计令牌与状态反馈规范

### 3.1 规范名称与目标

> 规范编号：UI-SPEC-01
>
> 规范名称：统一设计令牌与状态反馈规范

目标：

1. 全站颜色、字体、圆角和侧栏宽度使用统一令牌；组件内部沿用固定间距规则，避免页面中随意写颜色和尺寸。
2. 页面布局使用 CSS Grid 和 Flex，`table` 只用于展示数据。
3. 列表统一采用“搜索或筛选、数据区、分页或空态”的结构。
4. 表单输入、失焦和提交时都能得到即时校验提示，同时保留服务端校验作为安全边界。
5. 状态文字、状态颜色、时间格式和空态使用统一实现。
6. 桌面端和移动端保持一致，页面本身不产生横向滚动。

规范清单：

| 编号 | 规范条款 | 代码位置 |
|---|---|---|
| UI-01 | 全站使用同一组 CSS 变量 | `site.css :root` |
| UI-02 | 页面布局使用 Grid/Flex，表格只展示数据 | `site.css .app-shell`、`.table-wrap` |
| UI-03 | 表单采用统一两列网格和移动端单列布局 | `site.css .form-grid`、`_TopicForm.cshtml` |
| UI-04 | 客户端即时校验并阻止非法提交 | `site.js validationFields/validateForm` |
| UI-05 | 状态文案和颜色由 `AppUi` 统一映射 | `AppUi.cs` |
| UI-06 | 无数据时显示统一空态，而不是空表格 | `_EmptyState.cshtml` |
| UI-07 | 920px 以下侧栏变为抽屉，680px 以下表单变单列 | `site.css` 响应式规则 |
| UI-08 | 尊重减少动态效果偏好 | `site.css prefers-reduced-motion` |

### 3.2 代码片段一：全站设计令牌

文件：`src/BiShe.Web/wwwroot/css/site.css`

```css
:root {
  --bg: #f2f5f3;
  --surface: #ffffff;
  --surface-soft: #f7f9f8;
  --sidebar: #143430;
  --ink: #172420;
  --muted: #6c7b76;
  --line: #dde5e1;
  --accent: #117a68;
  --danger: #ad4949;
  --radius: 8px;
  --sidebar-width: 238px;
  --font: "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Segoe UI", sans-serif;
}
```

说明：颜色、圆角、侧栏宽度和字体在一个位置定义，页面和组件只引用变量，因此全站视觉保持一致。

### 3.3 代码片段二：Grid 页面布局与数据表格隔离

文件：`src/BiShe.Web/wwwroot/css/site.css`

```css
.app-shell {
  display: grid;
  grid-template-columns: var(--sidebar-width) minmax(0, 1fr);
  min-height: 100vh;
}

.table-wrap {
  width: 100%;
  overflow-x: auto;
}

table.data-table {
  width: 100%;
  border-collapse: collapse;
  text-align: left;
}
```

说明：页面骨架使用 Grid，不使用 `table` 做布局；`table.data-table` 只负责展示数据，宽表格在 `table-wrap` 内部滚动，不撑破页面。

### 3.4 代码片段三：统一表单网格和即时校验

表单结构位于 `src/BiShe.Web/Views/Topics/_TopicForm.cshtml`：

```html
<div class="form-grid">
  <div class="field span-2">
    <label asp-for="Title" class="required"></label>
    <input asp-for="Title" />
    <span asp-validation-for="Title" class="field-error"></span>
  </div>
  <div class="field">
    <label asp-for="Capacity" class="required"></label>
    <input asp-for="Capacity" type="number" min="1" max="100" step="1" />
    <span asp-validation-for="Capacity" class="field-error"></span>
  </div>
</div>
```

客户端即时校验位于 `src/BiShe.Web/wwwroot/js/site.js`：

```javascript
const validateForm = (form) => {
  let valid = true;
  let firstInvalid = null;
  validationFields(form).forEach((field) => {
    field.dataset.validationTouched = "1";
    if (!validateField(field)) {
      valid = false;
      firstInvalid ||= field;
    }
  });
  firstInvalid?.focus();
  return valid;
};

document.addEventListener("submit", (event) => {
  const form = event.target;
  if (!(form instanceof HTMLFormElement)) return;
  if (!validateForm(form)) {
    event.preventDefault();
    return;
  }
});
```

说明：客户端读取 ASP.NET Core DataAnnotations 输出的 `data-val-*` 规则和 HTML5 约束，用户失焦、输入和提交时都会得到反馈；服务端 `ModelState` 与业务校验仍是最终安全边界。

### 3.5 代码片段四：统一状态文案和语义颜色

文件：`src/BiShe.Web/AppUi.cs`

```csharp
public static string ApplicationStatusText(ApplicationStatus status) => status switch
{
    ApplicationStatus.Pending => "待审核",
    ApplicationStatus.Approved => "已录取",
    ApplicationStatus.Rejected => "未通过",
    ApplicationStatus.Withdrawn => "已撤回",
    ApplicationStatus.Invalidated => "已失效",
    ApplicationStatus.Exited => "已退出",
    _ => "-"
};

public static string ApplicationStatusClass(ApplicationStatus status) => status switch
{
    ApplicationStatus.Pending => "status-pending",
    ApplicationStatus.Approved => "status-approved",
    ApplicationStatus.Rejected => "status-rejected",
    ApplicationStatus.Withdrawn => "status-muted",
    ApplicationStatus.Invalidated => "status-invalid",
    ApplicationStatus.Exited => "status-exited",
    _ => "status-muted"
};
```

对应样式位于 `site.css` 的 `.status-pending`、`.status-approved`、`.status-rejected` 等类。状态文案和颜色集中映射，避免不同页面出现同一状态不同文案或不同颜色。

### 3.6 代码片段五：统一空态

文件：`src/BiShe.Web/Views/Shared/_EmptyState.cshtml`

```html
@model string
<div class="empty-state">
    <div class="empty-icon">
        <svg class="icon"><use href="/icons.svg#inbox"></use></svg>
    </div>
    <h3>@Model</h3>
    <p>当前条件下没有可显示的记录，调整筛选条件后再试。</p>
</div>
```

说明：课题库、用户管理、报名审核、操作日志等列表在没有数据时调用同一空态组件，不展示空表格，并给出调整筛选条件的提示。

### 3.7 代码片段六：响应式和移动端规范

文件：`src/BiShe.Web/wwwroot/css/site.css`

```css
@media (max-width: 920px) {
  .app-shell {
    display: block;
  }

  .sidebar {
    transform: translateX(-100%);
  }

  body.nav-open .sidebar {
    transform: translateX(0);
  }
}

@media (max-width: 680px) {
  .metric-grid,
  .split-grid,
  .form-grid,
  .detail-side,
  .permission-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (prefers-reduced-motion: reduce) {
  *,
  *::before,
  *::after {
    transition-duration: .01ms !important;
    animation-duration: .01ms !important;
  }
}
```

说明：920px 以下侧栏变成抽屉导航，680px 以下表单与统计区变为单列，同时尊重系统的“减少动态效果”设置。

### 3.8 现场回答模板

> 我们最得意的设计规范是“统一设计令牌与状态反馈规范”。全站颜色、字体、圆角和侧栏宽度来自同一个 CSS 变量文件，组件使用统一间距规则；页面用 Grid/Flex 布局，表格只展示数据；列表统一有筛选、分页和空态；表单有即时校验和提交拦截；状态文案和颜色由 AppUi 统一映射；移动端采用抽屉导航和单列布局，并支持减少动态效果偏好。

---

## 4. 数据库设计与 E-R 图

### 4.1 E-R 图

![数据库 E-R 图](diagrams/database-er-diagram.svg)

SVG 文件：`docs/diagrams/database-er-diagram.svg`

关系概览：

```mermaid
erDiagram
    USERS ||--o{ USER_ROLES : has
    ROLES ||--o{ USER_ROLES : contains
    ROLES ||--o{ ROLE_PERMISSIONS : grants
    PERMISSIONS ||--o{ ROLE_PERMISSIONS : assigned
    BATCHES ||--o{ TOPICS : contains
    TOPICS ||--o{ TOPIC_TEACHERS : has
    USERS ||--o{ TOPIC_TEACHERS : teacher
    TOPICS ||--o{ APPLICATIONS : receives
    USERS ||--o{ APPLICATIONS : student
    USERS |o--o{ APPLICATIONS : reviewer_and_exit_operator
    USERS |o--o{ AUDIT_LOGS : operates
```

### 4.2 数据表清单

| 表名 | 用途 | 主键 | 主要外键或约束 |
|---|---|---|---|
| `Users` | 用户账号、姓名、专业、密码哈希、启停状态 | `Id` | `Account` 唯一 |
| `Roles` | 角色名称、编码、说明 | `Id` | `Code` 唯一 |
| `Permissions` | 权限码、名称、分组 | `Id` | `Code` 唯一 |
| `UserRoles` | 用户与角色多对多关联 | `(UserId, RoleId)` | 两个外键 |
| `RolePermissions` | 角色与权限多对多关联 | `(RoleId, PermissionId)` | 两个外键 |
| `Batches` | 学年批次、报名时间、审核时间、志愿上限 | `Id` | `AcademicYear` 唯一 |
| `Topics` | 课题、名额、面向专业、状态 | `Id` | `BatchId` 外键；`(BatchId, Status)` 索引 |
| `TopicTeachers` | 课题与指导教师关系 | `Id` | `(TopicId, TeacherId)` 唯一 |
| `Applications` | 学生报名、审核、退出状态与原因 | `Id` | `(TopicId, StudentId)` 唯一；学生 `Approved` 过滤唯一索引 |
| `TopicInvitations` | 教师发给学生的课题邀请、处理状态和说明 | `Id` | 外键到课题、学生和邀请教师；`Pending` 邀请过滤唯一索引 |
| `AuditLogs` | 操作人、动作、对象、详情、IP、时间 | `Id` | `UserId` 可空外键，删除用户时置空 |

### 4.3 核心关系和基数

```text
AppUser N : N Role
Role N : N Permission
Batch 1 : N Topic
Topic 1 : N TopicTeacher
AppUser（教师）1 : N TopicTeacher
Topic 1 : N Application
AppUser（学生）1 : N Application
AppUser（审核人）0..1 : N Application
AppUser（退出办理人）0..1 : N Application
Topic 1 : N TopicInvitation
AppUser（被邀请学生）1 : N TopicInvitation
AppUser（邀请教师）1 : N TopicInvitation
AppUser（操作人）0..1 : N AuditLog
```

当前版本每个课题只保留一名有效指导教师，有效关系的判断条件为：

```csharp
x.AssignmentRole == TeacherAssignmentRole.Primary &&
x.InvitationStatus == InvitationStatus.Accepted
```

### 4.4 关键数据库约束

位置：`src/BiShe.Infrastructure/AppDbContext.cs`。

```csharp
entity.HasIndex(x => x.Account).IsUnique();
entity.HasIndex(x => x.Code).IsUnique();
entity.HasIndex(x => x.AcademicYear).IsUnique();
entity.HasIndex(x => new { x.TopicId, x.TeacherId }).IsUnique();
entity.HasIndex(x => new { x.TopicId, x.StudentId }).IsUnique();
```

`TopicInvitations` 的待处理邀请过滤唯一索引：

```csharp
entity.HasIndex(x => new { x.TopicId, x.StudentId })
    .IsUnique()
    .HasFilter("[Status] = 'Pending'")
    .HasDatabaseName("UX_TopicInvitations_OnePending");
```

唯一归属过滤索引：

```csharp
entity.HasIndex(x => x.StudentId)
    .IsUnique()
    .HasFilter(filteredIndex)
    .HasDatabaseName("UX_Applications_OneApprovedPerStudent");
```

这条索引只限制 `Status = 'Approved'` 的记录，因此学生可以保留多条撤回、未通过、失效或退出历史，但最多只有一条有效录取。

### 4.5 打开数据库并展示

在 SSMS 或 Visual Studio SQL Server 对象资源管理器中连接项目使用的 SQL Server 实例，数据库名称为：

```text
BiSheEnrollment
```

展开 `Tables` 后可以直接看到 11 张表。展示约束时可以执行：

```sql
USE [BiSheEnrollment];

SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;
```

查看关键索引：

```sql
SELECT
    t.name AS TableName,
    i.name AS IndexName,
    i.is_unique,
    i.filter_definition
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
WHERE i.name IS NOT NULL
ORDER BY t.name, i.name;
```

如果数据库尚未建立，依次执行：

```text
scripts/00_create_database.sql
scripts/01_schema.sql
scripts/02_seed.sql
```

### 4.6 数据库设计问答准备

问：为什么使用 `UserRoles` 和 `RolePermissions` 两张关联表？

答：用户与角色、角色与权限都是多对多关系。使用关联表符合 RBAC0，也避免在用户表或角色表中存储重复权限字符串。

问：为什么用过滤唯一索引保证唯一录取？

答：应用层先做业务判断，但并发情况下两个事务可能同时通过应用层检查。过滤唯一索引是数据库最后防线，只允许每名学生存在一条 `Approved` 记录。

问：为什么数据库不保存 `ApprovedCount` 字段？

答：名额使用情况由 `Applications.Status = Approved` 实时统计。避免缓存字段与真实报名状态不一致，也减少并发更新同一计数字段的风险。

问：为什么 `AuditLogs.EntityId` 不设置外键？

答：审计日志可以记录课题、报名、角色、批次、用户等不同类型对象，是逻辑引用。使用 `EntityType + EntityId` 可以在对象变化后仍保留历史日志。

问：为什么被拒绝或取消的邀请可以重新发送？

答：唯一索引只过滤 `Status = 'Pending'` 的记录，因此同一课题和同一学生最多只有一条待处理邀请，但已拒绝、已取消的记录会作为历史保留，教师可以重新发送新的邀请。

问：为什么审核人和退出办理人可以为空？

答：待审核报名尚未产生审核人，未退出记录也没有退出办理人。因此 `ReviewedBy` 和 `ExitedBy` 使用可空外键；已经写入的审核记录和退出记录保留经办人信息。

问：当前是否达到第三范式？

答：主要业务表按实体拆分，非主属性依赖主键；多对多关系独立成表；名额使用情况是派生数据，不重复存储。`UserRoles` 和 `RolePermissions` 只有复合主键和外键，不存在非键属性传递依赖。

---

## 5. 认证与授权代码

### 5.1 认证与授权服务的注册位置

#### 认证注册

位置：`src/BiShe.Web/Program.cs`。

```csharp
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "BiShe.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
```

这里注册的是 Cookie 认证方案和 `CookieAuthenticationHandler`。

#### 授权注册

位置：`src/BiShe.Web/Program.cs`。

```csharp
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddBiSheServices();
```

三条注册的含义：

| 注册代码 | 生命周期 | 作用 |
|---|---|---|
| `AddAuthorization()` | 框架内置 | 注册 ASP.NET Core 授权服务 |
| `AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>()` | Singleton | 根据 `Permission:xxx` 动态生成策略 |
| `AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>()` | Scoped | 每个请求创建处理器，查询当前用户权限 |

为什么处理器是 Scoped：

```text
PermissionAuthorizationHandler
  -> IAccountService
  -> AccountService
  -> AppDbContext
```

`AppDbContext` 是请求级服务，因此权限处理器也必须是 Scoped，避免跨请求复用数据库上下文。

#### 业务服务注册

位置：`src/BiShe.Infrastructure/DependencyInjection.cs`。

```csharp
services.AddScoped<IAccountService, AccountService>();
services.AddScoped<IBatchService, BatchService>();
services.AddScoped<ITopicService, TopicService>();
services.AddScoped<IEnrollmentService, EnrollmentService>();
services.AddScoped<IDashboardService, DashboardService>();
services.AddScoped<IStatisticsService, StatisticsService>();
services.AddScoped<IAuditService, AuditService>();
```

`IAccountService` 是认证和授权共用的关键服务：

- 登录时用于 `ValidateLoginAsync`。
- 授权时用于 `GetPermissionsAsync`。

#### 中间件注册顺序

位置：`src/BiShe.Web/Program.cs`。

```csharp
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
```

顺序不能交换：先由 `UseAuthentication` 解析 Cookie 生成 `HttpContext.User`，再由 `UseAuthorization` 执行策略，最后才允许进入控制器。

### 5.2 认证与授权服务的注入点

#### 关键注入点一：权限处理器

位置：`src/BiShe.Web/Authorization/PermissionAuthorization.cs`。

```csharp
public sealed class PermissionAuthorizationHandler(IAccountService accounts)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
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
    }
}
```

这里的 `PermissionAuthorizationHandler(IAccountService accounts)` 是授权链路最关键的注入点。`accounts` 不是手动 `new` 出来的，而是 ASP.NET Core 授权中间件从 DI 容器解析处理器时注入的。

完整解析链：

```text
AuthorizationMiddleware
  -> DI 容器解析 IAuthorizationHandler
  -> 创建 PermissionAuthorizationHandler
  -> 构造函数注入 IAccountService
  -> 映射到 AccountService
  -> 构造函数注入 AppDbContext
  -> GetPermissionsAsync 查询用户权限
```

#### 关键注入点二：动态策略提供器

```csharp
public sealed class PermissionPolicyProvider(
    IOptions<AuthorizationOptions> options)
    : IAuthorizationPolicyProvider
```

`IOptions<AuthorizationOptions>` 由框架通过构造函数注入，用于读取默认授权选项。

#### 关键注入点三：登录控制器

位置：`src/BiShe.Web/Controllers/AccountController.cs`。

```csharp
public sealed class AccountController(
    IAccountService accounts,
    IAuditService audit) : AppController
```

登录时注入 `IAccountService`，调用：

```csharp
var user = await accounts.ValidateLoginAsync(
    model.Account,
    model.Password,
    ct);
```

验证成功后写入身份 Claims 并签发 Cookie：

```csharp
var claims = new List<Claim>
{
    new(ClaimTypes.NameIdentifier, user.Id.ToString()),
    new(ClaimTypes.Name, user.Name),
    new("account", user.Account),
    new("major", user.Major ?? string.Empty)
};

var principal = new ClaimsPrincipal(
    new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

await HttpContext.SignInAsync(
    CookieAuthenticationDefaults.AuthenticationScheme,
    principal);
```

这里只把身份信息写入 Cookie，不把角色和权限写入 Cookie。

#### 关键注入点四：业务控制器

例如 `src/BiShe.Web/Controllers/ApplicationsController.cs`：

```csharp
public sealed class ApplicationsController(
    IEnrollmentService enrollments) : AppController
```

控制器构造函数注入应用层接口，运行时由 DI 映射到 `EnrollmentService`。

#### 关键注入点五：Razor 视图

位置：`src/BiShe.Web/Views/Shared/_Layout.cshtml`、`src/BiShe.Web/Views/Topics/Index.cshtml`。

```cshtml
@inject IAccountService AccountService
```

视图使用它查询当前用户权限并决定是否显示菜单或按钮。这属于界面体验层，不能代替服务端授权。

### 5.3 什么是认证与授权服务的注入点

注入点是指“使用方声明自己需要某个服务，并由依赖注入容器在创建对象时把实现传进来”的位置。

在本项目中：

```text
注册：Program.cs / DependencyInjection.cs
  告诉 DI 容器“接口对应哪个实现”

注入点：构造函数参数 / @inject
  对象声明“我需要哪个服务”

解析：运行时由 DI 创建对象并传入依赖
  不需要在业务代码中 new AppDbContext 或 new AccountService
```

因此应区分：

| 概念 | 本项目位置 | 作用 |
|---|---|---|
| 服务注册 | `Program.cs`、`DependencyInjection.cs` | 配置接口和实现的映射及生命周期 |
| 构造函数注入点 | `PermissionAuthorizationHandler(IAccountService accounts)` 等 | 运行时获得服务实例 |
| Razor 视图注入点 | `@inject IAccountService AccountService` | 视图中获取权限数据 |
| 认证中间件执行点 | `app.UseAuthentication()` | 解析 Cookie，生成当前用户 |
| 授权中间件执行点 | `app.UseAuthorization()` | 执行策略并调用权限处理器 |

### 5.4 权限如何在接口上声明

控制器方法通过自定义特性声明权限：

```csharp
[RequirePermission(PermissionCodes.ApplicationsReview)]
public async Task<IActionResult> ReviewQueue(
    string? status,
    string? keyword,
    int page = 1,
    CancellationToken ct = default)
```

`PermissionCodes.ApplicationsReview` 的值是：

```text
Applications.Review
```

`RequirePermissionAttribute` 将权限码转换成策略名：

```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string code)
    {
        Code = code;
        Policy = $"{PermissionPolicyProvider.Prefix}{code}";
    }

    public string Code { get; }
}
```

实际策略名：

```text
Permission:Applications.Review
```

### 5.5 请求如何被拦截

1. `UseAuthentication` 解析 `BiShe.Auth` Cookie，生成 `HttpContext.User`。
2. 路由匹配到控制器方法，读取 `[RequirePermission]` 元数据。
3. `UseAuthorization` 请求 `PermissionPolicyProvider` 生成策略。
4. 策略包含“必须已登录”和 `PermissionRequirement(code)` 两个要求。
5. 授权服务调用 `PermissionAuthorizationHandler`。
6. 处理器读取 `ClaimTypes.NameIdentifier`，调用 `IAccountService.GetPermissionsAsync`。
7. 查询数据库链路：

```text
UserRoles
  -> RolePermissions
  -> Permissions
  -> Distinct 权限码集合
```

8. 权限集合包含接口要求的权限码时调用 `context.Succeed(requirement)`，请求进入控制器。

### 5.6 权限通过时的代码链路

以教师访问 `/Applications/ReviewQueue` 为例：

```text
GET /Applications/ReviewQueue
  -> UseAuthentication 解析 Cookie
  -> 读取 RequirePermission("Applications.Review")
  -> PermissionPolicyProvider 生成 Permission:Applications.Review
  -> PermissionAuthorizationHandler
  -> AccountService.GetPermissionsAsync(userId)
  -> 查询 UserRoles、RolePermissions、Permissions
  -> 权限集合包含 Applications.Review
  -> context.Succeed(requirement)
  -> 授权通过
  -> ApplicationsController.ReviewQueue 执行
  -> EnrollmentService.GetReviewQueueAsync
  -> 只返回当前教师有效指导课题下的报名
```

两层控制：

```text
第一层 RBAC：是否拥有 Applications.Review 权限
第二层数据范围：报名是否属于当前教师负责的课题
```

### 5.7 权限不通过时的三条代码链路

#### 场景一：没有登录

```text
请求受保护接口
  -> 没有有效 Cookie
  -> RequireAuthenticatedUser 不满足
  -> Challenge
  -> 跳转 /Account/Login?ReturnUrl=原地址
```

#### 场景二：已登录但没有权限

```text
Cookie 有效
  -> 查询权限集合
  -> 不包含接口要求的权限码
  -> 处理器不调用 context.Succeed
  -> PermissionRequirement 保持未满足
  -> Forbid
  -> 跳转 /Account/AccessDenied
  -> 控制器方法不执行
```

处理器没有调用 `context.Fail()`，而是直接返回。因为没有任何处理器调用 `context.Succeed()`，该要求仍然未满足，最终结果为 `Forbidden`。

#### 场景三：有接口权限，但没有课题数据范围

```text
RBAC 授权通过
  -> 控制器方法执行
  -> EnrollmentService.ReviewAsync
  -> 查询 TopicTeachers 是否为该课题的 Primary + Accepted 教师
  -> 未找到关系
  -> return ServiceResult.Fail("您无权审核该课题的报名。")
  -> 控制器写入错误提示并重定向
```

这条链路不是 403，因为教师拥有审核接口权限，失败发生在业务层的数据范围校验。

### 5.8 现场回答模板

问：认证与授权服务的注册位置是哪里？

> 认证注册在 `Program.cs` 的 `AddAuthentication().AddCookie(...)`；授权注册在同一文件的 `AddAuthorization()`、`AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>()` 和 `AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>()`。业务服务如 `IAccountService` 注册在 `DependencyInjection.cs`，数据库上下文注册在 `Program.cs` 的 `AddDbContext`。

问：认证与授权服务的注入点是哪里？

> 授权链路的注入点是 `PermissionAuthorizationHandler(IAccountService accounts)`。框架解析处理器时注入 Scoped 的 `IAccountService`，再由 `AccountService(AppDbContext db)` 注入数据库上下文。登录链路的注入点是 `AccountController(IAccountService accounts, IAuditService audit)`。视图里也有 `@inject IAccountService`，但只用于显示菜单。

问：什么是注入点？

> 注入点是对象通过构造函数参数或 `@inject` 声明依赖的位置，由 DI 容器在运行时创建并传入实例。注册是告诉容器“接口对应哪个实现”，注入点则是使用方声明“我需要哪个服务”。

---

## 6. 第三方组件、许可证与履行方式

### 6.1 主要第三方组件

| 组件 | 来源 | 版本或提交号 | 许可证 | 用途 |
|---|---|---|---|---|
| .NET / ASP.NET Core | `https://github.com/dotnet/aspnetcore` | 目标框架 `net9.0`；SDK `9.0.200` | MIT | Web 运行时、MVC、Cookie 认证、授权框架 |
| Entity Framework Core | `https://github.com/dotnet/efcore` | `9.0.2`；提交 `7bb42e8dd6df45b8570b7cb7ccdcfd5fb6460b0e` | MIT | ORM、实体映射和查询 |
| EF Core SQL Server Provider | `https://github.com/dotnet/efcore` | `9.0.2`；提交 `7bb42e8dd6df45b8570b7cb7ccdcfd5fb6460b0e` | MIT | SQL Server 访问、事务和过滤索引 |
| EF Core SQLite Provider | `https://github.com/dotnet/efcore` | `9.0.2` | MIT | 无 SQL Server 时的本地演示开关 |
| Microsoft.Data.SqlClient | `https://github.com/dotnet/sqlclient` | `5.1.6` | MIT | SQL Server 协议驱动 |
| SQLitePCLRaw | `https://github.com/ericsink/SQLitePCL.raw` | `2.1.10` | Apache-2.0 | SQLite 本地运行时封装 |
| SQLite | `https://www.sqlite.org` | 由 SQLitePCLRaw 捆绑 | Public Domain | SQLite 数据库引擎 |
| Lucide | `https://lucide.dev` | 本地 SVG 图标子集 | ISC | 界面图标 |

项目没有复制网络上的完整系统，没有使用 GPL 或 AGPL 组件。

`Microsoft.Data.SqlClient` 的传递依赖还包括 `Azure.Identity`、`Microsoft.Identity.Client` 和若干 `Microsoft.Extensions.*`、`System.*` 包。它们均由官方 NuGet 包还原，主体使用 MIT 许可证；版本由 NuGet 包依赖关系锁定。

### 6.2 已履行的许可证义务

1. 在 `README.md` 列出组件、版本、许可证和用途，在 `docs/THIRD_PARTY_NOTICES.md` 补充来源地址、版本、许可证和用途。
2. 在项目文件中锁定 NuGet 包版本，例如 `BiShe.Infrastructure.csproj`。
3. 使用官方 NuGet 源还原，不删除包中的版权和许可证元数据。
4. 没有把第三方源码伪装成自研代码，也没有删除版权声明。
5. Lucide 的完整 ISC 许可证文本随源码保存。
6. 没有引入 GPL、AGPL 等具有强传染性的依赖。

### 6.3 展示履行最好的例子：Entity Framework Core 9.0.2

#### 证据一：项目文件锁定准确版本

位置：`src/BiShe.Infrastructure/BiShe.Infrastructure.csproj`。

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore" Version="9.0.2" />
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="9.0.2" />
<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="9.0.2" />
```

#### 证据二：第三方清单写明来源、版本、许可证和用途

位置：`docs/THIRD_PARTY_NOTICES.md`。

```markdown
| Entity Framework Core | https://github.com/dotnet/efcore | 9.0.2 | MIT | ORM |
| EF Core SQL Server provider | https://github.com/dotnet/efcore | 9.0.2 | MIT | SQL Server access |
| EF Core SQLite provider | https://github.com/dotnet/efcore | 9.0.2 | MIT | Optional local UI fallback only |
```

#### 证据三：官方 NuGet 包保留许可证和仓库元数据

还原后的官方 `.nuspec` 中包含：

```xml
<requireLicenseAcceptance>true</requireLicenseAcceptance>
<license type="expression">MIT</license>
<licenseUrl>https://licenses.nuget.org/MIT</licenseUrl>
<repository type="git"
            url="https://github.com/dotnet/efcore"
            commit="7bb42e8dd6df45b8570b7cb7ccdcfd5fb6460b0e" />
```

这说明项目使用的是官方 MIT 许可包，版本和源码提交号可以追溯。

#### 证据四：没有复制第三方源码

项目只通过 `PackageReference` 使用编译后的 NuGet 包，没有复制 EF Core 源码到仓库，也没有删除其版权和许可元数据。

### 6.4 另一个可展示例子：Lucide 图标许可证

图标路径位于 `src/BiShe.Web/wwwroot/icons.svg`，本地许可证全文位于：

```text
src/BiShe.Web/wwwroot/licenses/lucide-LICENSE.txt
```

许可证开头保留：

```text
ISC License

Copyright (c) for portions of Lucide are held by Cole Bemis 2013-2022
as part of Feather (MIT). All other copyright (c) for Lucide are held
by Lucide Contributors 2022.
```

项目把图标路径内联到本地 SVG Sprite，不从外部网络加载，并且保留完整 copyright 和 permission notice，符合 ISC 许可证要求。

### 6.5 现场回答模板

> 系统主要使用了 ASP.NET Core 9、EF Core 9.0.2、SQL Server Provider、SQLite Provider、Microsoft.Data.SqlClient 和 Lucide 图标，许可证分别为 MIT、Apache-2.0、Public Domain 和 ISC，没有 GPL/AGPL。README 列出了组件版本、许可证和用途，THIRD_PARTY_NOTICES 进一步列出源码来源；项目文件锁定版本，第三方版权声明和元数据没有被删除。以 EF Core 9.0.2 为例，项目通过官方 NuGet 引入，`.csproj` 锁定 9.0.2，官方包的元数据包含 MIT 许可证和 Git 提交号 `7bb42e8dd6df45b8570b7cb7ccdcfd5fb6460b0e`。Lucide 的完整 ISC 许可证文本也保存在 `wwwroot/licenses/lucide-LICENSE.txt`。

---

## 7. 现场检查推荐打开顺序

1. 打开本文件第 1 节，讲 R5 唯一录取联动。
2. 打开 `EnrollmentService.ReviewAsync` 和 `AppDbContext` 的过滤唯一索引。
3. 打开第 2 节，讲 PBKDF2 参数、数据库格式查询和四项验证测试。
4. 打开第 3 节，依次展示 `site.css`、`site.js`、`AppUi.cs`、`_EmptyState.cshtml`。
5. 打开 `docs/diagrams/database-er-diagram.svg` 展示 E-R 图。
6. 打开 `Program.cs`、`DependencyInjection.cs`、`PermissionAuthorization.cs`，回答注册点和注入点。
7. 打开 `docs/THIRD_PARTY_NOTICES.md`、`BiShe.Infrastructure.csproj` 和 `lucide-LICENSE.txt`，展示许可证履行。

最终总结：

> 本系统以 RBAC 权限码控制接口访问，以服务层课题归属控制数据范围，以事务、行锁和数据库唯一索引保证唯一录取一致性；界面采用统一设计令牌和统一状态反馈规范；数据库使用 11 张规范化业务表；第三方组件均为宽松许可证并保留了来源、版本和许可声明。
