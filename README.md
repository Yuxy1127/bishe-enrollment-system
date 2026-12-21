# 毕设双选 · 毕设报名管理系统

一个面向本科毕业设计师生双选的 ASP.NET Core 管理系统。系统覆盖课题发布、教师“我的课题”、学生报名与个人信息、教师审核、唯一录取联动、指导教师办理退出、批次配置、RBAC0 授权、统计与审计日志。

https://github.com/Yuxy1127/bishe-enrollment-system.git

- 原始题目：[第一题-毕设报名管理系统1207.md](docs/第一题-毕设报名管理系统1207.md)

![管理端工作台](docs/screenshots/admin-dashboard.png)

## 技术栈

- .NET 9 / ASP.NET Core MVC / C#
- Entity Framework Core 9
- SQL Server 2019+ 或 SQL Server Express LocalDB
- 原生 HTML、CSS、JavaScript，无旧式服务端控件皮肤
- PBKDF2-SHA256 密码哈希、Cookie 会话、服务端权限策略

> SQLite 仅保留为本机离线界面演示的可选开关；正式交付和评分数据库为 SQL Server。SQL Server 事务、`UPDLOCK/ROWLOCK`、过滤唯一索引均已实现。

## 项目结构

```text
BiSheEnrollmentSystem.sln
src/
  BiShe.Domain/          领域实体、枚举、权限点
  BiShe.Application/     DTO、服务契约
  BiShe.Infrastructure/  EF Core、SQL Server 事务、业务实现、种子数据
  BiShe.Web/             MVC、权限策略、Razor 页面、样式与脚本
scripts/
  00_create_database.sql
  01_schema.sql
  02_seed.sql
  03_verify.sql
  04_remove_joint_guidance.sql
docs/
  design.md              类图、状态机、权限矩阵、非功能需求、设计规范
  demo-script.md         8 分钟演示脚本
  THIRD_PARTY_NOTICES.md
```

## 部署步骤

### 1. 环境

- Windows 10/11 或 Windows Server
- .NET 9 SDK
- SQL Server 2019+，或 SQL Server Express LocalDB

### 2. 创建数据库与种子数据

在 SQL Server Management Studio 中依次打开并执行：

1. `scripts/00_create_database.sql`
2. `scripts/01_schema.sql`
3. `scripts/02_seed.sql`

也可以使用 `sqlcmd`：

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -i scripts/00_create_database.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -i scripts/01_schema.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -i scripts/02_seed.sql
```

`02_seed.sql` 结束时会输出用户、角色、权限点、课题和报名数量。

如果是升级已有数据库，请先执行 `scripts/04_remove_joint_guidance.sql`。该脚本会删除旧的联合指导权限、联合指导教师和待处理邀请，仅保留 `Primary + Accepted` 的主指导教师关系。

已有数据库需要启用教师邀请学生功能时，再执行 `scripts/05_add_topic_invitations.sql`。该脚本会新增 `TopicInvitations` 表、邀请索引以及教师和学生相关权限。

如果数据库为空且当前连接账号拥有建库/建表权限，应用启动时也会通过 EF Core 自动创建表并写入同样的演示数据。生产环境建议明确执行 SQL 脚本。

### 3. 配置连接字符串

默认配置位于 `src/BiShe.Web/appsettings.json`：

```json
"ConnectionStrings": {
  "Default": "Server=(localdb)\\MSSQLLocalDB;Database=BiSheEnrollment;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
}
```

使用完整 SQL Server 时，可修改为：

```json
"Default": "Server=localhost;Database=BiSheEnrollment;User Id=sa;Password=你的密码;TrustServerCertificate=True;MultipleActiveResultSets=true"
```

也可以使用环境变量，不修改源码：

```powershell
$env:Database__Provider = "SqlServer"
$env:ConnectionStrings__Default = "Server=localhost;Database=BiSheEnrollment;User Id=sa;Password=你的密码;TrustServerCertificate=True"
```

### 4. 还原、编译、运行

```powershell
dotnet restore BiSheEnrollmentSystem.sln
dotnet build BiSheEnrollmentSystem.sln
dotnet run --project src/BiShe.Web/BiShe.Web.csproj
```

浏览器打开终端输出的地址，通常是 `https://localhost:7xxx` 或 `http://localhost:5xxx`。

## 测试账号

