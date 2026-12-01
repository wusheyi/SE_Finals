using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.ViewComponents;

/// <summary>導覽列一鍵切換測試帳號下拉選單（方便期末 Demo 切換學生與管理員視角）</summary>
public class DemoAccountSwitcherViewComponent(IAuthService authService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        User? currentUser = null;
        var userIdStr = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(userIdStr, out var userId))
        {
            currentUser = await authService.GetByIdAsync(userId);
        }

        var demoUsers = await authService.GetDemoUsersAsync();
        var returnUrl = $"{HttpContext.Request.Path}{HttpContext.Request.QueryString}";

        return View(new DemoAccountSwitcherViewModel
        {
            CurrentUser = currentUser,
            DemoUsers = demoUsers,
            ReturnUrl = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl
        });
    }
}
