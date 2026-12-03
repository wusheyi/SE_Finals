using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.ViewComponents;

/// <summary>顯示目前登入身分與開發環境的測試參賽帳號選單。</summary>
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

        var demoUsers = authService.DemoQuickSwitchEnabled && currentUser is not null && DemoAccounts.CanQuickSwitch(currentUser)
            ? (await authService.GetDemoUsersAsync()).Where(DemoAccounts.CanQuickSwitch).ToList()
            : [];
        var returnUrl = ViewContext.ViewData.Model switch
        {
            LoginViewModel login => login.ReturnUrl ?? Url.Action("Index", "Venues"),
            RegisterViewModel register => register.ReturnUrl ?? Url.Action("Index", "Venues"),
            _ when HttpMethods.IsGet(HttpContext.Request.Method) => $"{HttpContext.Request.Path}{HttpContext.Request.QueryString}",
            _ => null
        };

        return View(new DemoAccountSwitcherViewModel
        {
            CurrentUser = currentUser,
            DemoUsers = demoUsers,
            ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/"
        });
    }
}
