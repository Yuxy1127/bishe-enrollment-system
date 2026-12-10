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
    public async Task<IActionResult> MyStudents(CancellationToken ct)
    {
        ViewBag.ManagedTopics = await topics.GetManagedTopicsAsync(CurrentUserId, ct);
        return View(await enrollments.GetMyStudentsAsync(CurrentUserId, ct));
    }
}
