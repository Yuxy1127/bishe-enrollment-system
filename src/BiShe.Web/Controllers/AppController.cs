using BiShe.Application;
using BiShe.Web.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public abstract class AppController : Controller
{
    protected Guid CurrentUserId => User.GetUserId();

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
