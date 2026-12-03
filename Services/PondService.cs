using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public record PondActionResult(bool Success, string Message, string? AnimationEvent = null);

public record PondFishHungerDto(int Id, int Hunger);

public record PondHeartbeatResult(bool Updated, DateTime ServerUtc, IReadOnlyList<PondFishHungerDto> Fishes);

public interface IPondService
{
    Task<PondDashboardViewModel?> GetPondDashboardAsync(int userId, string? animationEvent = null);
    Task<PondFishViewModel?> GetFishDetailAsync(int userId, int fishId);
    Task<PondHeartbeatResult> ProcessOnlineHeartbeatAsync(int userId);
    Task<(int PointsEarned, int TotalPoints, AwardedFishDto? AwardedFish)> AwardRoundResultAsync(
        int userId,
        Guid gameSessionId,
        int verifiedScore);
    Task<PondActionResult> BuyFoodAsync(int userId, FishFoodType foodType);
    Task<PondActionResult> FeedFishAsync(int userId, int fishId, FishFoodType foodType);
    Task<DropFeedResponse> DropFeedFishAsync(int userId, int fishId, FishFoodType foodType);
    Task<PondActionResult> FeedAllFishAsync(int userId, FishFoodType foodType);
    Task<PondActionResult> RenameFishAsync(int userId, int fishId, string nickname);
    Task<PondActionResult> ReleaseFishAsync(int userId, int fishId);
    Task<PondActionResult> BuyDecorationAsync(int userId, PondDecorationType decorationType);
    Task<PondActionResult> ToggleDecorationAsync(int userId, PondDecorationType decorationType);
}

public class PondService(ApplicationDbContext context) : IPondService
{
    public async Task<PondDashboardViewModel?> GetPondDashboardAsync(int userId, string? animationEvent = null)
    {
        var user = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
        {
            return null;
        }

        var nowUtc = DateTime.UtcNow;

        var rawFishes = await context.PondFishes
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .ToListAsync();

        var fishes = rawFishes
            .Select(f => MapFishViewModel(f, nowUtc))
            .OrderByDescending(f => PondRules.GetSpeciesMeta(f.Species).MinScoreThreshold)
            .ThenByDescending(f => f.Level)
            .ThenByDescending(f => f.CaughtAt)
            .ToList();

        var foodMap = await context.UserFoodInventories
            .AsNoTracking()
            .Where(i => i.UserId == userId)
            .ToDictionaryAsync(i => i.FoodType, i => i.Quantity);

        var foods = PondRules.GetAllFoods()
            .Select(meta => new FoodCatalogItemViewModel
            {
                FoodType = meta.FoodType,
                Name = meta.Name,
                Description = meta.Description,
                PackCost = meta.PackCost,
                PackQuantity = meta.PackQuantity,
                HungerRestore = meta.HungerRestore,
                ExpGain = meta.ExpGain,
                OwnedQuantity = foodMap.GetValueOrDefault(meta.FoodType, 0),
                CanAfford = user.PondPoints >= meta.PackCost
            })
            .ToList();

        var ownedDecorations = await context.UserPondDecorations
            .AsNoTracking()
            .Where(d => d.UserId == userId)
            .ToDictionaryAsync(d => d.DecorationType, d => d.IsEquipped);

        var decorations = PondRules.GetAllDecorations()
            .Select(meta =>
            {
                var isOwned = ownedDecorations.TryGetValue(meta.DecorationType, out var isEquipped);
                return new DecorationCatalogItemViewModel
                {
                    DecorationType = meta.DecorationType,
                    Key = meta.Key,
                    Name = meta.Name,
                    CategoryLabel = meta.CategoryLabel,
                    Description = meta.Description,
                    Cost = meta.Cost,
                    IsOwned = isOwned,
                    IsEquipped = isOwned && isEquipped,
                    CanAfford = !isOwned && user.PondPoints >= meta.Cost
                };
            })
            .ToList();

        return new PondDashboardViewModel
        {
            CurrentUser = user,
            PondPoints = user.PondPoints,
            MaxPondCapacity = PondRules.MaxPondCapacity,
            EquippedDecorationCount = decorations.Count(d => d.IsEquipped),
            TotalFoodCount = foods.Sum(f => f.OwnedQuantity),
            Fishes = fishes,
            Foods = foods,
            Decorations = decorations,
            AnimationEvent = animationEvent
        };
    }

