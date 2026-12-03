using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.Controllers;

[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminController(IVenueSettlementService settlementService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await settlementService.GetAdminDashboardAsync();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateVenue([Bind(Prefix = "NewVenue")] CreateVenueViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "新增場地資料格式有誤，請檢查必填欄位與容納人數。";
            return RedirectToAction(nameof(Index));
        }

        var result = await settlementService.CreateVenueAsync(model);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSlot([Bind(Prefix = "NewSlot")] CreateSlotViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "新增開放時段資料格式有誤，請檢查日期、開始及結束時間。";
            return RedirectToAction(nameof(Index));
        }

        var result = await settlementService.CreateSlotAsync(model);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>期末 Demo 專用控制台：一鍵切換場次狀態（開放登記 → 限時競賽 → 立即結算）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DemoTransition(int slotId, SlotStatus targetStatus)
    {
        var result = await settlementService.DemoTransitionStatusAsync(slotId, targetStatus);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>立即結算場次（第 1 名正取、第 2–3 名候補、其餘發放 100 信用幣）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SettleSlot(int slotId)
    {
        var result = await settlementService.SettleSlotAsync(slotId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>現場報到核銷：準時報到（CheckedIn + 150 信用幣 + 信用積分）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(int slotId)
    {
        var result = await settlementService.CheckInWinnerAsync(slotId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>現場報到核銷：放鳥未到（NoShow + 扣信用分停權 + 自動遞補候補者）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNoShow(int slotId)
    {
        var result = await settlementService.MarkWinnerNoShowAsync(slotId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SuspendStudent(int userId, int days = 7)
    {
        var result = ModelState.IsValid
            ? await settlementService.SuspendStudentAsync(userId, days)
            : new ServiceResult(false, "停權天數須為 1 至 30 天的整數。");
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnsuspendStudent(int userId)
    {
        var result = await settlementService.UnsuspendStudentAsync(userId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}
