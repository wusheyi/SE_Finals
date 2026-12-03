using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Services;

var builder = WebApplication.CreateBuilder(args);

// 註冊 MVC 與資料庫上下文
builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 註冊 Cookie 驗證機制
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "NkustGoldfishAuth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var principal = context.Principal;
            if (principal?.FindFirstValue(AuthService.AuthenticationVersionClaim) == AuthService.AuthenticationVersion
                && int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var role = await db.Users.Where(u => u.Id == userId)
                    .Select(u => (UserRole?)u.Role)
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                if (role.HasValue && principal.FindFirstValue(ClaimTypes.Role) == role.Value.ToString())
                {
                    return;
                }
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

// 註冊應用程式服務層與密碼雜湊器
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IVenueService, VenueService>();
builder.Services.AddScoped<IShopService, ShopService>();
builder.Services.AddScoped<IPondService, PondService>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IVenueSettlementService, VenueSettlementService>();

var app = builder.Build();

// 啟動時自動套用 Migration 並寫入高科大測試種子資料（EF 設計時期略過）
if (!EF.IsDesignTime)
{
    await DbInitializer.SeedAsync(app.Services);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
// 權限不足沿用原請求的 403 狀態並渲染 Razor 頁面。
app.UseStatusCodePagesWithReExecute("/Account/AccessDenied");
app.Use(async (context, next) =>
{
    await next(context);
    if (context.Response.StatusCode != StatusCodes.Status403Forbidden
        && context.Features.Get<IStatusCodePagesFeature>() is { } feature)
    {
        feature.Enabled = false;
    }
});
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
