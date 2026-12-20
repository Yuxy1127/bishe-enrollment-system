using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class StudentsController(
    IEnrollmentService enrollments,
    ITopicService topics) : AppController
{
    [RequirePermission(PermissionCodes.TeacherStudentsView)]
    public async Task<IActionResult> MyStudents(
        string? keyword,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewBag.ManagedTopics = await topics.GetManagedTopicsAsync(CurrentUserId, ct);
        ViewBag.Keyword = keyword;
        var students = await enrollments.GetMyStudentsAsync(CurrentUserId, ct);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            students = students.Where(x =>
                x.StudentName.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.StudentAccount.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                (x.Major?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false) ||
                x.TopicTitle.Contains(value, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return View(PageOf(students, page, 8));
    }
}
