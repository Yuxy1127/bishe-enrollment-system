using BiShe.Application;
using BiShe.Web.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public abstract class AppController : Controller
{
    protected Guid CurrentUserId => User.GetUserId();

    protected static PagedResult<T> PageOf<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize = 8)
    {
        var total = items.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var pageNumber = Math.Clamp(page, 1, totalPages);
        var pageItems = items
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();
        return new PagedResult<T>(pageItems, pageNumber, pageSize, total);
    }

    protected void Flash(ServiceResult result)
    {
        TempData["ToastType"] = result.Success ? "success" : "error";
        TempData["ToastMessage"] = result.Message;
    }

    protected void Flash<T>(ServiceResult<T> result)
    {
        TempData["ToastType"] = result.Success ? "success" : "error";
        TempData["ToastMessage"] = result.Message;
    }
}
