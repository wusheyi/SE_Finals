using WebApp.Models;

namespace WebApp.Services;

/// <summary>
/// 遊戲數值平衡、局外強化公式與防作弊驗算之單一權威規則來源
/// </summary>
public static class GameRules
{
    public const int MaxUpgradeLevel = 5;
    public const int RoundDurationSeconds = 60;
    public const int PerkIntervalSeconds = 15;
    public const int MaxPerksPerRound = 3;

    // 魚種權威計分
    public const int RedFishPoints = 10;
    public const int RanchuFishPoints = 30;
    public const int KoiFishPoints = 80;

    public static readonly IReadOnlySet<string> ValidPerkIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "waterproof",
        "magnet",
        "koi_frenzy",
        "time_freeze",
        "all_in"
    };

    /// <summary>計算指定強化下一等級所需信用幣（已滿級回傳 null）</summary>
    public static int? GetNextUpgradeCost(UpgradeType type, int currentLevel)
    {
        if (currentLevel >= MaxUpgradeLevel)
        {
            return null;
        }

        return type switch
        {
            UpgradeType.ThickenedPaper => 100 + currentLevel * 80,
            UpgradeType.LargeNetFrame => 120 + currentLevel * 90,
            UpgradeType.LuckyCat => 150 + currentLevel * 100,
            _ => 150
        };
    }

    /// <summary>河豚麻痺的基礎秒數（3.0 秒，每級減少 0.35 秒）</summary>
    public static decimal GetPufferStunSeconds(int paperLevel) => 3.0m - Math.Clamp(paperLevel, 0, MaxUpgradeLevel) * 0.35m;

    /// <summary>紙網撈取判定半徑 px（基礎 34，每級 +5）</summary>
    public static int GetScoopRadius(int netFrameLevel) => 34 + Math.Clamp(netFrameLevel, 0, MaxUpgradeLevel) * 5;

    /// <summary>稀有錦鯉與金色天賦加成百分比（基礎 0%，每級 +12%）</summary>
    public static int GetLuckBonusPercent(int luckyCatLevel) => Math.Clamp(luckyCatLevel, 0, MaxUpgradeLevel) * 12;

    public static (string Name, string Subtitle, string Description, string Icon) GetUpgradeMetadata(UpgradeType type) =>
        type switch
        {
            UpgradeType.ThickenedPaper => (
                "防刺厚紙",
                "縮短河豚造成的左鍵鎖定時間",
                "每升 1 級，河豚麻痺縮短 0.35 秒。基礎鎖定 3.0 秒，滿級縮短至 1.25 秒。",
                "📜"
            ),
            UpgradeType.LargeNetFrame => (
                "特大網框",
                "擴大滑鼠撈取判定半徑",
                "特製加寬竹製網框，每升 1 級擴大 +5px 撈取判定半徑，更容易一次網羅游動的金魚。",
                "⭕"
            ),
            UpgradeType.LuckyCat => (
                "好運招財貓",
                "提高高分錦鯉與金色天賦出現率",
                "擺放在池畔的夜市招財貓，每升 1 級提高 +12% 高分錦鯉與金色高階天賦出現機率。",
                "🐱"
            ),
            _ => (type.ToString(), string.Empty, string.Empty, "✨")
        };

    public static string FormatStatValue(UpgradeType type, int level) => type switch
    {
        UpgradeType.ThickenedPaper => $"{GetPufferStunSeconds(level):0.0#} 秒鎖定",
        UpgradeType.LargeNetFrame => $"{GetScoopRadius(level)} px 半徑",
        UpgradeType.LuckyCat => $"+{GetLuckBonusPercent(level)}% 幸運加成",
        _ => level.ToString()
    };
}
