namespace WebApp.Models.ViewModels;

/// <summary>遊戲結算後頒發新魚與魚池積分的回傳摘要</summary>
public class AwardedFishDto
{
    public int FishId { get; set; }
    public FishSpecies Species { get; set; }
    public string SpeciesName { get; set; } = string.Empty;
    public string RarityName { get; set; } = string.Empty;
    public string RarityBadgeClass { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public bool PondWasFull { get; set; }
}

public class PondFishViewModel
{
    public int Id { get; set; }
    public FishSpecies Species { get; set; }
    public string SpeciesKey { get; set; } = string.Empty;
    public string SpeciesName { get; set; } = string.Empty;
    public FishRarity Rarity { get; set; }
    public string RarityName { get; set; } = string.Empty;
    public string RarityBadgeClass { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public int Level { get; set; }
    public int MaxLevel { get; set; }
    public bool IsMaxLevel => Level >= MaxLevel;
    public int Experience { get; set; }
    public int ExpToNextLevel { get; set; }
    public int ExpPercent => IsMaxLevel || ExpToNextLevel <= 0
        ? 100
        : (int)Math.Clamp(Math.Round(Experience * 100.0 / ExpToNextLevel), 0, 100);
    public int EffectiveHunger { get; set; }
    public int SourceScore { get; set; }
    public int ReleaseRefundPoints { get; set; }
    public DateTime CaughtAt { get; set; }
    public DateTime LastFedAt { get; set; }
}

public class FoodCatalogItemViewModel
{
    public FishFoodType FoodType { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PackCost { get; set; }
    public int PackQuantity { get; set; }
    public int HungerRestore { get; set; }
    public int ExpGain { get; set; }
    public int OwnedQuantity { get; set; }
    public bool CanAfford { get; set; }
}

public class DecorationCatalogItemViewModel
{
    public PondDecorationType DecorationType { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryLabel { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Cost { get; set; }
    public bool IsOwned { get; set; }
    public bool IsEquipped { get; set; }
    public bool CanAfford { get; set; }
}

public class PondDashboardViewModel
{
    public User CurrentUser { get; set; } = null!;
    public int PondPoints { get; set; }
    public int MaxPondCapacity { get; set; }
    public int EquippedDecorationCount { get; set; }
    public int TotalFoodCount { get; set; }
    public IReadOnlyList<PondFishViewModel> Fishes { get; set; } = [];
    public IReadOnlyList<FoodCatalogItemViewModel> Foods { get; set; } = [];
    public IReadOnlyList<DecorationCatalogItemViewModel> Decorations { get; set; } = [];
    public string? AnimationEvent { get; set; }
}

public class DropFeedRequest
{
    public int FishId { get; set; }
    public FishFoodType FoodType { get; set; }
}

public class DropFeedResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public FishFoodType FoodType { get; set; }
    public int RemainingFoodQuantity { get; set; }
    public int TotalFoodCount { get; set; }
    public int LevelsGained { get; set; }
    public int HungerRestore { get; set; }
    public int ExpGain { get; set; }
    public PondFishViewModel? Fish { get; set; }
}
