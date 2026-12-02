using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;
using WebApp.Models.ViewModels;

namespace WebApp.Services;

public interface IShopService
{
    Task<ShopViewModel?> GetShopViewModelAsync(int userId);
    Task<ServiceResult> PurchaseUpgradeAsync(int userId, UpgradeType upgradeType);
    Task<PlayerStatsDto> GetPlayerStatsAsync(int userId);
}

public class ShopService(ApplicationDbContext context) : IShopService
{
    public async Task<ShopViewModel?> GetShopViewModelAsync(int userId)
    {
        var user = await context.Users
            .AsNoTracking()
            .Include(u => u.Upgrades)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
        {
            return null;
        }

        var levelMap = user.Upgrades.ToDictionary(u => u.UpgradeType, u => u.Level);
        var items = new List<UpgradeItemViewModel>();

        foreach (var type in Enum.GetValues<UpgradeType>())
        {
            var level = levelMap.GetValueOrDefault(type, 0);
            var nextCost = GameRules.GetNextUpgradeCost(type, level);
            var meta = GameRules.GetUpgradeMetadata(type);

            items.Add(new UpgradeItemViewModel
            {
                UpgradeType = type,
                Name = meta.Name,
                Subtitle = meta.Subtitle,
                Description = meta.Description,
                Icon = meta.Icon,
                CurrentLevel = level,
                MaxLevel = GameRules.MaxUpgradeLevel,
                CurrentStatText = GameRules.FormatStatValue(type, level),
                NextStatText = level < GameRules.MaxUpgradeLevel
                    ? GameRules.FormatStatValue(type, level + 1)
                    : null,
                NextCost = nextCost,
                CanAfford = nextCost.HasValue && user.CampusCoins >= nextCost.Value && user.Role != UserRole.Admin
            });
        }

        return new ShopViewModel
        {
            CurrentUser = user,
            Upgrades = items
        };
    }

    public async Task<ServiceResult> PurchaseUpgradeAsync(int userId, UpgradeType upgradeType)
    {
        var user = await context.Users
            .Include(u => u.Upgrades)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
        {
            return new ServiceResult(false, "找不到使用者帳號，請重新登入。");
        }

        if (user.Role == UserRole.Admin)
        {
            return new ServiceResult(false, "場地管理員無法購買裝備升級，請切換至學生帳號。");
        }

        var upgrade = user.Upgrades.FirstOrDefault(u => u.UpgradeType == upgradeType);
        var currentLevel = upgrade?.Level ?? 0;
        var cost = GameRules.GetNextUpgradeCost(upgradeType, currentLevel);
        var meta = GameRules.GetUpgradeMetadata(upgradeType);

        if (!cost.HasValue)
        {
            return new ServiceResult(false, $"「{meta.Name}」已達最高等級（Lv.{GameRules.MaxUpgradeLevel}）。");
        }

        if (user.CampusCoins < cost.Value)
        {
            return new ServiceResult(false, $"信用幣不足！升級「{meta.Name}」需要 {cost.Value} 信用幣，您目前僅有 {user.CampusCoins} 信用幣。");
        }

        user.CampusCoins -= cost.Value;

        if (upgrade is null)
        {
            context.UserUpgrades.Add(new UserUpgrade
            {
                UserId = user.Id,
                UpgradeType = upgradeType,
                Level = 1,
                UpdatedAt = DateTime.UtcNow
            });
            currentLevel = 1;
        }
        else
        {
            upgrade.Level += 1;
            upgrade.UpdatedAt = DateTime.UtcNow;
            currentLevel = upgrade.Level;
        }

        await context.SaveChangesAsync();

        var newStat = GameRules.FormatStatValue(upgradeType, currentLevel);
        return new ServiceResult(
            true,
            $"升級成功！「{meta.Name}」已提升至 Lv.{currentLevel}（{newStat}），扣除 {cost.Value} 信用幣，剩餘 {user.CampusCoins} 信用幣。");
    }

    public async Task<PlayerStatsDto> GetPlayerStatsAsync(int userId)
    {
        var upgrades = await context.UserUpgrades
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .ToDictionaryAsync(u => u.UpgradeType, u => u.Level);

        var paper = upgrades.GetValueOrDefault(UpgradeType.ThickenedPaper, 0);
        var net = upgrades.GetValueOrDefault(UpgradeType.LargeNetFrame, 0);
        var cat = upgrades.GetValueOrDefault(UpgradeType.LuckyCat, 0);

        return new PlayerStatsDto
        {
            PaperLevel = paper,
            NetFrameLevel = net,
            LuckyCatLevel = cat,
            PufferStunSeconds = GameRules.GetPufferStunSeconds(paper),
            ScoopRadius = GameRules.GetScoopRadius(net),
            LuckBonusPercent = GameRules.GetLuckBonusPercent(cat)
        };
    }
}
