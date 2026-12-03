using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;

namespace WebApp.Services;

public interface IAuthService
{
    bool DemoQuickSwitchEnabled { get; }
    Task<User?> AuthenticateAsync(string studentId, string password);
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