| 角色 | 账号 | 密码 | 说明 |
|---|---|---|---|
| 管理员 | `admin` | `Admin@123` | 用户、角色授权、批次、统计、日志 |
| 教师 | `t1001` | `Teacher@123` | 陈立新，负责多个课题 |
| 教师 | `t1002` | `Teacher@123` | 周敏，负责课题发布与审核 |
| 教师 | `t1003` | `Teacher@123` | 吴海峰，可演示独立发布和审核 |
| 学生 | `s2023001` | `Student@123` | 已录取 |
| 学生 | `s2023002` | `Student@123` | 有多份待审核报名 |
| 学生 | `s2023003` | `Student@123` | 待审核 |
| 学生 | `s2023004` | `Student@123` | 适合演示重新报名和完整流程 |
| 学生 | `s2023005` | `Student@123` | 待审核 |

## 核心验收建议

1. **RBAC0 数据驱动**：管理员新增角色，勾选权限，再为新用户分配该角色；无需改代码。
2. **R5 唯一归属**：用教师通过一名学生后，该学生其他待审核报名自动变为“已失效”，原因“已被其他课题录取”。
3. **R7 名额上限**：课题目录显示剩余名额；满额后学生提交会被服务端拒绝。
4. **R6 退出**：学生页面没有退出入口；教师可从“我的课题”进入课题详情直接办理退出，也可从“报名审核”办理，办理后状态“已退出”，名额释放。
5. **R9 权限边界**：换用未参与某课题的教师访问该课题审核数据，服务端拒绝。
6. **审计**：管理员“操作日志”可查看执行人、对象、时间与详情。
7. **专业限制**：学生专业与课题面向专业不一致时，页面不提供报名入口，直接提交和审核也会被服务端拒绝。
8. **单一指导教师**：每个课题只保留一名指导教师，原联合指导入口、权限和数据均已移除。
9. **教师工作台**：教师可通过左侧“我的课题”直接查看本人课题详情、审核报名和办理退出。
10. **学生个人信息**：学生可从右上角头像菜单进入“个人信息”，查看账号、专业、邮箱和角色。

详细设计、类图、状态机、权限矩阵、非功能需求、设计规范和业务流程实现位置见 [docs/design.md](docs/design.md)。

编译、页面、移动端和端到端流程检查记录见 [docs/verification.md](docs/verification.md)。

答辩讲解、RBAC 授权链路、核心代码解释和设计取舍见 [docs/defense-guide.md](docs/defense-guide.md)。

## 可选：无 SQL Server 时查看界面

本机没有可用 SQL Server 时，可临时以 SQLite 启动同源业务代码用于界面演示：

```powershell
$env:Database__Provider = "Sqlite"
$env:ConnectionStrings__Default = "Data Source=C:\temp\bishing-demo.db"
dotnet run --project src/BiShe.Web/BiShe.Web.csproj
```

该方式仅用于本地演示，不替代题目要求的 SQL Server 交付数据库。

## AI 使用声明

本项目在以下模块使用了 AI 辅助生成与修改：

- 领域实体、DTO、服务契约和控制器骨架
- EF Core 映射、种子数据、事务业务逻辑
- Razor 页面、CSS 设计系统、JavaScript 交互
- 本 README、设计文档、演示脚本和 SQL 种子脚本

AI 生成内容均经过编译、启动、浏览器页面检查和业务规则核对。提交者答辩前应逐段阅读代码，能够解释任意模块的意图、数据流、事务边界和设计取舍。

## 外部代码与许可证

项目未复制网络完整系统，未使用 GPL/AGPL 代码。主要外部依赖均为宽松许可证：

| 依赖 | 版本 | 许可证 | 用途 |
|---|---|---|---|
| ASP.NET Core / .NET | 9.0 | MIT | Web 框架与运行时 |
| Microsoft.EntityFrameworkCore | 9.0.2 | MIT | ORM |
| Microsoft.EntityFrameworkCore.SqlServer | 9.0.2 | MIT | SQL Server 提供程序 |
| Microsoft.EntityFrameworkCore.Sqlite | 9.0.2 | MIT | 可选离线界面演示 |
| Microsoft.Data.SqlClient | 5.1.6 | MIT | SQL Server 驱动 |
| SQLite | 捆绑版本由 SQLitePCLRaw 提供 | Public Domain | 可选演示数据库 |
| Lucide 图标 | SVG 片段 | ISC | 本地图标库 |

来源与许可证全文见 [docs/THIRD_PARTY_NOTICES.md](docs/THIRD_PARTY_NOTICES.md) 和 `src/BiShe.Web/wwwroot/licenses/lucide-LICENSE.txt`。

## 数据库重置

需要重新演示初始数据时：

```sql
USE master;
ALTER DATABASE BiSheEnrollment SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
DROP DATABASE BiSheEnrollment;
```

然后重新执行 `00_create_database.sql`、`01_schema.sql`、`02_seed.sql`。
