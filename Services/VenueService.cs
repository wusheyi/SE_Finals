using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public record ServiceResult(bool Success, string Message);

public interface IVenueService
{
    Task<HomeIndexViewModel> GetHomeDashboardAsync(int? currentUserId);
    Task<IReadOnlyList<VenueSlotCardViewModel>> GetFilteredSlotsAsync(
        Campus? campus,
        VenueCategory? category,
        SlotStatus? status,
        int? currentUserId);
    Task<ServiceResult> RegisterForSlotAsync(int userId, int slotId);
    Task<ServiceResult> CancelRegistrationAsync(int userId, int slotId);
}

public class VenueService(ApplicationDbContext context) : IVenueService
{
    public async Task<HomeIndexViewModel> GetHomeDashboardAsync(int? currentUserId)
    {
        var currentUser = currentUserId.HasValue
            ? await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == currentUserId.Value)
            : null;

        var totalVenues = await context.Venues.CountAsync(v => v.IsActive);
        var openSlotCount = await context.VenueSlots.CountAsync(s => s.Status == SlotStatus.RegistrationOpen);
        var activeCompCount = await context.VenueSlots.CountAsync(s => s.Status == SlotStatus.CompetitionActive);
        var myRegCount = currentUserId.HasValue
            ? await context.Registrations.CountAsync(r => r.UserId == currentUserId.Value)
            : 0;

        var featuredSlots = await QuerySlotsAsync(null, null, null, currentUserId, take: 6);

