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
    public async Task<ServiceResult> SettleSlotAsync(int slotId)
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

        // 重置該場次登記結果
        foreach (var reg in slot.Registrations)
        {
            reg.Result = RegistrationResult.Registered;
            reg.WaitlistOrder = null;
        }

        var compensatedCount = 0;
        if (participants.Count == 0)
        {
            slot.WinnerUserId = null;
            slot.Status = SlotStatus.Settled;
            await context.SaveChangesAsync();
            return new ServiceResult(true, $"「{slot.Venue.Name}」已結算完成（無人完成競賽，本場次無正取者）。");
        }

        // 第 1 名：正取（Won）
        var winner = participants[0];
        winner.Result = RegistrationResult.Winner;
        winner.WaitlistOrder = null;
        slot.WinnerUserId = winner.UserId;

        // 第 2、3 名：候補（Waitlist 1, 2）
        var waitlistNames = new List<string>();
        for (var i = 1; i < Math.Min(3, participants.Count); i++)
        {
            participants[i].Result = RegistrationResult.Waitlisted;
            participants[i].WaitlistOrder = i;
            waitlistNames.Add($"{participants[i].User!.DisplayName}({participants[i].BestScore}分)");
        }

        // 第 4 名以後有參賽者：自動發放 100 信用幣陪跑補償
        for (var i = 3; i < participants.Count; i++)
        {
            var runnerUp = participants[i];
            runnerUp.Result = RegistrationResult.Compensated;
            runnerUp.WaitlistOrder = null;
            runnerUp.User!.CampusCoins += ConsolationCoins;
            compensatedCount++;
        }

        slot.Status = SlotStatus.Settled;
        await context.SaveChangesAsync();

        var summary = $"「{slot.Venue.Name}」結算完成！正取：{winner.User!.DisplayName}（{winner.BestScore} 分）";
        if (waitlistNames.Count > 0)
        {
            summary += $"；候補：{string.Join("、", waitlistNames)}";
        }
        if (compensatedCount > 0)
        {
            summary += $"；已自動發放 {compensatedCount} 位陪跑者各 +{ConsolationCoins} 信用幣。";
        }

        return new ServiceResult(true, summary);
    }

    /// <summary>
    /// 現場報到核銷（準時報到）：標記為 CheckedIn，獎勵正取學生 +150 信用幣與信用積分
    /// </summary>
    public async Task<ServiceResult> CheckInWinnerAsync(int slotId)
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
    }

    /// <summary>
    /// 放鳥未到（No-Show）：標記場次為 NoShow、扣除信用積分並停權，自動遞補下一順位候補者
    /// </summary>
    public async Task<ServiceResult> MarkWinnerNoShowAsync(int slotId)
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
        oldWinner.SuspendedUntil = DateTime.Now.AddDays(NoShowSuspensionDays);
        slot.Status = SlotStatus.NoShow;

        // 尋找下一位候補者自動遞補
        var remainingWaitlist = slot.Registrations
            .Where(r => r.Result == RegistrationResult.Waitlisted && r.User != null)
            .OrderBy(r => r.WaitlistOrder ?? int.MaxValue)
            .ThenByDescending(r => r.BestScore)
            .ToList();

        if (remainingWaitlist.Count > 0)
        {
            var promoted = remainingWaitlist[0];
            promoted.Result = RegistrationResult.Winner;
            promoted.WaitlistOrder = null;
            slot.WinnerUserId = promoted.UserId;

            // 重新整理剩餘候補順位
            for (var i = 1; i < remainingWaitlist.Count; i++)
            {
                remainingWaitlist[i].WaitlistOrder = i;
            }

            await context.SaveChangesAsync();

            return new ServiceResult(
                true,
                $"已標記 {oldWinner.DisplayName}（{oldWinner.StudentId}）放鳥未到（信用積分 -{NoShowPenaltyCredit}，現為 {oldWinner.CreditScore} 分、停權 {NoShowSuspensionDays} 天），場次狀態為「{slot.Status.ToDisplayName()}」，並自動遞補候補者 {promoted.User!.DisplayName}（{promoted.User.StudentId}）取得場地資格！");
        }

        slot.WinnerUserId = null;
        await context.SaveChangesAsync();

        return new ServiceResult(
            true,
            $"已標記 {oldWinner.DisplayName}（{oldWinner.StudentId}）放鳥未到（信用積分 -{NoShowPenaltyCredit}，現為 {oldWinner.CreditScore} 分、停權 {NoShowSuspensionDays} 天）；目前無候補名單可遞補，場次維持「{slot.Status.ToDisplayName()}」。");
    }

    /// <summary>
    /// 期末 Demo 專用控制台：一鍵切換場次狀態（開放登記 → 限時競賽 → 立即結算）
    /// </summary>
    public async Task<ServiceResult> DemoTransitionStatusAsync(int slotId, SlotStatus targetStatus)
    {
        if (targetStatus == SlotStatus.Settled)
        {
            return await SettleSlotAsync(slotId);
        }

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
    }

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

    public async Task<ServiceResult> CreateSlotAsync(CreateSlotViewModel model)
    {
        var venue = await context.Venues.FirstOrDefaultAsync(v => v.Id == model.VenueId && v.IsActive);
        if (venue is null)
        {
            return new ServiceResult(false, "找不到指定的場地，請重新選擇。");
        }

        var startTime = model.Date.Date.AddHours(model.StartHour);
        var endTime = startTime.AddHours(model.DurationHours);
        var now = DateTime.Now;

        var isCompetitionNow = model.InitialStatus == SlotStatus.CompetitionActive;
        var slot = new VenueSlot
        {
            VenueId = venue.Id,
            StartTime = startTime,
            EndTime = endTime,
            RegistrationDeadline = isCompetitionNow ? now.AddMinutes(-10) : startTime.AddDays(-1),
            CompetitionStartTime = isCompetitionNow ? now : startTime.AddDays(-1).AddHours(1),
            CompetitionEndTime = isCompetitionNow ? now.AddHours(3) : startTime.AddDays(-1).AddHours(3),
            MaxAttemptsPerUser = Math.Clamp(model.MaxAttemptsPerUser, 1, 3),
            Status = isCompetitionNow ? SlotStatus.CompetitionActive : SlotStatus.RegistrationOpen
        };

        context.VenueSlots.Add(slot);
        await context.SaveChangesAsync();

        return new ServiceResult(
            true,
            $"已為「{venue.Name}」新增開放時段（{startTime:yyyy/MM/dd HH:mm}–{endTime:HH:mm}，狀態：{slot.Status.ToDisplayName()}）。");
    }
}
