using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.Controllers;

public class GameController(IGameService gameService) : Controller
{
    [Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
    [HttpGet]
    public async Task<IActionResult> Play(int slotId)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Play), new { slotId }) });
        }

        var vm = await gameService.GetPlayViewModelAsync(userId.Value, slotId);
        if (vm is null)
        {
            TempData["ErrorMessage"] = "找不到指定的場地競賽時段。";
            return RedirectToAction("Index", "Venues");
        }

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Leaderboard(int slotId)
    {
        var vm = await gameService.GetLeaderboardPageAsync(slotId, GetCurrentUserId());
        if (vm is null)
        {
            TempData["ErrorMessage"] = "找不到指定的場地時段。";
            return RedirectToAction("Index", "Venues");
        }

        return View(vm);
    }

    [Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartSession([FromBody] StartSessionRequest request)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized(new StartSessionResponse { Success = false, Message = "請先登入。" });
        }

        var result = await gameService.StartSessionAsync(userId.Value, request.SlotId);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitResult([FromBody] SubmitResultRequest request)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized(new SubmitResultResponse { Success = false, Message = "請先登入。" });
        }

        var result = await gameService.SubmitResultAsync(userId.Value, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpGet]
    public async Task<IActionResult> LeaderboardData(int slotId)
    {
        var entries = await gameService.GetLeaderboardAsync(slotId, GetCurrentUserId());
        return Ok(entries);
    }

    private int? GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : null;
    }
}
