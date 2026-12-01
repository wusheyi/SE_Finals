using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using WebApp.Models;
using WebApp.Services;

namespace WebApp.Controllers;

public class HomeController(IVenueService venueService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? currentUserId = int.TryParse(idStr, out var id) ? id : null;
        var model = await venueService.GetHomeDashboardAsync(currentUserId);
        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
