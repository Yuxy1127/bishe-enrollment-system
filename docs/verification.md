# 验收记录

验收日期：2026-12-10

## 已完成检查

| 检查项 | 结果 | 说明 |
|---|---|---|
| 全解决方案编译 | 通过 | `dotnet build src/BiShe.Web/BiShe.Web.csproj --no-restore`，0 警告、0 错误 |
| 桌面页面横向溢出 | 通过 | 1366×768 下登录、工作台、课题库、统计、审核页面 `body.scrollWidth = innerWidth` |
| 移动端页面横向溢出 | 通过 | 390×844 下学生工作台 `body.scrollWidth = innerWidth` |
| 静态资源加载 | 通过 | Playwright 检查无 404、无页面脚本异常 |
| 三角色路由冒烟 | 通过 | 管理员 12 个页面、教师 6 个页面、学生 3 个页面均返回 200 |
| 发布 → 报名 → 审核 → 失效 → 退出 | 通过 | Playwright 完成完整业务链路 |
| R5 唯一归属联动 | 通过 | 学生一份报名录取后，其他待审核报名显示“已失效”，原因“已被其他课题录取” |
| R6 退出 | 通过 | 教师二次确认并填写原因后办理退出，学生端无退出入口 |
| 联合指导邀请与接受 | 通过 | 主指导教师检索教师、发出邀请，被邀请教师接受后获得课题范围权限 |
| 新建角色和授权 | 通过 | 管理员创建角色、勾选权限，无需修改代码 |
| 新建用户和分配角色 | 通过 | 管理员创建用户、分配角色并再次调整角色 |
| 数据驱动导航 | 通过 | 管理员、教师、学生登录后的菜单由权限点决定 |
| 服务端越权拒绝 | 通过 | 教师访问 `/Admin/Users` 被重定向到无权页；提交非本人课题的审核请求被拒绝，报名状态保持待审核 |
| 报名专业限制 | 通过 | 软件工程学生访问人工智能课题时页面提示专业不匹配且无报名入口；直接构造提交和审核请求也被服务端拒绝 |

## 截图证据

- `login.png`：登录页
- `admin-dashboard.png`：管理员工作台
- `review-queue.png`：教师审核列表
- `student-mobile.png`：390px 移动端工作台
- `r5-invalidated.png`：R5 联动后其他报名显示“已失效”
- `exit-result.png`：退出办理成功、名额释放后的审核列表
- `major-mismatch.png`：学生专业与课题面向专业不匹配时的页面提示

## 关于 SQL Server 本机验证

当前执行环境中的 SQL Server 实例存在 Windows 身份验证 SSPI 限制，因此自动化页面验收使用了同源业务代码的可选 SQLite 开关。SQL Server 的正式建表脚本由 EF Core SQL Server 模型直接生成，密码种子、过滤唯一索引、外键和数据脚本均已提供在 `scripts/`。在具备正常 SQL Server/LocalDB 登录权限的机器上按 README 执行脚本即可。

正式实现中的关键 SQL Server 保障：

- `UX_Applications_OneApprovedPerStudent`：过滤唯一索引保证学生唯一录取。
- `IX_Applications_TopicId_StudentId`：阻止同题重复报名。
- `Serializable` 事务与 `UPDLOCK, ROWLOCK`：串行化同课题审核和报名关键区域。
- `TopicTeachers(TopicId, TeacherId)` 唯一索引：防止重复指导关系。
