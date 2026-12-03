using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public interface IGameService
{
    Task<GamePlayViewModel?> GetPlayViewModelAsync(int userId, int slotId);
    Task<LeaderboardPageViewModel?> GetLeaderboardPageAsync(int slotId, int? currentUserId);
    Task<IReadOnlyList<LeaderboardEntryViewModel>> GetLeaderboardAsync(int slotId, int? currentUserId);
    Task<StartSessionResponse> StartSessionAsync(int userId, int slotId);
    Task<SubmitResultResponse> SubmitResultAsync(int userId, SubmitResultRequest request);
}

public class GameService(ApplicationDbContext context, IShopService shopService, IPondService pondService) : IGameService
{
    public async Task<GamePlayViewModel?> GetPlayViewModelAsync(int userId, int slotId)
    {
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return null;
        }

        var slot = await context.VenueSlots
            .AsNoTracking()
            .Include(s => s.Venue)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return null;
        }

        var registration = await context.Registrations
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.VenueSlotId == slotId && r.UserId == userId);

        var stats = await shopService.GetPlayerStatsAsync(userId);
        var leaderboard = await GetLeaderboardAsync(slotId, userId);

        var (canStart, disabledReason) = EvaluateStartEligibility(user, slot, registration);

        return new GamePlayViewModel
        {
            CurrentUser = user,
            Slot = slot,
            Registration = registration,
            PlayerStats = stats,
            CanStartGame = canStart,
            DisabledReason = disabledReason,
            Leaderboard = leaderboard
        };
    }

    public async Task<LeaderboardPageViewModel?> GetLeaderboardPageAsync(int slotId, int? currentUserId)
    {
        var slot = await context.VenueSlots
            .AsNoTracking()
            .Include(s => s.Venue)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return null;
        }

        var currentUser = currentUserId.HasValue
            ? await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == currentUserId.Value)
            : null;

        var entries = await GetLeaderboardAsync(slotId, currentUserId);
        var isRegistered = currentUserId.HasValue && entries.Any(e => e.UserId == currentUserId.Value);

        return new LeaderboardPageViewModel
        {
            CurrentUser = currentUser,
            Slot = slot,
            IsCurrentUserRegistered = isRegistered,
            Entries = entries
        };
    }

    public async Task<IReadOnlyList<LeaderboardEntryViewModel>> GetLeaderboardAsync(int slotId, int? currentUserId)
    {
        var slotStatus = await context.VenueSlots
            .AsNoTracking()
            .Where(s => s.Id == slotId)
            .Select(s => s.Status)
            .FirstOrDefaultAsync();

        var regs = await context.Registrations
            .AsNoTracking()
            .Include(r => r.User)
            .Where(r => r.VenueSlotId == slotId && r.User != null)
            .OrderByDescending(r => r.BestScore)
            .ThenBy(r => r.AttemptsUsed == 0 ? 1 : 0)
            .ThenBy(r => r.RegisteredAt)
            .ToListAsync();

        var isSettledOrLater = slotStatus is SlotStatus.Settled or SlotStatus.CheckedIn or SlotStatus.NoShow;
        var result = new List<LeaderboardEntryViewModel>(regs.Count);
        for (var i = 0; i < regs.Count; i++)
        {
            var r = regs[i];
            var rank = i + 1;
            string outcome;
            if (isSettledOrLater)
            {
                outcome = r.IsCheckedIn
                    ? "已準時報到核銷（+150 信用幣）"
                    : r.Result.ToDisplayName(r.WaitlistOrder);
            }
            else
            {
                outcome = r.AttemptsUsed == 0
                    ? "尚未完成競賽"
                    : rank switch
                    {
                        1 => "暫列正取（第 1 名）",
                        2 => "暫列候補第 1 順位",
                        3 => "暫列候補第 2 順位",
                        _ => "預計發放信用幣陪跑補償"
                    };
            }

            result.Add(new LeaderboardEntryViewModel
            {
                Rank = rank,
                UserId = r.UserId,
                StudentId = r.User!.StudentId,
                DisplayName = r.User.DisplayName,
                BestScore = r.BestScore,
                AttemptsUsed = r.AttemptsUsed,
                IsCurrentUser = currentUserId.HasValue && r.UserId == currentUserId.Value,
                Result = r.Result,
                WaitlistOrder = r.WaitlistOrder,
                IsCheckedIn = r.IsCheckedIn,
                ProjectedOutcome = outcome
            });
        }

        return result;
    }

    public async Task<StartSessionResponse> StartSessionAsync(int userId, int slotId)
    {
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return new StartSessionResponse { Success = false, Message = "找不到使用者帳號，請重新登入。" };
        }

        var slot = await context.VenueSlots
            .AsNoTracking()
            .Include(s => s.Venue)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null || slot.Venue is null)
        {
            return new StartSessionResponse { Success = false, Message = "找不到指定的場地時段。" };
        }

        var registration = await context.Registrations
            .FirstOrDefaultAsync(r => r.VenueSlotId == slotId && r.UserId == userId);

        var (canStart, reason) = EvaluateStartEligibility(user, slot, registration);
        if (!canStart || registration is null)
        {
            return new StartSessionResponse { Success = false, Message = reason ?? "目前無法開局。" };
        }

        var stats = await shopService.GetPlayerStatsAsync(userId);
        var session = new GameSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            VenueSlotId = slotId,
            StartedAt = DateTime.UtcNow,
            PaperLevelSnapshot = stats.PaperLevel,
            NetFrameLevelSnapshot = stats.NetFrameLevel,
            LuckyCatLevelSnapshot = stats.LuckyCatLevel,
            IsCompleted = false,
            IsSuspicious = false
        };

        registration.AttemptsUsed += 1;
        context.GameSessions.Add(session);
        await context.SaveChangesAsync();

        return new StartSessionResponse
        {
            Success = true,
            SessionId = session.Id,
            DurationSeconds = GameRules.RoundDurationSeconds,
            PerkIntervalSeconds = GameRules.PerkIntervalSeconds,
            AttemptsUsed = registration.AttemptsUsed,
            MaxAttempts = slot.MaxAttemptsPerUser,
            Stats = stats
        };
    }

    public async Task<SubmitResultResponse> SubmitResultAsync(int userId, SubmitResultRequest request)
    {
        var session = await context.GameSessions
            .Include(g => g.VenueSlot)
            .FirstOrDefaultAsync(g => g.Id == request.SessionId && g.UserId == userId);

        if (session is null)
        {
            return new SubmitResultResponse
            {
                Success = false,
                IsSuspicious = true,
                Message = "無效的遊戲工作階段（SessionId 不存在或不屬於當前帳號）。"
            };
        }

        if (session.IsCompleted)
        {
            return new SubmitResultResponse
            {
                Success = false,
                IsSuspicious = true,
                Message = "該局遊戲已結算完成，禁止重複提交分數封包。"
            };
        }

        if (session.VenueSlot?.Status != SlotStatus.CompetitionActive)
        {
            return new SubmitResultResponse
            {
                Success = false,
                Message = "該場地時段已結束限時競賽期，無法再提交成績。"
            };
        }

        var now = DateTime.UtcNow;
        var serverElapsed = (now - session.StartedAt).TotalSeconds;
        var caught = request.CaughtFish ?? new CaughtFishBreakdown();
        var perks = request.SelectedPerks ?? [];

        session.EndedAt = now;
        session.ReportedScore = request.ReportedScore;
        session.CaughtFishJson = JsonSerializer.Serialize(caught);
        session.SelectedPerksJson = JsonSerializer.Serialize(perks);
        session.IsCompleted = true;

        var antiCheatError = ValidateAntiCheat(session, request, serverElapsed, caught, perks, out var verifiedScore);
        if (antiCheatError is not null)
        {
            session.IsSuspicious = true;
            session.VerifiedScore = 0;
            await context.SaveChangesAsync();

            var latestLeaderboard = await GetLeaderboardAsync(session.VenueSlotId, userId);
            return new SubmitResultResponse
            {
                Success = false,
                IsSuspicious = true,
                Message = $"防作弊驗證失敗：{antiCheatError}",
                VerifiedScore = 0,
                Leaderboard = latestLeaderboard
            };
        }

        session.IsSuspicious = false;
        session.VerifiedScore = verifiedScore;

        var registration = await context.Registrations
            .FirstAsync(r => r.VenueSlotId == session.VenueSlotId && r.UserId == userId);

        var isNewRecord = verifiedScore > registration.BestScore;
        if (isNewRecord)
        {
            registration.BestScore = verifiedScore;
        }

        // 依本局驗證分數累積養魚積分並頒發一隻魚進入帳號個人魚池
        var (pondPointsEarned, totalPondPoints, awardedFish) =
            await pondService.AwardRoundResultAsync(userId, session.Id, verifiedScore);

        await context.SaveChangesAsync();

        var leaderboard = await GetLeaderboardAsync(session.VenueSlotId, userId);
        var pondRewardNote = awardedFish is not null
            ? awardedFish.PondWasFull
                ? $"（魚池已滿，改發放 +{pondPointsEarned} 魚池積分補償）"
                : $"並獲得「{awardedFish.SpeciesName}（{awardedFish.RarityName}）」與 +{pondPointsEarned} 魚池積分！"
            : string.Empty;

        return new SubmitResultResponse
        {
            Success = true,
            IsSuspicious = false,
            Message = isNewRecord
                ? $"驗證通過！本局得分 {verifiedScore} 分，刷新個人場次最高紀錄！{pondRewardNote}"
                : $"驗證通過！本局得分 {verifiedScore} 分（目前個人最高 {registration.BestScore} 分）。{pondRewardNote}",
            VerifiedScore = verifiedScore,
            BestScore = registration.BestScore,
            IsNewRecord = isNewRecord,
            AttemptsUsed = registration.AttemptsUsed,
            MaxAttempts = session.VenueSlot.MaxAttemptsPerUser,
            PondPointsEarned = pondPointsEarned,
            TotalPondPoints = totalPondPoints,
            AwardedFish = awardedFish,
            Leaderboard = leaderboard
        };
    }

    private static (bool CanStart, string? Reason) EvaluateStartEligibility(
        User user,
        VenueSlot slot,
        Registration? registration)
    {
        if (user.Role == UserRole.Admin)
        {
            return (false, "場地管理員無法參加遊戲競賽，請切換至學生帳號。");
        }

        if (user.SuspendedUntil.HasValue && user.SuspendedUntil.Value > DateTime.Now)
        {
            return (false, $"帳號停權至 {user.SuspendedUntil.Value:yyyy/MM/dd HH:mm}，暫時無法參賽。");
        }

        if (slot.Status != SlotStatus.CompetitionActive)
        {
            return (false, $"該時段目前狀態為「{slot.Status.ToDisplayName()}」，尚未開放或已結束競賽。");
        }

        if (registration is null)
        {
            return (false, "您尚未於開放登記期登記此時段，無參賽資格。");
        }

        if (registration.AttemptsUsed >= slot.MaxAttemptsPerUser)
        {
            return (false, $"您已用完本場次全部 {slot.MaxAttemptsPerUser} 局參賽次數（目前最高分：{registration.BestScore} 分）。");
        }

        return (true, null);
    }

    private static string? ValidateAntiCheat(
        GameSession session,
        SubmitResultRequest request,
        double serverElapsed,
        CaughtFishBreakdown caught,
        List<string> perks,
        out int verifiedScore)
    {
        verifiedScore = 0;

        if (caught.Red < 0 || caught.Ranchu < 0 || caught.Koi < 0 || caught.PufferHits < 0)
        {
            return "撈獲數量與觸碰河豚次數不可為負值。";
        }

        if (request.ReportedScore < 0)
        {
            return "回報分數不可為負值。";
        }

        if (request.EndReason != "time_up")
        {
            return "單局只接受時間到的結算結果。";
        }

        var totalCaught = (long)caught.Red + caught.Ranchu + caught.Koi;
        if (totalCaught > 4 && serverElapsed < 2.0)
        {
            return "遊玩時間過短卻撈獲大量金魚，疑似加速或偽造封包。";
        }

        if (request.PlayedSeconds != GameRules.RoundDurationSeconds)
        {
            return $"遊玩時長異常（回報 {request.PlayedSeconds:F1} 秒，每局須打滿 {GameRules.RoundDurationSeconds} 秒）。";
        }

        if (serverElapsed > 240.0)
        {
            return "開局至今經過時間過長（超過 4 分鐘），工作階段已逾時失效。";
        }

        if (request.PlayedSeconds > serverElapsed + 3.0)
        {
            return $"回報遊玩時間（{request.PlayedSeconds:F1} 秒）大於伺服器實際經過時間（{serverElapsed:F1} 秒）。";
        }

        if (perks.Count > GameRules.MaxPerksPerRound)
        {
            return $"選擇天賦數量超出上限（{perks.Count} > {GameRules.MaxPerksPerRound}）。";
        }

        if (perks.Any(p => string.IsNullOrWhiteSpace(p) || !GameRules.ValidPerkIds.Contains(p)))
        {
            return "包含未定義的非法天賦代號。";
        }

        var maxPerksByTime = Math.Min(
            GameRules.MaxPerksPerRound,
            (int)Math.Floor((request.PlayedSeconds + 1.5) / GameRules.PerkIntervalSeconds));
        if (perks.Count > maxPerksByTime)
        {
            return $"依遊玩時長（{request.PlayedSeconds:F1} 秒）最多僅能觸發 {maxPerksByTime} 次天賦，封包卻回報 {perks.Count} 個。";
        }

        var effectiveSeconds = request.PlayedSeconds;
        var maxPlausibleFish = (int)Math.Ceiling(effectiveSeconds * 8.0) + 15;
        if (totalCaught > maxPlausibleFish)
        {
            return $"撈魚總數（{totalCaught} 尾）超過物理合理上限（{maxPlausibleFish} 尾）。";
        }

        var hasKoiFrenzy = perks.Any(p => p.Equals("koi_frenzy", StringComparison.OrdinalIgnoreCase));
        var maxPlausibleKoi = (int)Math.Ceiling(effectiveSeconds * (hasKoiFrenzy ? 1.4 : 0.75))
            + 6
            + session.LuckyCatLevelSnapshot;
        if (caught.Koi > maxPlausibleKoi)
        {
            return $"高分錦鯉撈獲數（{caught.Koi} 尾）超過該局生成合理上限（{maxPlausibleKoi} 尾）。";
        }

        var allInCount = perks.Count(p => p.Equals("all_in", StringComparison.OrdinalIgnoreCase));
        if (allInCount > 1)
        {
            return "孤注一擲每局只能選擇一次。";
        }

        var expectedScore = CalculateFishScore(caught);
        if (caught.DoubledFish is { } doubled)
        {
            if (allInCount == 0
                || doubled.Red < 0 || doubled.Red > caught.Red
                || doubled.Ranchu < 0 || doubled.Ranchu > caught.Ranchu
                || doubled.Koi < 0 || doubled.Koi > caught.Koi)
            {
                return "孤注一擲的加倍魚種明細與本局撈獲紀錄不符。";
            }

            expectedScore += CalculateFishScore(doubled);
        }

        if (request.ReportedScore != expectedScore)
        {
            return $"回報分數（{request.ReportedScore} 分）與魚種及倍率明細重算結果（{expectedScore} 分）不符。";
        }

        verifiedScore = expectedScore;
        return null;
    }

    private static int CalculateFishScore(ScoringFishBreakdown fish) =>
        fish.Red * GameRules.RedFishPoints + fish.Ranchu * GameRules.RanchuFishPoints + fish.Koi * GameRules.KoiFishPoints;
}