        return new HomeIndexViewModel
        {
            CurrentUser = currentUser,
            TotalVenues = totalVenues,
            OpenSlotCount = openSlotCount,
            ActiveCompetitionCount = activeCompCount,
            MyRegistrationCount = myRegCount,
            FeaturedSlots = featuredSlots
        };
    }

    public Task<IReadOnlyList<VenueSlotCardViewModel>> GetFilteredSlotsAsync(
        Campus? campus,
        VenueCategory? category,
        SlotStatus? status,
        int? currentUserId) =>
        QuerySlotsAsync(campus, category, status, currentUserId, take: null);

    public Task<ServiceResult> RegisterForSlotAsync(int userId, int slotId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return new ServiceResult(false, "找不到使用者帳號，請重新登入。");
        }

        if (user.Role == UserRole.Admin)
        {
            return new ServiceResult(false, "場地管理員無法登記搶位，請切換至學生帳號。");
        }

        if (user.SuspendedUntil.HasValue && user.SuspendedUntil.Value > DateTime.Now)
        {
            return new ServiceResult(false, $"您的帳號因違規暫停登記資格至 {user.SuspendedUntil.Value:yyyy/MM/dd HH:mm}。");
        }

        var slot = await context.VenueSlots
            .Include(s => s.Venue)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null || !slot.Venue.IsActive)
        {
            return new ServiceResult(false, "找不到指定的場地時段。");
        }

        if (slot.Status != SlotStatus.RegistrationOpen)
        {
            return new ServiceResult(false, $"「{slot.Venue.Name}」該時段目前為「{slot.Status.ToDisplayName()}」，無法登記。");
        }

        var alreadyRegistered = await context.Registrations
            .AnyAsync(r => r.VenueSlotId == slotId && r.UserId == userId);

        if (alreadyRegistered)
        {
            return new ServiceResult(false, $"您已登記過「{slot.Venue.Name}」此時段。");
        }

        var conflict = await VenueSchedule.Overlapping(context.VenueSlots, slot.StartTime, slot.EndTime)
            .Where(other => other.Id != slotId && other.Registrations.Any(r => r.UserId == userId
                && ((r.Result == RegistrationResult.Registered
                    && (other.Status == SlotStatus.RegistrationOpen || other.Status == SlotStatus.CompetitionActive))
                    || ((other.Status == SlotStatus.Settled || other.Status == SlotStatus.CheckedIn || other.Status == SlotStatus.NoShow)
                        && (r.Result == RegistrationResult.Winner || r.Result == RegistrationResult.Waitlisted)))))
            .OrderBy(other => other.StartTime)
            .Select(other => new { other.Venue!.Name, other.StartTime, other.EndTime })
            .FirstOrDefaultAsync();

        if (conflict is not null)
        {
            return new ServiceResult(false,
                $"時段衝突：您在「{conflict.Name}」（{conflict.StartTime:yyyy/MM/dd HH:mm}–{conflict.EndTime:HH:mm}）已有登記或中籤資格，與「{slot.Venue.Name}」（{slot.StartTime:yyyy/MM/dd HH:mm}–{slot.EndTime:HH:mm}）重疊。");
        }

        context.Registrations.Add(new Registration
        {
            VenueSlotId = slotId,
            UserId = userId,
            RegisteredAt = DateTime.UtcNow,
            Result = RegistrationResult.Registered
        });

        await context.SaveChangesAsync();
        return new ServiceResult(true, $"已成功登記「{slot.Venue.Name}」（{slot.StartTime:MM/dd HH:mm}–{slot.EndTime:HH:mm}），已取得撈金魚參賽資格！");
    });

    public Task<ServiceResult> CancelRegistrationAsync(int userId, int slotId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var registration = await context.Registrations
            .Include(r => r.VenueSlot)
            .ThenInclude(s => s!.Venue)
            .FirstOrDefaultAsync(r => r.VenueSlotId == slotId && r.UserId == userId);

        if (registration is null)
        {
            return new ServiceResult(false, "找不到該筆登記紀錄。");
        }

        if (registration.VenueSlot?.Status != SlotStatus.RegistrationOpen)
        {
            return new ServiceResult(false, "該時段已結束開放登記期，無法取消登記。");
        }

        var venueName = registration.VenueSlot.Venue?.Name ?? "該場地";
        context.Registrations.Remove(registration);
        await context.SaveChangesAsync();

        return new ServiceResult(true, $"已取消「{venueName}」的搶位登記。");
    });

    private async Task<IReadOnlyList<VenueSlotCardViewModel>> QuerySlotsAsync(
        Campus? campus,
        VenueCategory? category,
        SlotStatus? status,
        int? currentUserId,
        int? take)
    {
        var query = context.VenueSlots
            .AsNoTracking()
            .Include(s => s.Venue)
            .Include(s => s.WinnerUser)
            .Include(s => s.Registrations)
            .Where(s => s.Venue != null && s.Venue.IsActive);

        if (campus.HasValue)
        {
            query = query.Where(s => s.Venue!.Campus == campus.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(s => s.Venue!.Category == category.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(s => s.Status == status.Value);
        }

        query = query
            .OrderBy(s => s.Status)
            .ThenBy(s => s.StartTime);

        if (take.HasValue)
        {
            query = query.Take(take.Value);
        }

        var items = await query.Select(s => new VenueSlotCardViewModel
        {
            SlotId = s.Id,
            VenueId = s.VenueId,
            Campus = s.Venue!.Campus,
            Category = s.Venue.Category,
            VenueName = s.Venue.Name,
            Location = s.Venue.Location,
            Capacity = s.Venue.Capacity,
            Description = s.Venue.Description,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
            RegistrationDeadline = s.RegistrationDeadline,
            CompetitionStartTime = s.CompetitionStartTime,
            CompetitionEndTime = s.CompetitionEndTime,
            MaxAttemptsPerUser = s.MaxAttemptsPerUser,
            Status = s.Status,
            RegistrationCount = s.Registrations.Count,
            IsCurrentUserRegistered = currentUserId.HasValue && s.Registrations.Any(r => r.UserId == currentUserId.Value),
            CurrentUserBestScore = currentUserId.HasValue
                ? s.Registrations.Where(r => r.UserId == currentUserId.Value).Select(r => r.BestScore).FirstOrDefault()
                : 0,
            CurrentUserAttemptsUsed = currentUserId.HasValue
                ? s.Registrations.Where(r => r.UserId == currentUserId.Value).Select(r => r.AttemptsUsed).FirstOrDefault()
                : 0,
            CurrentUserResult = currentUserId.HasValue
                ? s.Registrations.Where(r => r.UserId == currentUserId.Value).Select(r => (RegistrationResult?)r.Result).FirstOrDefault()
                : null,
            CurrentUserWaitlistOrder = currentUserId.HasValue
                ? s.Registrations.Where(r => r.UserId == currentUserId.Value).Select(r => r.WaitlistOrder).FirstOrDefault()
                : null,
            WinnerDisplayName = s.WinnerUser != null ? s.WinnerUser.DisplayName : null
        }).ToListAsync();

        return items;
    }
}
