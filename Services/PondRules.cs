using WebApp.Models;

namespace WebApp.Services;

/// <summary>
/// 個人養魚池系統之單一權威規則（積分對應魚種、飼料效果、裝飾目錄與成長曲線）
/// </summary>
public static class PondRules
{
    public const int MaxPondCapacity = 20;
    public const int MaxFishLevel = 10;
    public const int MinHunger = 20;
    public const int MaxHunger = 100;

    public sealed record FishSpeciesMeta(
        FishSpecies Species,
        string Key,
        string Name,
        string DefaultNickname,
        FishRarity Rarity,
        int MinScoreThreshold,
        int ReleaseRefundPoints,
        string Description);

    public sealed record FoodMeta(
        FishFoodType FoodType,
        string Name,
        string Description,
        int PackCost,
        int PackQuantity,
        int HungerRestore,
        int ExpGain);

    public sealed record DecorationMeta(
        PondDecorationType DecorationType,
        string Key,
        string Name,
        string CategoryLabel,
        string Description,
        int Cost);

    private static readonly IReadOnlyDictionary<FishSpecies, FishSpeciesMeta> SpeciesCatalog =
        new Dictionary<FishSpecies, FishSpeciesMeta>
        {
            [FishSpecies.FestivalRed] = new(
                FishSpecies.FestivalRed,
                "festival_red",
                "祭典小紅魚",
                "紅豆",
                FishRarity.Common,
                1,
                25,
                "夏日夜市最經典的元氣朱紅金魚，活潑好動。"),
            [FishSpecies.ChubbyRanchu] = new(
                FishSpecies.ChubbyRanchu,
                "chubby_ranchu",
                "圓滾蘭壽",
                "橘丸",
                FishRarity.Rare,
                250,
                50,
                "體態圓潤飽滿的橘白蘭壽，游姿優雅療癒。"),
            [FishSpecies.ShowaKoi] = new(
                FishSpecies.ShowaKoi,
                "showa_koi",
                "昭和三色錦鯉",
                "墨錦",
                FishRarity.Epic,
                550,
                90,
                "紅白墨三色斑紋鮮明的名貴錦鯉，高分競賽的象徵。"),
            [FishSpecies.GoldenOmamoriKoi] = new(
                FishSpecies.GoldenOmamoriKoi,
                "golden_omamori_koi",
                "黃金御守錦鯉",
                "金運",
                FishRarity.Legendary,
                950,
                150,
                "全身閃耀祭典燈籠金光的傳說錦鯉，唯有一網打盡高手方能入手。")
        };

    private static readonly IReadOnlyDictionary<FishFoodType, FoodMeta> FoodCatalog =
        new Dictionary<FishFoodType, FoodMeta>
        {
            [FishFoodType.BasicPellets] = new(
                FishFoodType.BasicPellets,
                "夜市基礎魚糧",
                "每日必備的浮水細粒魚糧，每組 3 份，穩定補充飽食度與成長經驗。",
                PackCost: 40,
                PackQuantity: 3,
                HungerRestore: 25,
                ExpGain: 25),
            [FishFoodType.PremiumKoiFeed] = new(
                FishFoodType.PremiumKoiFeed,
                "特選錦鯉御膳",
                "添加天然蝦紅素的高營養御膳，每組 3 份，大幅提升飽食度並加速魚隻成長升等。",
                PackCost: 100,
                PackQuantity: 3,
                HungerRestore: 50,
                ExpGain: 70)
        };

