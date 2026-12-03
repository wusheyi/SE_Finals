using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.Controllers;

public class AccountController(IAuthService authService, IAntiforgery antiforgery) : Controller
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

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Venues");
        }

        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Venues");
        }

        if (ModelState.IsValid)
        {
            var (success, message, user) = await authService.RegisterAsync(model);
            if (success && user is not null)
            {
                await SignInUserAsync(user);
                TempData["SuccessMessage"] = message;
                return Url.IsLocalUrl(model.ReturnUrl)
                    ? LocalRedirect(model.ReturnUrl!)
                    : RedirectToAction("Index", "Venues");
            }

            ModelState.AddModelError(string.Empty, message);
        }

        model.Password = model.ConfirmPassword = string.Empty;
        ModelState.SetModelValue(nameof(RegisterViewModel.Password), rawValue: null, attemptedValue: null);
        ModelState.SetModelValue(nameof(RegisterViewModel.ConfirmPassword), rawValue: null, attemptedValue: null);
        return View(model);
    }

    /// <summary>已登入的測試使用者可在開發環境切換其他測試參賽帳號。</summary>
    [HttpPost]
    public async Task<IActionResult> QuickSwitch(string studentId, string? returnUrl = null)
    {
        if (!authService.DemoQuickSwitchEnabled
            || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId)
            || await authService.GetByIdAsync(currentUserId) is not { } currentUser
            || !DemoAccounts.CanQuickSwitch(currentUser))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            return BadRequest();
        }

        var user = (await authService.GetDemoUsersAsync()).FirstOrDefault(u =>
            DemoAccounts.CanQuickSwitch(u) && u.StudentId.Equals(studentId?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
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

    public IActionResult AccessDenied()
    {
        var originalPath = new PathString(HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath);
        var fromQuickSwitch = originalPath.StartsWithSegments("/Account/QuickSwitch");
        ViewData["RequiredRoles"] = fromQuickSwitch ? "已登入的測試參賽帳號" :
            originalPath.StartsWithSegments("/Admin") ? "場地管理員" :
            originalPath.HasValue ? "學生或社團" : "依操作而定的授權角色";
        ViewData["AccessMessage"] = fromQuickSwitch
            ? "目前無法使用測試帳號快速切換。請使用學號或管理員帳號與密碼登入。"
            : "目前登入身分缺少使用這項功能的權限。";
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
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
