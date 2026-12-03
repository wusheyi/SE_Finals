using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public interface IAuthService
{
    bool DemoQuickSwitchEnabled { get; }
    Task<User?> AuthenticateAsync(string studentId, string password);
    Task<(bool Success, string Message, User? User)> RegisterAsync(RegisterViewModel model);
    Task<User?> GetByIdAsync(int userId);
    Task<IReadOnlyList<User>> GetDemoUsersAsync();
    ClaimsPrincipal CreateClaimsPrincipal(User user);
}

public class AuthService(
    ApplicationDbContext context,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    IWebHostEnvironment environment) : IAuthService
{
    internal const string AuthenticationVersionClaim = "AuthVersion";
    internal const string AuthenticationVersion = "2";

    public bool DemoQuickSwitchEnabled => environment.IsDevelopment()
        && configuration.GetValue<bool>("AuthOptions:EnableDemoQuickSwitch");

    public async Task<User?> AuthenticateAsync(string studentId, string password)
    {
        var normalizedId = studentId.Trim().ToUpperInvariant();
        var user = await context.Users.FirstOrDefaultAsync(u => u.StudentId == normalizedId);
        if (user is null)
        {
            return null;
        }

        if (!environment.IsDevelopment() && DemoAccounts.UsesDefaultPassword(user.StudentId, password))
        {
            return null;
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public async Task<(bool Success, string Message, User? User)> RegisterAsync(RegisterViewModel model)
    {
        if (model.Role is not (UserRole.Student or UserRole.Club))
        {
            return (false, "只能註冊學生或社團帳號。", null);
        }

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true))
        {
            return (false, errors[0].ErrorMessage ?? "請確認註冊資料。", null);
        }

        const string duplicateMessage = "此學號／帳號已被註冊";
        var normalizedId = model.StudentId.Trim().ToUpperInvariant();
        if (await context.Users.AnyAsync(u => u.StudentId == normalizedId))
        {
            return (false, duplicateMessage, null);
        }

        // 保留種子帳號識別碼，避免日後補種或測試切換誤用一般帳號。
        if (normalizedId == DemoAccounts.AdminId || DemoAccounts.ParticipantIds.Contains(normalizedId))
        {
            return (false, "此學號／帳號為系統保留，請使用其他帳號。", null);
        }

        var user = new User
        {
            StudentId = normalizedId,
            DisplayName = model.DisplayName,
            Role = model.Role,
            CampusCoins = 0,
            CreditScore = 100,
            SuspendedUntil = null,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
        context.Users.Add(user);

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 } sqlError
            && sqlError.Message.Contains("IX_Users_StudentId", StringComparison.OrdinalIgnoreCase))
        {
            context.Entry(user).State = EntityState.Detached;
            return (false, duplicateMessage, null);
        }

        return (true, $"{user.DisplayName}，您的帳號已建立。", user);
    }

    public Task<User?> GetByIdAsync(int userId) =>
        context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

    public async Task<IReadOnlyList<User>> GetDemoUsersAsync()
    {
        if (!environment.IsDevelopment()) return [];

        return await context.Users
            .AsNoTracking()
            .Where(u => u.StudentId == DemoAccounts.AdminId || DemoAccounts.ParticipantIds.Contains(u.StudentId))
            .OrderBy(u => u.Role)
            .ThenBy(u => u.StudentId)
            .ToListAsync();
    }

    public ClaimsPrincipal CreateClaimsPrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(AuthenticationVersionClaim, AuthenticationVersion),
            new("StudentId", user.StudentId)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
