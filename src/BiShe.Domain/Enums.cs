/*- ApplicationStatus：待审核、已录取、未通过、已撤回、已失效、已退出。
- TopicStatus：报名中、已关闭、已撤回。
- TopicInvitationStatus：教师邀请待处理、已接受、已拒绝、已取消。
- TeacherAssignmentRole：指导教师关系角色，目前只使用 Primary。
- InvitationStatus：旧邀请状态兼容字段，目前只使用 Accepted。
- PermissionCodes：统一维护权限码，例如 Topics.Create、Applications.Review
*/

namespace BiShe.Domain;

public enum ApplicationStatus
{
    Pending,
    Approved,
    Rejected,
    Withdrawn,
    Invalidated,
    Exited
}

public enum TopicStatus
{
    Published,
    Closed,
    Withdrawn
}

public enum TopicInvitationStatus
{
    Pending,
    Accepted,
    Rejected,
    Cancelled
}

public enum TeacherAssignmentRole
{
    Primary,
    Joint
}

public enum InvitationStatus
{
    Pending,
    Accepted,
    Rejected,
    Left
}

public static class PermissionCodes
{
    public const string DashboardView = "Dashboard.View";
    public const string TopicsView = "Topics.View";
    public const string TopicsCreate = "Topics.Create";
    public const string TopicsManageOwn = "Topics.ManageOwn";
    public const string TopicsWithdraw = "Topics.Withdraw";
    public const string TopicsInviteStudent = "Topics.InviteStudent";
    public const string InvitationsViewOwn = "Invitations.ViewOwn";
    public const string InvitationsRespond = "Invitations.Respond";
    public const string ApplicationsSubmit = "Applications.Submit";
    public const string ApplicationsWithdrawOwn = "Applications.WithdrawOwn";
    public const string ApplicationsViewOwn = "Applications.ViewOwn";
    public const string ApplicationsReview = "Applications.Review";
    public const string ApplicationsExit = "Applications.Exit";
    public const string StudentResultView = "StudentResult.View";
    public const string TeacherStudentsView = "TeacherStudents.View";
    public const string UsersManage = "Users.Manage";
    public const string RolesManage = "Roles.Manage";
    public const string BatchesManage = "Batches.Manage";
    public const string StatisticsView = "Statistics.View";
    public const string LogsView = "Logs.View";
    public const string ResultsPublish = "Results.Publish";
    public const string ExitRecordsView = "ExitRecords.View";

    public static readonly IReadOnlyList<(string Code, string Name, string Group)> All =
    [
        (DashboardView, "查看工作台", "基础"),
        (TopicsView, "浏览课题", "课题"),
        (TopicsCreate, "发布课题", "课题"),
        (TopicsManageOwn, "管理本人参与课题", "课题"),
        (TopicsWithdraw, "撤回课题", "课题"),
        (TopicsInviteStudent, "邀请学生进入课题", "课题"),
        (InvitationsViewOwn, "查看本人邀请", "报名"),
        (InvitationsRespond, "处理本人邀请", "报名"),
        (ApplicationsSubmit, "提交报名", "报名"),
        (ApplicationsWithdrawOwn, "撤回待审核报名", "报名"),
        (ApplicationsViewOwn, "查看本人报名", "报名"),
        (ApplicationsReview, "审核报名", "审核"),
        (ApplicationsExit, "办理退出", "审核"),
        (StudentResultView, "查看毕设归属", "学生"),
        (TeacherStudentsView, "查看指导的学生", "教师"),
        (UsersManage, "维护用户", "系统"),
        (RolesManage, "维护角色与授权", "系统"),
        (BatchesManage, "维护批次", "系统"),
        (StatisticsView, "查看全局统计", "统计"),
        (LogsView, "查看操作日志", "系统"),
        (ResultsPublish, "发布最终结果", "统计"),
        (ExitRecordsView, "查看退出记录", "统计")
    ];
}
