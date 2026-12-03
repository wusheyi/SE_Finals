using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public interface IVenueSettlementService
{
    Task<ServiceResult> SettleSlotAsync(int slotId);
    Task<ServiceResult> CheckInWinnerAsync(int slotId);
    Task<ServiceResult> MarkWinnerNoShowAsync(int slotId);
    Task<ServiceResult> DemoTransitionStatusAsync(int slotId, SlotStatus targetStatus);
    Task<AdminDashboardViewModel> GetAdminDashboardAsync();
    Task<ServiceResult> CreateVenueAsync(CreateVenueViewModel model);
    Task<ServiceResult> CreateSlotAsync(CreateSlotViewModel model);
    Task<ServiceResult> UnsuspendStudentAsync(int userId);
    Task<ServiceResult> SuspendStudentAsync(int userId, int days = 7);
}

public class VenueSettlementService(ApplicationDbContext context) : IVenueSettlementService
{
    public const int ConsolationCoins = 100;
    public const int CheckInRewardCoins = 150;
    public const int CheckInRewardCredit = 5;
    public const int NoShowPenaltyCredit = 20;
    public const int NoShowSuspensionDays = 7;

    /// <summary>
    /// 場次自動結算：第 1 名正取（Won）、第 2–3 名候補（Waitlist），其餘有參賽者發放 100 信用幣陪跑補償
    /// </summary>
    public Task<ServiceResult> SettleSlotAsync(int slotId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var slot = await context.VenueSlots
            .Include(s => s.Venue)
            .Include(s => s.Registrations)
            .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地時段。");
        }

        if (slot.Status != SlotStatus.CompetitionActive)
        {
            return new ServiceResult(false, $"「{slot.Venue.Name}」目前狀態為「{slot.Status.ToDisplayName()}」，僅限「限時競賽期」可執行結算。");
        }

        // 依最高分由高到低排序有實際參賽紀錄的學生
        var participants = slot.Registrations
            .Where(r => r.AttemptsUsed > 0 && r.User != null)
            .OrderByDescending(r => r.BestScore)
            .ThenBy(r => r.RegisteredAt)
            .ToList();

        var bookedUsers = await GetOverlappingWinnerIdsAsync(slot);
        var awardees = participants.Where(r => !bookedUsers.Contains(r.UserId)).Take(3).ToList();
        var winner = awardees.FirstOrDefault();
        if (winner is not null && await FindVenueBookingConflictAsync(slot) is { } conflict)
        {
            return new ServiceResult(false,
                $"排程衝突：「{slot.Venue.Name}」在 {FormatTimeRange(conflict.StartTime, conflict.EndTime)} 已有正取者，無法結算重疊時段。");
        }

        // 重置該場次登記結果
        foreach (var reg in slot.Registrations)
        {
            reg.Result = RegistrationResult.Registered;
            reg.WaitlistOrder = null;
        }

        if (winner is not null) winner.Result = RegistrationResult.Winner;
        slot.WinnerUserId = winner?.UserId;

        // 第 2、3 名：候補（Waitlist 1, 2）
        var waitlistNames = new List<string>();
        for (var i = 1; i < awardees.Count; i++)
        {
            var waitlisted = awardees[i];
            waitlisted.Result = RegistrationResult.Waitlisted;
            waitlisted.WaitlistOrder = i;
            waitlistNames.Add($"{waitlisted.User!.DisplayName}（{waitlisted.BestScore} 分）");
        }

        var compensated = participants.Except(awardees).ToList();
        foreach (var registration in compensated)
        {
            Compensate(registration);
        }

        slot.Status = SlotStatus.Settled;
        await context.SaveChangesAsync();

        var summary = winner is not null
            ? $"「{slot.Venue.Name}」結算完成，正取為 {winner.User!.DisplayName}（{winner.BestScore} 分）。"
            : $"「{slot.Venue.Name}」已結算完成，本場次無正取者。";
        if (waitlistNames.Count > 0)
        {
            summary += $"候補為 {string.Join("、", waitlistNames)}。";
        }
        if (compensated.Count > 0)
        {
            summary += $"已發放 {compensated.Count} 位陪跑者各 {ConsolationCoins} 信用幣。";
        }

