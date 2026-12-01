using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;

namespace WebApp.Services;

public interface IAuthService
{
    Task<User?> AuthenticateAsync(string studentId, string password);
    Task<User?> GetByIdAsync(int userId);
    Task<User?> GetByStudentIdAsync(string studentId);
    Task<IReadOnlyList<User>> GetDemoUsersAsync();
    ClaimsPrincipal CreateClaimsPrincipal(User user);
}

public class AuthService(ApplicationDbContext context, IPasswordHasher<User> passwordHasher) : IAuthService
{
    public async Task<User?> AuthenticateAsync(string studentId, string password)
    {
        var normalizedId = studentId.Trim().ToUpperInvariant();
        var user = await context.Users.FirstOrDefaultAsync(u => u.StudentId == normalizedId);
        if (user is null)
        {
            return null;
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public Task<User?> GetByIdAsync(int userId) =>
        context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

    public Task<User?> GetByStudentIdAsync(string studentId)
    {
        var normalizedId = studentId.Trim().ToUpperInvariant();
        return context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.StudentId == normalizedId);
    }

    public async Task<IReadOnlyList<User>> GetDemoUsersAsync() =>
        await context.Users
            .AsNoTracking()
            .OrderBy(u => u.Role)
            .ThenBy(u => u.StudentId)
            .ToListAsync();

    public ClaimsPrincipal CreateClaimsPrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("StudentId", user.StudentId)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
