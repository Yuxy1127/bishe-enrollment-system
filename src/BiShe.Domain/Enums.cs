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
    public const string JointInvite = "Joint.Invite";
    public const string JointRespond = "Joint.Respond";
    public const string JointManage = "Joint.Manage";
    public const string ResultsPublish = "Results.Publish";
    public const string ExitRecordsView = "ExitRecords.View";

    public static readonly IReadOnlyList<(string Code, string Name, string Group)> All =
    [
        (DashboardView, "查看工作台", "基础"),
        (TopicsView, "浏览课题", "课题"),
        (TopicsCreate, "发布课题", "课题"),
        (TopicsManageOwn, "管理本人参与课题", "课题"),
        (TopicsWithdraw, "撤回课题", "课题"),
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
        (JointInvite, "邀请联合指导", "联合指导"),
        (JointRespond, "处理联合指导邀请", "联合指导"),
        (JointManage, "维护联合指导教师", "联合指导"),
        (ResultsPublish, "发布最终结果", "统计"),
        (ExitRecordsView, "查看退出记录", "统计")
    ];
}