        return new ServiceResult(true, summary);
    });

    /// <summary>
    /// 現場報到核銷（準時報到）：標記為 CheckedIn，獎勵正取學生 +150 信用幣與信用積分
    /// </summary>
    public Task<ServiceResult> CheckInWinnerAsync(int slotId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var slot = await context.VenueSlots
            .Include(s => s.Venue)
            .Include(s => s.WinnerUser)
            .Include(s => s.Registrations)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地時段。");
        }

        if (slot.Status != SlotStatus.Settled && slot.Status != SlotStatus.NoShow)
        {
            return new ServiceResult(false, $"目前狀態為「{slot.Status.ToDisplayName()}」，無法執行報到核銷。");
        }

        if (!slot.WinnerUserId.HasValue || slot.WinnerUser is null)
        {
            return new ServiceResult(false, "本場次目前沒有待報到的正取借用人。");
        }

        var winnerReg = slot.Registrations.FirstOrDefault(r => r.UserId == slot.WinnerUserId.Value);
        if (winnerReg is not null)
        {
            winnerReg.IsCheckedIn = true;
            winnerReg.CheckedInAt = DateTime.UtcNow;
            winnerReg.Result = RegistrationResult.Winner;
        }

        slot.WinnerUser.CampusCoins += CheckInRewardCoins;
        slot.WinnerUser.CreditScore = Math.Min(120, slot.WinnerUser.CreditScore + CheckInRewardCredit);
        slot.Status = SlotStatus.CheckedIn;

        await context.SaveChangesAsync();

        return new ServiceResult(
            true,
            $"核銷完成！「{slot.Venue.Name}」借用人 {slot.WinnerUser.DisplayName}（{slot.WinnerUser.StudentId}）準時報到，獎勵 +{CheckInRewardCoins} 信用幣、+{CheckInRewardCredit} 信用積分（現有 {slot.WinnerUser.CampusCoins} 信用幣、信用分 {slot.WinnerUser.CreditScore} 分）。");
    });

    /// <summary>
    /// 放鳥未到（No-Show）：標記場次為 NoShow、扣除信用積分並停權，自動遞補下一順位候補者
    /// </summary>
    public Task<ServiceResult> MarkWinnerNoShowAsync(int slotId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var slot = await context.VenueSlots
            .Include(s => s.Venue)
            .Include(s => s.WinnerUser)
            .Include(s => s.Registrations)
            .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地時段。");
        }

        if (slot.Status != SlotStatus.Settled && slot.Status != SlotStatus.NoShow)
        {
            return new ServiceResult(false, $"目前狀態為「{slot.Status.ToDisplayName()}」，無法執行放鳥處分。");
        }

        if (!slot.WinnerUserId.HasValue || slot.WinnerUser is null)
        {
            return new ServiceResult(false, "本場次目前沒有正取借用人可標記放鳥。");
        }

        var venueConflict = await FindVenueBookingConflictAsync(slot);
        var bookedUsers = await GetOverlappingWinnerIdsAsync(slot);
        var oldWinner = slot.WinnerUser;
        var oldWinnerReg = slot.Registrations.FirstOrDefault(r => r.UserId == oldWinner.Id);
        if (oldWinnerReg is not null)
        {
            oldWinnerReg.Result = RegistrationResult.NoShow;
            oldWinnerReg.IsCheckedIn = false;
            oldWinnerReg.WaitlistOrder = null;
        }

        // 懲罰放鳥學生：扣信用分並暫停登記資格 7 天
        oldWinner.CreditScore = Math.Max(0, oldWinner.CreditScore - NoShowPenaltyCredit);
        var suspensionEnd = DateTime.Now.AddDays(NoShowSuspensionDays);
        if (oldWinner.SuspendedUntil is not { } until || until < suspensionEnd)
        {
            oldWinner.SuspendedUntil = suspensionEnd;
        }
        slot.Status = SlotStatus.NoShow;

        // 尋找下一位候補者自動遞補
        var remainingWaitlist = slot.Registrations
            .Where(r => r.Result == RegistrationResult.Waitlisted && r.User != null)
            .OrderBy(r => r.WaitlistOrder ?? int.MaxValue)
            .ThenByDescending(r => r.BestScore)
            .ToList();

        var eligible = remainingWaitlist.Where(r => venueConflict is null && !bookedUsers.Contains(r.UserId)).ToList();
        var compensated = remainingWaitlist.Except(eligible).ToList();
        foreach (var registration in compensated)
        {
            Compensate(registration);
        }

        var promoted = eligible.FirstOrDefault();
        slot.WinnerUserId = promoted?.UserId;
        if (promoted is not null)
        {
            promoted.Result = RegistrationResult.Winner;
            promoted.WaitlistOrder = null;

            // 重新整理剩餘候補順位
            for (var i = 1; i < eligible.Count; i++)
            {
                eligible[i].WaitlistOrder = i;
            }
        }

        await context.SaveChangesAsync();
        var summary = $"已標記 {oldWinner.DisplayName}（{oldWinner.StudentId}）放鳥未到，信用分為 {oldWinner.CreditScore}，停權至 {oldWinner.SuspendedUntil:yyyy/MM/dd HH:mm}。";
        if (venueConflict is not null)
            summary += $"同場地在 {FormatTimeRange(venueConflict.StartTime, venueConflict.EndTime)} 已有正取者，本場次無法遞補。";
        else if (promoted is not null)
            summary += $"已由 {promoted.User!.DisplayName}（{promoted.User.StudentId}）遞補取得場地資格。";
        else
            summary += "目前沒有符合資格的候補者。";

        if (compensated.Count > 0)
            summary += $"已發放 {compensated.Count} 位候補者各 {ConsolationCoins} 信用幣。";
        return new ServiceResult(true, summary);
    });

    /// <summary>
    /// 期末 Demo 專用控制台：一鍵切換場次狀態（開放登記 → 限時競賽 → 立即結算）
    /// </summary>
    public Task<ServiceResult> DemoTransitionStatusAsync(int slotId, SlotStatus targetStatus) => targetStatus == SlotStatus.Settled
        ? SettleSlotAsync(slotId) : VenueSchedule.WriteAsync(context, async () =>
    {
        var slot = await context.VenueSlots
            .Include(s => s.Venue)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地時段。");
        }

        var now = DateTime.Now;
        if (targetStatus == SlotStatus.CompetitionActive)
        {
            if (slot.Status != SlotStatus.RegistrationOpen)
            {
                return new ServiceResult(false, $"「{slot.Venue.Name}」目前為「{slot.Status.ToDisplayName()}」，僅「開放登記期」可直接切換進入限時競賽。");
            }

            slot.Status = SlotStatus.CompetitionActive;
            slot.RegistrationDeadline = now.AddMinutes(-5);
            slot.CompetitionStartTime = now;
            slot.CompetitionEndTime = now.AddHours(3);
            await context.SaveChangesAsync();

            return new ServiceResult(true, $"[Demo 控制台] 「{slot.Venue.Name}」已立即切換為「限時競賽期」，已登記學生現在即可進入《金魚すくい》！");
        }

        if (targetStatus == SlotStatus.RegistrationOpen)
        {
            if (slot.Status != SlotStatus.CompetitionActive)
            {
                return new ServiceResult(false, "僅限尚未結算的「限時競賽期」可切回「開放登記期」。");
            }

            slot.Status = SlotStatus.RegistrationOpen;
            slot.RegistrationDeadline = now.AddHours(12);
            await context.SaveChangesAsync();

            return new ServiceResult(true, $"[Demo 控制台] 「{slot.Venue.Name}」已切回「開放登記期」。");
        }

        return new ServiceResult(false, "不支援的 Demo 狀態切換操作。");
    });

    public async Task<AdminDashboardViewModel> GetAdminDashboardAsync()
    {
        var venues = await context.Venues
            .AsNoTracking()
            .OrderBy(v => v.Campus)
            .ThenBy(v => v.Name)
            .ToListAsync();

        var rawSlots = await context.VenueSlots
            .AsNoTracking()
            .Include(s => s.Venue)
            .Include(s => s.WinnerUser)
            .Include(s => s.Registrations)
            .ThenInclude(r => r.User)
            .OrderBy(s => s.Status)
            .ThenBy(s => s.StartTime)
            .ToListAsync();

        var slotRows = rawSlots
            .Where(s => s.Venue != null)
            .Select(s =>
            {
                var winnerReg = s.WinnerUserId.HasValue
                    ? s.Registrations.FirstOrDefault(r => r.UserId == s.WinnerUserId.Value)
                    : null;
                var waitlist = s.Registrations
                    .Where(r => r.Result == RegistrationResult.Waitlisted && r.User != null)
                    .OrderBy(r => r.WaitlistOrder ?? int.MaxValue)
                    .ToList();

                return new AdminSlotRowViewModel
                {
                    SlotId = s.Id,
                    Campus = s.Venue!.Campus,
                    Category = s.Venue.Category,
                    VenueName = s.Venue.Name,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Status = s.Status,
                    RegistrationCount = s.Registrations.Count,
                    ParticipantCount = s.Registrations.Count(r => r.AttemptsUsed > 0),
                    WinnerUserId = s.WinnerUserId,
                    WinnerDisplayName = s.WinnerUser?.DisplayName,
                    WinnerStudentId = s.WinnerUser?.StudentId,
                    WinnerBestScore = winnerReg?.BestScore ?? 0,
                    WaitlistCount = waitlist.Count,
                    NextWaitlistDisplayName = waitlist.FirstOrDefault()?.User?.DisplayName,
                    CompensatedCount = s.Registrations.Count(r => r.Result == RegistrationResult.Compensated)
                };
            })
            .ToList();

        var students = await context.Users
            .AsNoTracking()
            .Where(u => u.Role != UserRole.Admin)
            .OrderBy(u => u.StudentId)
            .ToListAsync();

        var now = DateTime.Now;
        return new AdminDashboardViewModel
        {
            TotalVenues = venues.Count,
            TotalSlots = slotRows.Count,
            OpenSlotsCount = slotRows.Count(s => s.Status == SlotStatus.RegistrationOpen),
            CompetitionSlotsCount = slotRows.Count(s => s.Status == SlotStatus.CompetitionActive),
            SettledOrCheckedInCount = slotRows.Count(s => s.Status is SlotStatus.Settled or SlotStatus.CheckedIn or SlotStatus.NoShow),
            SuspendedStudentCount = students.Count(u => u.SuspendedUntil.HasValue && u.SuspendedUntil.Value > now),
            Venues = venues,
            Slots = slotRows,
            Students = students,
            NewSlot = new CreateSlotViewModel
            {
                VenueId = venues.FirstOrDefault()?.Id ?? 0,
                Date = DateTime.Today.AddDays(2)
            }
        };
    }

    public async Task<ServiceResult> CreateVenueAsync(CreateVenueViewModel model)
    {
        var venue = new Venue
        {
            Campus = model.Campus,
            Category = model.Category,
            Name = model.Name.Trim(),
            Location = model.Location.Trim(),
            Capacity = model.Capacity,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            IsActive = true
        };

        context.Venues.Add(venue);
        await context.SaveChangesAsync();

        return new ServiceResult(true, $"已成功新增高科大場地：「{venue.Name}」（{venue.Campus.ToDisplayName()}）。");
    }

    public Task<ServiceResult> CreateSlotAsync(CreateSlotViewModel model) => VenueSchedule.WriteAsync(context, async () =>
    {
        if (model.Date.Date == DateTime.MinValue.Date
            || model.StartTimeOfDay is not { } start || model.EndTimeOfDay is not { } end
            || start.Ticks % TimeSpan.FromMinutes(30).Ticks != 0
            || end.Ticks % TimeSpan.FromMinutes(30).Ticks != 0)
        {
            return new ServiceResult(false, "請選擇借用日期，並將開始及結束時間設定為整點或半點。");
        }

        var startTime = model.Date.Date.Add(start.ToTimeSpan());
        var endTime = model.Date.Date.Add(end.ToTimeSpan());
        var durationMinutes = (int)(endTime - startTime).TotalMinutes;
        if (durationMinutes is < 30 or > 360 || end > new TimeOnly(23, 0))
        {
            return new ServiceResult(false, "借用時段須在同一天內，長度為 30 分鐘至 6 小時，且最晚於 23:00 結束。");
        }

        if (model.SliceMinutes is not (0 or 30 or 60)
            || (model.SliceMinutes > 0 && durationMinutes % model.SliceMinutes != 0))
        {
            return new ServiceResult(false, "所選區間須能完整切分為每格 30 或 60 分鐘，請調整時間或建立單一時段。");
        }

        if (model.InitialStatus is not (SlotStatus.RegistrationOpen or SlotStatus.CompetitionActive))
        {
            return new ServiceResult(false, "請選擇開放登記期或限時競賽期作為初始狀態。");
        }

        var venue = await context.Venues.FirstOrDefaultAsync(v => v.Id == model.VenueId && v.IsActive);
        if (venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地，請重新選擇。");
        }

        var conflicts = await VenueSchedule.Overlapping(context.VenueSlots, startTime, endTime)
            .Where(s => s.VenueId == venue.Id)
            .OrderBy(s => s.StartTime)
            .Select(s => new { s.StartTime, s.EndTime })
            .ToListAsync();
        if (conflicts.Count > 0)
        {
            var times = string.Join("、", conflicts.Select(s => FormatTimeRange(s.StartTime, s.EndTime)));
            return new ServiceResult(false,
                $"排程衝突：「{venue.Name}」已有時段 {times}，無法建立重疊的 {FormatTimeRange(startTime, endTime)}。");
        }

        var now = DateTime.Now;
        var isCompetitionNow = model.InitialStatus == SlotStatus.CompetitionActive;
        var slotMinutes = model.SliceMinutes == 0 ? durationMinutes : model.SliceMinutes;
        for (var slotStart = startTime; slotStart < endTime; slotStart = slotStart.AddMinutes(slotMinutes))
        {
            context.VenueSlots.Add(new VenueSlot
            {
                VenueId = venue.Id,
                StartTime = slotStart,
                EndTime = slotStart.AddMinutes(slotMinutes),
                RegistrationDeadline = isCompetitionNow ? now.AddMinutes(-10) : slotStart.AddDays(-1),
                CompetitionStartTime = isCompetitionNow ? now : slotStart.AddDays(-1).AddHours(1),
                CompetitionEndTime = isCompetitionNow ? now.AddHours(3) : slotStart.AddDays(-1).AddHours(3),
                MaxAttemptsPerUser = Math.Clamp(model.MaxAttemptsPerUser, 1, 3),
                Status = model.InitialStatus
            });
        }

        await context.SaveChangesAsync();
        return new ServiceResult(true,
            $"已為「{venue.Name}」新增 {durationMinutes / slotMinutes} 個開放時段（{FormatTimeRange(startTime, endTime)}，{model.InitialStatus.ToDisplayName()}）。");
    });

    public Task<ServiceResult> UnsuspendStudentAsync(int userId) => VenueSchedule.WriteAsync(context, async () =>
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Role != UserRole.Admin);
        if (user is null)
        {
            return new ServiceResult(false, "找不到可管理的學生或社團帳號。");
        }

        if (user.SuspendedUntil is not { } until || until <= DateTime.Now)
        {
            return new ServiceResult(false, "該帳號目前未處於停權狀態。");
        }

        user.SuspendedUntil = null;
        await context.SaveChangesAsync();
        return new ServiceResult(true, $"已解除 {user.DisplayName}（{user.StudentId}）的停權，登記與參賽資格已即時恢復。");
    });

    public Task<ServiceResult> SuspendStudentAsync(int userId, int days = 7) => VenueSchedule.WriteAsync(context, async () =>
    {
        if (days is < 1 or > 30)
        {
            return new ServiceResult(false, "停權天數須介於 1 至 30 天。");
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Role != UserRole.Admin);
        if (user is null)
        {
            return new ServiceResult(false, "找不到可管理的學生或社團帳號。");
        }

        user.SuspendedUntil = DateTime.Now.AddDays(days);
        await context.SaveChangesAsync();
        return new ServiceResult(true, $"已停權 {user.DisplayName}（{user.StudentId}）{days} 天，至 {user.SuspendedUntil:yyyy/MM/dd HH:mm} 恢復登記與參賽資格。");
    });

    private Task<VenueSlot?> FindVenueBookingConflictAsync(VenueSlot slot) =>
        VenueSchedule.Overlapping(context.VenueSlots.AsNoTracking(), slot.StartTime, slot.EndTime)
            .Where(other => other.Id != slot.Id && other.VenueId == slot.VenueId && other.WinnerUserId.HasValue)
            .OrderBy(other => other.StartTime)
            .FirstOrDefaultAsync();

    private async Task<HashSet<int>> GetOverlappingWinnerIdsAsync(VenueSlot slot)
    {
        var overlaps = VenueSchedule.Overlapping(context.VenueSlots, slot.StartTime, slot.EndTime)
            .Where(other => other.Id != slot.Id);
        var winnerIds = await overlaps.Where(other => other.WinnerUserId.HasValue)
            .Select(other => other.WinnerUserId!.Value)
            .Union(overlaps.SelectMany(other => other.Registrations
                .Where(r => r.Result == RegistrationResult.Winner).Select(r => r.UserId)))
            .ToListAsync();

        return winnerIds.ToHashSet();
    }

    private static void Compensate(Registration registration)
    {
        registration.Result = RegistrationResult.Compensated;
        registration.WaitlistOrder = null;
        registration.User!.CampusCoins += ConsolationCoins;
    }

    private static string FormatTimeRange(DateTime start, DateTime end) =>
        start.Date == end.Date ? $"{start:yyyy/MM/dd HH:mm}–{end:HH:mm}" : $"{start:yyyy/MM/dd HH:mm}–{end:yyyy/MM/dd HH:mm}";
}
