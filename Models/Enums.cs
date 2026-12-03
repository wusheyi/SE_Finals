namespace WebApp.Models;

/// <summary>使用者角色</summary>
public enum UserRole
{
    Student = 0,
    Club = 1,
    Admin = 2
}

/// <summary>國立高雄科技大學五大校區</summary>
public enum Campus
{
    Jiangong = 0,
    Yanchao = 1,
    First = 2,
    Nanzih = 3,
    Cijin = 4
}

/// <summary>場地類型</summary>
public enum VenueCategory
{
    Sports = 0,
    DiscussionRoom = 1,
    AuditoriumClassroom = 2
}

/// <summary>場地時段狀態機</summary>
public enum SlotStatus
{
    /// <summary>開放登記期：學生可登記取得撈金魚參賽資格</summary>
    RegistrationOpen = 0,

    /// <summary>限時競賽期：登記者可進入《金魚すくい》遊戲競賽</summary>
    CompetitionActive = 1,

    /// <summary>自動結算期：已決定正取、候補與陪跑補償</summary>
    Settled = 2,

    /// <summary>已報到核銷：借用人準時報到完成借還</summary>
    CheckedIn = 3,

    /// <summary>無故放鳥：扣除信用積分並暫停登記資格</summary>
    NoShow = 4
}

/// <summary>登記結果狀態</summary>
public enum RegistrationResult
{
    Registered = 0,
    Winner = 1,
    Waitlisted = 2,
    Compensated = 3,
    NoShow = 4
}

/// <summary>局外強化裝備類型</summary>
public enum UpgradeType
{
    /// <summary>防刺厚紙，縮短河豚造成的左鍵鎖定時間</summary>
    ThickenedPaper = 0,

    /// <summary>特大網框：擴大撈取判定半徑</summary>
    LargeNetFrame = 1,

    /// <summary>好運招財貓：提高稀有魚與高階天賦出現機率</summary>
    LuckyCat = 2
}

/// <summary>個人魚池觀賞生物品種（依單局撈魚積分頒發；既有整數值 0–3 保持相容）</summary>
public enum FishSpecies
{
    /// <summary>祭典小紅魚（普通）</summary>
    FestivalRed = 0,

    /// <summary>圓滾蘭壽（普通）</summary>
    ChubbyRanchu = 1,

    /// <summary>昭和三色錦鯉（史詩）</summary>
    ShowaKoi = 2,

    /// <summary>黃金御守錦鯉（傳說）</summary>
    GoldenOmamoriKoi = 3,

    /// <summary>尼莫小丑魚（稀有）</summary>
    Clownfish = 4,

    /// <summary>藍紋神仙魚（稀有）</summary>
    BlueAngelfish = 5,

    /// <summary>霓虹紅蓮燈（稀有）</summary>
    NeonTetra = 6,

    /// <summary>琉璃水母（史詩）</summary>
    CrystalJellyfish = 7,

    /// <summary>紅白半月鬥魚（史詩）</summary>
    BettaSplendens = 8,

    /// <summary>星河魔鬼魚（神話）</summary>
    StarlightManta = 9
}

/// <summary>觀賞魚稀有度</summary>
public enum FishRarity
{
    Common = 0,
    Rare = 1,
    Epic = 2,
    Legendary = 3,
    Mythic = 4
}

/// <summary>魚飼料種類</summary>
public enum FishFoodType
{
    /// <summary>夜市基礎魚糧</summary>
    BasicPellets = 0,

    /// <summary>特選錦鯉御膳</summary>
    PremiumKoiFeed = 1
}

/// <summary>魚池裝飾品類型</summary>
public enum PondDecorationType
{
    /// <summary>搖曳水草造景</summary>
    WaterPlants = 0,

    /// <summary>夏日浮萍睡蓮</summary>
    LotusPads = 1,

    /// <summary>祭典石燈籠</summary>
    StoneLantern = 2,

    /// <summary>朱紅迷你鳥居</summary>
    RedTorii = 3,

    /// <summary>和風拱橋造景</summary>
    BambooBridge = 4,

    /// <summary>琉璃夜光石</summary>
    GlowingCoral = 5
}

/// <summary>列舉繁體中文顯示名稱與樣式輔助</summary>
public static class EnumDisplayHelper
{
    public static string ToDisplayName(this Campus campus) => campus switch
    {
        Campus.Jiangong => "建工校區",
        Campus.Yanchao => "燕巢校區",
        Campus.First => "第一校區",
        Campus.Nanzih => "楠梓校區",
        Campus.Cijin => "旗津校區",
        _ => campus.ToString()
    };

    public static string ToDisplayName(this VenueCategory category) => category switch
    {
        VenueCategory.Sports => "運動場地",
        VenueCategory.DiscussionRoom => "討論室",
        VenueCategory.AuditoriumClassroom => "演講廳／教室",
        _ => category.ToString()
    };

    public static string ToDisplayName(this SlotStatus status) => status switch
    {
        SlotStatus.RegistrationOpen => "開放登記期",
        SlotStatus.CompetitionActive => "限時競賽期",
        SlotStatus.Settled => "自動結算期",
        SlotStatus.CheckedIn => "已報到核銷",
        SlotStatus.NoShow => "無故放鳥",
        _ => status.ToString()
    };

    public static string ToBadgeClass(this SlotStatus status) => status switch
    {
        SlotStatus.RegistrationOpen => "bg-success",
        SlotStatus.CompetitionActive => "bg-danger",
        SlotStatus.Settled => "bg-primary",
        SlotStatus.CheckedIn => "bg-info text-dark",
        SlotStatus.NoShow => "bg-secondary",
        _ => "bg-secondary"
    };

    public static string ToDisplayName(this UserRole role) => role switch
    {
        UserRole.Student => "學生",
        UserRole.Club => "社團",
        UserRole.Admin => "場地管理員",
        _ => role.ToString()
    };

    public static string ToDisplayName(this RegistrationResult result, int? waitlistOrder = null) => result switch
    {
        RegistrationResult.Registered => "已登記參賽",
        RegistrationResult.Winner => "已中籤（正取）",
        RegistrationResult.Waitlisted => waitlistOrder.HasValue ? $"候補第 {waitlistOrder.Value} 順位" : "候補名單",
        RegistrationResult.Compensated => "陪跑補償（+100 信用幣）",
        RegistrationResult.NoShow => "放鳥失格（已扣分停權）",
        _ => result.ToString()
    };

    public static string ToBadgeClass(this RegistrationResult result) => result switch
    {
        RegistrationResult.Registered => "bg-secondary",
        RegistrationResult.Winner => "bg-success",
        RegistrationResult.Waitlisted => "bg-info text-dark",
        RegistrationResult.Compensated => "bg-warning text-dark",
        RegistrationResult.NoShow => "bg-danger",
        _ => "bg-secondary"
    };

    public static string ToDisplayName(this FishRarity rarity) => rarity switch
    {
        FishRarity.Common => "普通",
        FishRarity.Rare => "稀有",
        FishRarity.Epic => "史詩",
        FishRarity.Legendary => "傳說",
        FishRarity.Mythic => "神話",
        _ => rarity.ToString()
    };

    public static string ToBadgeClass(this FishRarity rarity) => rarity switch
    {
        FishRarity.Common => "bg-secondary",
        FishRarity.Rare => "bg-info text-dark",
        FishRarity.Epic => "bg-primary",
        FishRarity.Legendary => "bg-warning text-dark",
        FishRarity.Mythic => "bg-danger",
        _ => "bg-secondary"
    };
}
