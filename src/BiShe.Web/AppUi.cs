using BiShe.Domain;

namespace BiShe.Web;

// UI 统一映射：状态文案、状态 CSS 类、时间格式和头像首字集中维护，
// 各页面不重复写 switch，保证同一状态在全站显示一致。
public static class AppUi
{
    public static string DateTimeText(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "—";

    public static string ShortDate(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("MM月dd日 HH:mm") ?? "—";

    public static string ApplicationStatusText(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "待审核",
        ApplicationStatus.Approved => "已录取",
        ApplicationStatus.Rejected => "未通过",
        ApplicationStatus.Withdrawn => "已撤回",
        ApplicationStatus.Invalidated => "已失效",
        ApplicationStatus.Exited => "已退出",
        _ => "—"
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

    public static string TopicStatusText(TopicStatus status, int approved, int capacity)
    {
        if (status == TopicStatus.Published && approved >= capacity)
        {
            return "已满额";
        }
        return status switch
        {
            TopicStatus.Published => "报名中",
            TopicStatus.Closed => "已关闭",
            TopicStatus.Withdrawn => "已撤回",
            _ => "—"
        };
    }

    public static string TopicStatusClass(TopicStatus status, int approved, int capacity)
    {
        if (status == TopicStatus.Published && approved >= capacity)
        {
            return "status-invalid";
        }
        return status switch
        {
            TopicStatus.Published => "status-approved",
            TopicStatus.Closed => "status-muted",
            TopicStatus.Withdrawn => "status-rejected",
            _ => "status-muted"
        };
    }

    public static string TopicInvitationStatusText(TopicInvitationStatus status) => status switch
    {
        TopicInvitationStatus.Pending => "待处理",
        TopicInvitationStatus.Accepted => "已接受",
        TopicInvitationStatus.Rejected => "已拒绝",
        TopicInvitationStatus.Cancelled => "已取消",
        _ => "-"
    };

    public static string TopicInvitationStatusClass(TopicInvitationStatus status) => status switch
    {
        TopicInvitationStatus.Pending => "status-pending",
        TopicInvitationStatus.Accepted => "status-approved",
        TopicInvitationStatus.Rejected => "status-rejected",
        TopicInvitationStatus.Cancelled => "status-muted",
        _ => "status-muted"
    };

    public static string Initial(string name) =>
        string.IsNullOrWhiteSpace(name) ? "用" : name.Trim()[..1];
}
