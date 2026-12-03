using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Models.ViewModels;
using WebApp.Services;

namespace WebApp.Controllers;

public class VenuesController(IVenueService venueService, IAuthService authService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Campus? campus, VenueCategory? category, SlotStatus? status)
    {
        var currentUserId = GetCurrentUserId();
        var currentUser = currentUserId.HasValue
            ? await authService.GetByIdAsync(currentUserId.Value)
            : null;

        var slots = await venueService.GetFilteredSlotsAsync(campus, category, status, currentUserId);

        return View(new VenueListViewModel
        {
            SelectedCampus = campus,
            SelectedCategory = category,
            SelectedStatus = status,
            CurrentUser = currentUser,
            Slots = slots
        });
    }

    [Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int slotId, string? returnUrl = null)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue)
        {
            return RedirectToAction("Login", "Account", new { returnUrl });
        }

        var result = await venueService.RegisterForSlotAsync(currentUserId.Value, slotId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = $"{nameof(UserRole.Student)},{nameof(UserRole.Club)}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRegistration(int slotId, string? returnUrl = null)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue)
        {
            return RedirectToAction("Login", "Account", new { returnUrl });
        }

        var result = await venueService.CancelRegistrationAsync(currentUserId.Value, slotId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    private int? GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : null;
    }
}