    private static readonly IReadOnlyDictionary<PondDecorationType, DecorationMeta> DecorationCatalog =
        new Dictionary<PondDecorationType, DecorationMeta>
        {
            [PondDecorationType.WaterPlants] = new(
                PondDecorationType.WaterPlants,
                "water_plants",
                "搖曳水草造景",
                "水景植栽",
                "沿著池畔隨波輕擺的翠綠水草，讓魚池充滿生機。",
                Cost: 120),
            [PondDecorationType.LotusPads] = new(
                PondDecorationType.LotusPads,
                "lotus_pads",
                "夏日浮萍睡蓮",
                "水面造景",
                "漂浮於池面的翠綠荷葉與粉白睡蓮，為金魚提供遮蔭。",
                Cost: 180),
            [PondDecorationType.StoneLantern] = new(
                PondDecorationType.StoneLantern,
                "stone_lantern",
                "祭典石燈籠",
                "和風燈飾",
                "佇立池角的古樸石燈籠，散發柔和燈籠金暖光映照水面。",
                Cost: 280),
            [PondDecorationType.RedTorii] = new(
                PondDecorationType.RedTorii,
                "red_torii",
                "朱紅迷你鳥居",
                "祭典地標",
                "經典朱紅祭典水上鳥居，替個人魚池添上濃厚夏日祭典氣息。",
                Cost: 420),
            [PondDecorationType.BambooBridge] = new(
                PondDecorationType.BambooBridge,
                "bamboo_bridge",
                "和風拱橋造景",
                "庭園建築",
                "橫跨池畔一隅的木造朱欄小橋，魚群會優雅穿梭橋下。",
                Cost: 550),
            [PondDecorationType.GlowingCoral] = new(
                PondDecorationType.GlowingCoral,
                "glowing_coral",
                "琉璃夜光石",
                "珍稀光飾",
                "於池底綻放青藍微光的琉璃礦石，讓夜間魚池流光溢彩。",
                Cost: 700)
        };

    /// <summary>依據單局驗證通過的分數決定獲得的魚種（0 分不頒發）</summary>
    public static FishSpecies? ResolveSpeciesByScore(int verifiedScore)
    {
        if (verifiedScore <= 0)
        {
            return null;
        }

        if (verifiedScore >= 950)
        {
            return FishSpecies.GoldenOmamoriKoi;
        }

        if (verifiedScore >= 550)
        {
            return FishSpecies.ShowaKoi;
        }

        if (verifiedScore >= 250)
        {
            return FishSpecies.ChubbyRanchu;
        }

        return FishSpecies.FestivalRed;
    }

    public static FishSpeciesMeta GetSpeciesMeta(FishSpecies species) => SpeciesCatalog[species];

    public static FoodMeta GetFoodMeta(FishFoodType foodType) => FoodCatalog[foodType];

    public static DecorationMeta GetDecorationMeta(PondDecorationType decorationType) => DecorationCatalog[decorationType];

    public static IReadOnlyList<FishSpeciesMeta> GetAllSpecies() =>
        SpeciesCatalog.Values.OrderBy(s => s.MinScoreThreshold).ToList();

    public static IReadOnlyList<FoodMeta> GetAllFoods() =>
        FoodCatalog.Values.OrderBy(f => f.PackCost).ToList();

    public static IReadOnlyList<DecorationMeta> GetAllDecorations() =>
        DecorationCatalog.Values.OrderBy(d => d.Cost).ToList();

    /// <summary>計算升至下一等級所需經驗值</summary>
    public static int GetExpToNextLevel(int level)
    {
        if (level >= MaxFishLevel)
        {
            return 0;
        }

        return 40 + (Math.Clamp(level, 1, MaxFishLevel - 1) - 1) * 30;
    }

    /// <summary>依上次餵食時間計算目前即時飽食度（每 6 小時自然下降 5 點，最低 20）</summary>
    public static int CalculateEffectiveHunger(int storedHunger, DateTime lastFedAtUtc, DateTime nowUtc)
    {
        var elapsedHours = Math.Max(0, (nowUtc - lastFedAtUtc).TotalHours);
        var decay = (int)Math.Floor(elapsedHours / 6.0) * 5;
        return Math.Clamp(storedHunger - decay, MinHunger, MaxHunger);
    }

    /// <summary>套用餵食經驗並計算升級後的等級與剩餘經驗</summary>
    public static (int NewLevel, int NewExp, int LevelsGained) ApplyExperience(int currentLevel, int currentExp, int expGain)
    {
        var level = Math.Clamp(currentLevel, 1, MaxFishLevel);
        var exp = Math.Max(0, currentExp) + Math.Max(0, expGain);
        var gained = 0;

        while (level < MaxFishLevel)
        {
            var required = GetExpToNextLevel(level);
            if (exp < required)
            {
                break;
            }

            exp -= required;
            level += 1;
            gained += 1;
        }

        if (level >= MaxFishLevel)
        {
            exp = 0;
        }

        return (level, exp, gained);
    }
}
