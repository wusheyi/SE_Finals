using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Services;

namespace WebApp.Controllers;

/// <summary>
/// 學生／社團個人養魚池控制器（負責魚隻養成 CRUD、飼料採購餵食、裝飾品買賣與擺放切換）
/// </summary>
[Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
public class PondController(IPondService pondService) : Controller
{
    private const string AnimTempDataKey = "PondAnimationEvent";

    /// <summary>個人魚池主頁（動態 Canvas 魚池、魚群養成、飼料補給、裝飾工坊）</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var animationEvent = TempData[AnimTempDataKey] as string;
        var vm = await pondService.GetPondDashboardAsync(userId.Value, animationEvent);
        if (vm is null)
        {
            return RedirectToAction("Login", "Account");
        }

        return View(vm);
    }

    /// <summary>查詢單隻魚詳細資料（JSON，供魚池互動檢視）</summary>
    [HttpGet]
    public async Task<IActionResult> FishDetail(int fishId)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var detail = await pondService.GetFishDetailAsync(userId.Value, fishId);
        return detail is null ? NotFound() : Ok(detail);
    }

    /// <summary>前端掛在個人魚池頁面時每 1 分鐘上報心跳，扣除在線飽食度（每分鐘 -1，防多分頁重複扣）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Heartbeat()
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var result = await pondService.ProcessOnlineHeartbeatAsync(userId.Value);
        return Ok(result);
    }

    /// <summary>使用者點擊魚池水面指定座標投放單顆飼料，當魚游到吃下時由後端扣除庫存並更新飽食度與等級</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DropFeed([FromBody] Models.ViewModels.DropFeedRequest request)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized(new Models.ViewModels.DropFeedResponse { Success = false, Message = "請先登入。" });
        }

        var result = await pondService.DropFeedFishAsync(userId.Value, request.FishId, request.FoodType);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    /// <summary>以魚池積分購買飼料</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyFood(FishFoodType foodType)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.BuyFoodAsync(userId.Value, foodType);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>餵食指定魚隻（消耗 1 份飼料，回復飽食度並增加成長經驗）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FeedFish(int fishId, FishFoodType foodType = FishFoodType.BasicPellets)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.FeedFishAsync(userId.Value, fishId, foodType);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>全池撒飼料（依庫存優先餵食最餓的魚群）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FeedAll(FishFoodType foodType = FishFoodType.BasicPellets)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.FeedAllFishAsync(userId.Value, foodType);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>替魚隻自訂暱稱</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameFish(int fishId, string nickname)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.RenameFishAsync(userId.Value, fishId, nickname);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>放生魚隻（釋放魚池空間並回饋生態積分）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseFish(int fishId)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.ReleaseFishAsync(userId.Value, fishId);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>以魚池積分購買魚池裝飾品（購入後預設立即擺放）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyDecoration(PondDecorationType decorationType)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.BuyDecorationAsync(userId.Value, decorationType);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>切換已擁有魚池裝飾品的擺放／收起狀態</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDecoration(PondDecorationType decorationType)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return RedirectToAction("Login", "Account");
        }

        var result = await pondService.ToggleDecorationAsync(userId.Value, decorationType);
        ApplyFeedback(result);
        return RedirectToAction(nameof(Index));
    }

    private void ApplyFeedback(PondActionResult result)
    {
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        if (!string.IsNullOrEmpty(result.AnimationEvent))
        {
            TempData[AnimTempDataKey] = result.AnimationEvent;
        }
    }

    private int? GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : null;
    }
}
