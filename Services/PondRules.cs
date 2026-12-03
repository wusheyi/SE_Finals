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

    /// <summary>在線掛在魚缸頁時，每 1 分鐘消耗 1 點飽食度</summary>
    public const int OnlineHeartbeatIntervalSeconds = 60;
    public const int OnlineMinElapsedSeconds = 55;
    public const int OnlineContinuousWindowSeconds = 120;
    public const int OnlineHungerDecayPerMinute = 1;

    /// <summary>未掛在魚缸頁（離線）時，每 1 小時消耗 5 點飽食度</summary>
    public const int OfflineHungerDecayPerHour = 5;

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
                FishRarity.Common,
                400,
                40,
                "體態圓潤飽滿的橘白蘭壽，游姿優雅療癒。"),
            [FishSpecies.Clownfish] = new(
                FishSpecies.Clownfish,
                "clownfish",
                "尼莫小丑魚",
                "尼莫",
                FishRarity.Rare,
                900,
                65,
                "身披亮橘色與三道黑白鑲邊條紋的熱帶珊瑚礁明星。"),
            [FishSpecies.BlueAngelfish] = new(
                FishSpecies.BlueAngelfish,
                "blue_angelfish",
                "藍紋神仙魚",
                "琉璃羽",
                FishRarity.Rare,
                1500,
                90,
                "擁有優雅菱形身軀與飄逸長鰭的銀藍觀賞神仙魚。"),
            [FishSpecies.NeonTetra] = new(
                FishSpecies.NeonTetra,
                "neon_tetra",
                "霓虹紅蓮燈",
                "電光",
                FishRarity.Rare,
                2200,
                115,
                "魚身綻放電光青藍與火紅光帶，在水底宛如流動霓虹。"),
            [FishSpecies.ShowaKoi] = new(
                FishSpecies.ShowaKoi,
                "showa_koi",
                "昭和三色錦鯉",
                "墨錦",
                FishRarity.Epic,
                2900,
                145,
                "紅白墨三色斑紋鮮明的名貴錦鯉，高分競賽的象徵。"),
            [FishSpecies.CrystalJellyfish] = new(
                FishSpecies.CrystalJellyfish,
                "crystal_jellyfish",
                "琉璃水母",
                "雪月",
                FishRarity.Epic,
                3600,
                180,
                "半透明冰藍傘帽隨波脈動，飄逸長觸手散發夢幻微光。"),
            [FishSpecies.BettaSplendens] = new(
                FishSpecies.BettaSplendens,
                "betta_splendens",
                "紅白半月鬥魚",
                "緋扇",
                FishRarity.Epic,
                4300,
                220,
                "展開如祭典和扇般的絢麗大紗尾，氣場十足的水族主角。"),
            [FishSpecies.GoldenOmamoriKoi] = new(
                FishSpecies.GoldenOmamoriKoi,
                "golden_omamori_koi",
                "黃金御守錦鯉",
                "金運",
                FishRarity.Legendary,
                5000,
                280,
                "全身閃耀祭典燈籠金光的傳說錦鯉，5000 分大關的榮耀象徵。"),
            [FishSpecies.StarlightManta] = new(
                FishSpecies.StarlightManta,
                "starlight_manta",
                "星河魔鬼魚",
                "蒼翼",
                FishRarity.Mythic,
                6200,
                380,
                "背負星點的深藍鬼蝠魟，展翼滑翔於池中的神話級霸主。")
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

    /// <summary>依據單局驗證通過的分數決定獲得的水族品種（0 分不頒發，支援 1～6200+ 階梯圖鑑）</summary>
    public static FishSpecies? ResolveSpeciesByScore(int verifiedScore)
    {
        if (verifiedScore <= 0)
        {
            return null;
        }

        return SpeciesCatalog.Values
            .Where(s => verifiedScore >= s.MinScoreThreshold)
            .OrderByDescending(s => s.MinScoreThreshold)
            .Select(s => (FishSpecies?)s.Species)
            .FirstOrDefault();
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

    /// <summary>依離線時間計算目前即時飽食度（未掛在魚缸頁時：每 1 小時自然下降 5 點，最低 20）</summary>
    public static int CalculateEffectiveHunger(int storedHunger, DateTime hungerUpdatedAtUtc, DateTime nowUtc)
    {
        var elapsedHours = Math.Max(0, (nowUtc - hungerUpdatedAtUtc).TotalHours);
        var decay = (int)Math.Floor(elapsedHours) * OfflineHungerDecayPerHour;
        return Math.Clamp(storedHunger - decay, MinHunger, MaxHunger);
    }

    /// <summary>
    /// 計算在線掛網心跳結算後的飽食度：
    /// 1. 距上次結算未滿 55 秒：忽略（防多分頁或重複送出）
    /// 2. 55 秒～120 秒：連續在線掛網，扣 1 點
    /// 3. 超過 120 秒：先依離線速率（每 1 小時扣 5 點）結算空窗期，再扣本次掛網 1 分鐘的 1 點
    /// </summary>
    public static (bool ShouldUpdate, int NewHunger) ApplyOnlineHeartbeat(
        int storedHunger,
        DateTime hungerUpdatedAtUtc,
        DateTime nowUtc)
    {
        var elapsedSeconds = (nowUtc - hungerUpdatedAtUtc).TotalSeconds;
        if (elapsedSeconds < OnlineMinElapsedSeconds)
        {
            return (false, Math.Clamp(storedHunger, MinHunger, MaxHunger));
        }

        if (elapsedSeconds < OnlineContinuousWindowSeconds)
        {
            return (true, Math.Clamp(storedHunger - OnlineHungerDecayPerMinute, MinHunger, MaxHunger));
        }

        // 先結算離線空窗（扣除剛掛網的這 1 分鐘後取整數小時），再扣這 1 分鐘在線消耗
        var offlineHours = Math.Max(0, (elapsedSeconds - OnlineHeartbeatIntervalSeconds) / 3600.0);
        var offlineDecay = (int)Math.Floor(offlineHours) * OfflineHungerDecayPerHour;
        var updated = Math.Clamp(storedHunger - offlineDecay - OnlineHungerDecayPerMinute, MinHunger, MaxHunger);
        return (true, updated);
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