    public async Task<PondFishViewModel?> GetFishDetailAsync(int userId, int fishId)
    {
        var fish = await context.PondFishes
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fishId && f.UserId == userId);

        return fish is null ? null : MapFishViewModel(fish, DateTime.UtcNow);
    }

    public async Task<PondHeartbeatResult> ProcessOnlineHeartbeatAsync(int userId)
    {
        var fishes = await context.PondFishes
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.Species)
            .ThenByDescending(f => f.Level)
            .ThenByDescending(f => f.CaughtAt)
            .ToListAsync();

        var nowUtc = DateTime.UtcNow;
        var anyUpdated = false;
        var snapshots = new List<PondFishHungerDto>(fishes.Count);

        foreach (var fish in fishes)
        {
            var (shouldUpdate, newHunger) = PondRules.ApplyOnlineHeartbeat(fish.Hunger, fish.HungerUpdatedAt, nowUtc);
            if (shouldUpdate)
            {
                fish.Hunger = newHunger;
                fish.HungerUpdatedAt = nowUtc;
                anyUpdated = true;
                snapshots.Add(new PondFishHungerDto(fish.Id, fish.Hunger));
            }
            else
            {
                var effective = PondRules.CalculateEffectiveHunger(fish.Hunger, fish.HungerUpdatedAt, nowUtc);
                snapshots.Add(new PondFishHungerDto(fish.Id, effective));
            }
        }

        if (anyUpdated)
        {
            await context.SaveChangesAsync();
        }

        return new PondHeartbeatResult(anyUpdated, nowUtc, snapshots);
    }

    public async Task<(int PointsEarned, int TotalPoints, AwardedFishDto? AwardedFish)> AwardRoundResultAsync(
        int userId,
        Guid gameSessionId,
        int verifiedScore)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return (0, 0, null);
        }

        if (verifiedScore <= 0)
        {
            return (0, user.PondPoints, null);
        }

        var species = PondRules.ResolveSpeciesByScore(verifiedScore);
        if (!species.HasValue)
        {
            return (0, user.PondPoints, null);
        }

        var meta = PondRules.GetSpeciesMeta(species.Value);
        var currentFishCount = await context.PondFishes.CountAsync(f => f.UserId == userId);
        var pointsEarned = verifiedScore;

        if (currentFishCount >= PondRules.MaxPondCapacity)
        {
            // 魚池已滿時自動轉為額外魚池積分補償，避免高分努力白費
            pointsEarned += meta.ReleaseRefundPoints;
            user.PondPoints += pointsEarned;

            return (pointsEarned, user.PondPoints, new AwardedFishDto
            {
                FishId = 0,
                Species = meta.Species,
                SpeciesName = meta.Name,
                RarityName = meta.Rarity.ToDisplayName(),
                RarityBadgeClass = meta.Rarity.ToBadgeClass(),
                Nickname = meta.DefaultNickname,
                PondWasFull = true
            });
        }

        var sameSpeciesCount = await context.PondFishes.CountAsync(f => f.UserId == userId && f.Species == species.Value);
        var nickname = sameSpeciesCount == 0
            ? meta.DefaultNickname
            : $"{meta.DefaultNickname} {sameSpeciesCount + 1}號";

        var nowUtc = DateTime.UtcNow;
        var newFish = new PondFish
        {
            UserId = userId,
            SourceGameSessionId = gameSessionId,
            Species = meta.Species,
            Nickname = nickname,
            Level = 1,
            Experience = 0,
            Hunger = 85,
            SourceScore = verifiedScore,
            CaughtAt = nowUtc,
            LastFedAt = nowUtc,
            HungerUpdatedAt = nowUtc
        };

        user.PondPoints += pointsEarned;
        context.PondFishes.Add(newFish);

        return (pointsEarned, user.PondPoints, new AwardedFishDto
        {
            FishId = newFish.Id,
            Species = meta.Species,
            SpeciesName = meta.Name,
            RarityName = meta.Rarity.ToDisplayName(),
            RarityBadgeClass = meta.Rarity.ToBadgeClass(),
            Nickname = nickname,
            PondWasFull = false
        });
    }

    public async Task<PondActionResult> BuyFoodAsync(int userId, FishFoodType foodType)
    {
        if (!Enum.IsDefined(foodType))
        {
            return new PondActionResult(false, "找不到指定的飼料品項。");
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return new PondActionResult(false, "找不到使用者帳號，請重新登入。");
        }

        if (user.Role == UserRole.Admin)
        {
            return new PondActionResult(false, "管理員帳號無法操作學生個人魚池。");
        }

        var meta = PondRules.GetFoodMeta(foodType);
        if (user.PondPoints < meta.PackCost)
        {
            return new PondActionResult(
                false,
                $"魚池積分不足！購買「{meta.Name}」（{meta.PackQuantity} 份）需要 {meta.PackCost} 積分，您目前有 {user.PondPoints} 積分。");
        }

        user.PondPoints -= meta.PackCost;

        var inventory = await context.UserFoodInventories
            .FirstOrDefaultAsync(i => i.UserId == userId && i.FoodType == foodType);

        if (inventory is null)
        {
            inventory = new UserFoodInventory
            {
                UserId = userId,
                FoodType = foodType,
                Quantity = meta.PackQuantity,
                UpdatedAt = DateTime.UtcNow
            };
            context.UserFoodInventories.Add(inventory);
        }
        else
        {
            inventory.Quantity += meta.PackQuantity;
            inventory.UpdatedAt = DateTime.UtcNow;
        }

        await context.SaveChangesAsync();
        return new PondActionResult(
            true,
            $"購買成功！獲得「{meta.Name}」×{meta.PackQuantity}（目前庫存 {inventory.Quantity} 份），消耗 {meta.PackCost} 積分，剩餘 {user.PondPoints} 積分。");
    }

    public async Task<PondActionResult> FeedFishAsync(int userId, int fishId, FishFoodType foodType)
    {
        var result = await DropFeedFishAsync(userId, fishId, foodType);
        return new PondActionResult(
            result.Success,
            result.Message,
            AnimationEvent: result.Success && result.Fish is not null ? $"feed:{result.Fish.Id}" : null);
    }

    public async Task<DropFeedResponse> DropFeedFishAsync(int userId, int fishId, FishFoodType foodType)
    {
        if (!Enum.IsDefined(foodType))
        {
            return new DropFeedResponse { Success = false, Message = "找不到指定的飼料品項。" };
        }

        var fish = await context.PondFishes
            .FirstOrDefaultAsync(f => f.Id == fishId && f.UserId == userId);

        if (fish is null)
        {
            return new DropFeedResponse { Success = false, Message = "找不到您魚池中的這隻魚。" };
        }

        var inventory = await context.UserFoodInventories
            .FirstOrDefaultAsync(i => i.UserId == userId && i.FoodType == foodType);

        var meta = PondRules.GetFoodMeta(foodType);
        if (inventory is null || inventory.Quantity <= 0)
        {
            var totalOwned = await context.UserFoodInventories
                .Where(i => i.UserId == userId)
                .SumAsync(i => i.Quantity);

            return new DropFeedResponse
            {
                Success = false,
                Message = $"「{meta.Name}」庫存不足，請先使用魚池積分購買飼料。",
                FoodType = foodType,
                RemainingFoodQuantity = 0,
                TotalFoodCount = totalOwned
            };
        }

        var nowUtc = DateTime.UtcNow;
        var currentHunger = PondRules.CalculateEffectiveHunger(fish.Hunger, fish.HungerUpdatedAt, nowUtc);
        fish.Hunger = Math.Min(PondRules.MaxHunger, currentHunger + meta.HungerRestore);
        fish.LastFedAt = nowUtc;
        fish.HungerUpdatedAt = nowUtc;

        var (newLevel, newExp, levelsGained) = PondRules.ApplyExperience(fish.Level, fish.Experience, meta.ExpGain);
        fish.Level = newLevel;
        fish.Experience = newExp;

        inventory.Quantity -= 1;
        inventory.UpdatedAt = nowUtc;

        await context.SaveChangesAsync();

        var totalFoodCount = await context.UserFoodInventories
            .Where(i => i.UserId == userId)
            .SumAsync(i => i.Quantity);

        var levelMsg = levelsGained > 0
            ? $" 恭喜升等至 Lv.{fish.Level}！"
            : fish.Level >= PondRules.MaxFishLevel
                ? "（已達最高 Lv.10）"
                : $"（經驗 +{meta.ExpGain}）";

        return new DropFeedResponse
        {
            Success = true,
            Message = $"「{fish.Nickname}」吃下了 1 顆{meta.Name}，飽食度提升至 {fish.Hunger}%！{levelMsg}",
            FoodType = foodType,
            RemainingFoodQuantity = inventory.Quantity,
            TotalFoodCount = totalFoodCount,
            LevelsGained = levelsGained,
            HungerRestore = meta.HungerRestore,
            ExpGain = meta.ExpGain,
            Fish = MapFishViewModel(fish, nowUtc)
        };
    }

    public async Task<PondActionResult> FeedAllFishAsync(int userId, FishFoodType foodType)
    {
        if (!Enum.IsDefined(foodType))
        {
            return new PondActionResult(false, "找不到指定的飼料品項。");
        }

        var fishes = await context.PondFishes
            .Where(f => f.UserId == userId)
            .ToListAsync();

        if (fishes.Count == 0)
        {
            return new PondActionResult(false, "魚池目前還沒有魚，先去參加《金魚すくい》競賽撈魚吧！");
        }

        var inventory = await context.UserFoodInventories
            .FirstOrDefaultAsync(i => i.UserId == userId && i.FoodType == foodType);

        var meta = PondRules.GetFoodMeta(foodType);
        if (inventory is null || inventory.Quantity <= 0)
        {
            return new PondActionResult(false, $"「{meta.Name}」庫存不足，請先購買飼料再撒餌。");
        }

        var nowUtc = DateTime.UtcNow;
        var feedCount = Math.Min(fishes.Count, inventory.Quantity);

        // 優先餵食最餓的魚，確保有限飼料發揮最大效益
        var targets = fishes
            .OrderBy(f => PondRules.CalculateEffectiveHunger(f.Hunger, f.HungerUpdatedAt, nowUtc))
            .ThenBy(f => f.Level)
            .Take(feedCount)
            .ToList();

        var totalLevelUps = 0;
        foreach (var fish in targets)
        {
            var currentHunger = PondRules.CalculateEffectiveHunger(fish.Hunger, fish.HungerUpdatedAt, nowUtc);
            fish.Hunger = Math.Min(PondRules.MaxHunger, currentHunger + meta.HungerRestore);
            fish.LastFedAt = nowUtc;
            fish.HungerUpdatedAt = nowUtc;

            var (newLevel, newExp, levelsGained) = PondRules.ApplyExperience(fish.Level, fish.Experience, meta.ExpGain);
            fish.Level = newLevel;
            fish.Experience = newExp;
            totalLevelUps += levelsGained;
        }

        inventory.Quantity -= feedCount;
        inventory.UpdatedAt = nowUtc;

        await context.SaveChangesAsync();

        var levelNote = totalLevelUps > 0 ? $" 其中共有 {totalLevelUps} 次升等！" : string.Empty;
        var partialNote = feedCount < fishes.Count
            ? $"（飼料餘量共餵食最飢餓的 {feedCount} 尾）"
            : string.Empty;

        return new PondActionResult(
            true,
            $"已向魚池撒下 {feedCount} 份「{meta.Name}」，餵飽 {feedCount} 尾金魚！{levelNote}{partialNote}",
            AnimationEvent: "feed_all");
    }

    public async Task<PondActionResult> RenameFishAsync(int userId, int fishId, string nickname)
    {
        var cleaned = (nickname ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(cleaned) || cleaned.Length > 30)
        {
            return new PondActionResult(false, "魚隻暱稱須介於 1 至 30 個字元之間。");
        }

        var fish = await context.PondFishes
            .FirstOrDefaultAsync(f => f.Id == fishId && f.UserId == userId);

        if (fish is null)
        {
            return new PondActionResult(false, "找不到您魚池中的這隻魚。");
        }

        var oldName = fish.Nickname;
        fish.Nickname = cleaned;
        await context.SaveChangesAsync();

        return new PondActionResult(true, $"已將「{oldName}」更名為「{cleaned}」！", AnimationEvent: $"rename:{fish.Id}");
    }

    public async Task<PondActionResult> ReleaseFishAsync(int userId, int fishId)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return new PondActionResult(false, "找不到使用者帳號，請重新登入。");
        }

        var fish = await context.PondFishes
            .FirstOrDefaultAsync(f => f.Id == fishId && f.UserId == userId);

        if (fish is null)
        {
            return new PondActionResult(false, "找不到您魚池中的這隻魚。");
        }

        var meta = PondRules.GetSpeciesMeta(fish.Species);
        var refund = meta.ReleaseRefundPoints + (fish.Level - 1) * 10;

        user.PondPoints += refund;
        context.PondFishes.Remove(fish);
        await context.SaveChangesAsync();

        return new PondActionResult(
            true,
            $"已將「{fish.Nickname}」（{meta.Name} Lv.{fish.Level}）溫柔放回校園生態池，回饋 +{refund} 魚池積分（現有 {user.PondPoints} 積分）。");
    }

    public async Task<PondActionResult> BuyDecorationAsync(int userId, PondDecorationType decorationType)
    {
        if (!Enum.IsDefined(decorationType))
        {
            return new PondActionResult(false, "找不到指定的魚池裝飾品。");
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return new PondActionResult(false, "找不到使用者帳號，請重新登入。");
        }

        if (user.Role == UserRole.Admin)
        {
            return new PondActionResult(false, "管理員帳號無法購買學生魚池裝飾。");
        }

        var alreadyOwned = await context.UserPondDecorations
            .AnyAsync(d => d.UserId == userId && d.DecorationType == decorationType);

        var meta = PondRules.GetDecorationMeta(decorationType);
        if (alreadyOwned)
        {
            return new PondActionResult(false, $"您已擁有「{meta.Name}」，可直接切換擺放或收起狀態。");
        }

        if (user.PondPoints < meta.Cost)
        {
            return new PondActionResult(
                false,
                $"魚池積分不足！購買「{meta.Name}」需要 {meta.Cost} 積分，您目前有 {user.PondPoints} 積分。");
        }

        user.PondPoints -= meta.Cost;
        context.UserPondDecorations.Add(new UserPondDecoration
        {
            UserId = userId,
            DecorationType = decorationType,
            IsEquipped = true,
            PurchasedAt = DateTime.UtcNow
        });

        await context.SaveChangesAsync();
        return new PondActionResult(
            true,
            $"已購入並擺放「{meta.Name}」，消耗 {meta.Cost} 積分，剩餘 {user.PondPoints} 積分！",
            AnimationEvent: $"decorate:{meta.Key}");
    }

    public async Task<PondActionResult> ToggleDecorationAsync(int userId, PondDecorationType decorationType)
    {
        if (!Enum.IsDefined(decorationType))
        {
            return new PondActionResult(false, "找不到指定的魚池裝飾品。");
        }

        var decoration = await context.UserPondDecorations
            .FirstOrDefaultAsync(d => d.UserId == userId && d.DecorationType == decorationType);

        var meta = PondRules.GetDecorationMeta(decorationType);
        if (decoration is null)
        {
            return new PondActionResult(false, $"您尚未擁有「{meta.Name}」，請先以積分購買。");
        }

        decoration.IsEquipped = !decoration.IsEquipped;
        await context.SaveChangesAsync();

        var stateText = decoration.IsEquipped ? "已擺放至魚池" : "已從魚池收起";
        return new PondActionResult(
            true,
            $"「{meta.Name}」{stateText}。",
            AnimationEvent: decoration.IsEquipped ? $"decorate:{meta.Key}" : null);
    }

    private static PondFishViewModel MapFishViewModel(PondFish fish, DateTime nowUtc)
    {
        var meta = PondRules.GetSpeciesMeta(fish.Species);
        var effectiveHunger = PondRules.CalculateEffectiveHunger(fish.Hunger, fish.HungerUpdatedAt, nowUtc);
        var expToNext = PondRules.GetExpToNextLevel(fish.Level);

        return new PondFishViewModel
        {
            Id = fish.Id,
            Species = fish.Species,
            SpeciesKey = meta.Key,
            SpeciesName = meta.Name,
            Rarity = meta.Rarity,
            RarityName = meta.Rarity.ToDisplayName(),
            RarityBadgeClass = meta.Rarity.ToBadgeClass(),
            Nickname = fish.Nickname,
            Level = fish.Level,
            MaxLevel = PondRules.MaxFishLevel,
            Experience = fish.Experience,
            ExpToNextLevel = expToNext,
            EffectiveHunger = effectiveHunger,
            SourceScore = fish.SourceScore,
            ReleaseRefundPoints = meta.ReleaseRefundPoints + (fish.Level - 1) * 10,
            CaughtAt = fish.CaughtAt,
            LastFedAt = fish.LastFedAt
        };
    }
}
