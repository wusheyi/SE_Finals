using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.Controllers;

public class AccountController(IAuthService authService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        ViewBag.DemoUsers = await authService.GetDemoUsersAsync();
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        ViewBag.DemoUsers = await authService.GetDemoUsersAsync();
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await authService.AuthenticateAsync(model.StudentId, model.Password);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "學號／帳號或密碼錯誤，請重新確認。");
            return View(model);
        }

        await SignInUserAsync(user);
        TempData["SuccessMessage"] = $"歡迎回來，{user.DisplayName}（{user.StudentId}）！";

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Venues");
    }

    /// <summary>期末 Demo 用：導覽列一鍵切換測試帳號</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickSwitch(string studentId, string? returnUrl = null)
    {
        var user = await authService.GetByStudentIdAsync(studentId);
        if (user is null)
        {
            TempData["ErrorMessage"] = $"找不到測試帳號：{studentId}";
            return RedirectToLocal(returnUrl);
        }

        await SignInUserAsync(user);
        TempData["SuccessMessage"] = $"已切換至 {user.Role.ToDisplayName()} 視角：{user.DisplayName}（{user.StudentId}）";
        return RedirectToLocal(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(string? returnUrl = null)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["SuccessMessage"] = "您已登出系統。";
        return RedirectToLocal(returnUrl);
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        TempData["ErrorMessage"] = "此功能僅限「場地管理員」存取，請使用右上角「切換測試帳號」切換至 ADMIN001。";
        return RedirectToAction("Index", "Home");
    }

    private Task SignInUserAsync(User user)
    {
        var principal = authService.CreateClaimsPrincipal(user);
        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
