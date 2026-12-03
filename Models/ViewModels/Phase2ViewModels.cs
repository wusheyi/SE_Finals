namespace WebApp.Models.ViewModels;

public class UpgradeItemViewModel
{
    public UpgradeType UpgradeType { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int CurrentLevel { get; set; }
    public int MaxLevel { get; set; }
    public string CurrentStatText { get; set; } = string.Empty;
    public string? NextStatText { get; set; }
    public int? NextCost { get; set; }
    public bool CanAfford { get; set; }
    public bool IsMaxLevel => CurrentLevel >= MaxLevel;
}

public class ShopViewModel
{
    public User CurrentUser { get; set; } = null!;
    public IReadOnlyList<UpgradeItemViewModel> Upgrades { get; set; } = [];
}

public class PlayerStatsDto
{
    public int PaperLevel { get; set; }
    public int NetFrameLevel { get; set; }
    public int LuckyCatLevel { get; set; }
    public decimal PufferStunSeconds { get; set; }
    public int ScoopRadius { get; set; }
    public int LuckBonusPercent { get; set; }
}

public class LeaderboardEntryViewModel
{
    public int Rank { get; set; }
    public int UserId { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int BestScore { get; set; }
    public int AttemptsUsed { get; set; }
    public bool IsCurrentUser { get; set; }
    public RegistrationResult Result { get; set; }
    public int? WaitlistOrder { get; set; }
    public bool IsCheckedIn { get; set; }
    public string ProjectedOutcome { get; set; } = string.Empty;
}

public class GamePlayViewModel
{
    public User CurrentUser { get; set; } = null!;
    public VenueSlot Slot { get; set; } = null!;
    public Registration? Registration { get; set; }
    public PlayerStatsDto PlayerStats { get; set; } = new();
    public bool CanStartGame { get; set; }
    public string? DisabledReason { get; set; }
    public IReadOnlyList<LeaderboardEntryViewModel> Leaderboard { get; set; } = [];
}

public class LeaderboardPageViewModel
{
    public User? CurrentUser { get; set; }
    public VenueSlot Slot { get; set; } = null!;
    public bool IsCurrentUserRegistered { get; set; }
    public IReadOnlyList<LeaderboardEntryViewModel> Entries { get; set; } = [];
}

public class StartSessionRequest
{
    public int SlotId { get; set; }
}

public class StartSessionResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public Guid SessionId { get; set; }
    public int DurationSeconds { get; set; }
    public int PerkIntervalSeconds { get; set; }
    public int AttemptsUsed { get; set; }
    public int MaxAttempts { get; set; }
    public PlayerStatsDto? Stats { get; set; }
}

public class ScoringFishBreakdown
{
    public int Red { get; set; }
    public int Ranchu { get; set; }
    public int Koi { get; set; }
}

public class CaughtFishBreakdown : ScoringFishBreakdown
{
    public int PufferHits { get; set; }

    // 魚種總數中，選取孤注一擲後撈獲的子集。
    public ScoringFishBreakdown? DoubledFish { get; set; }
}

public class SubmitResultRequest
{
    public Guid SessionId { get; set; }
    public int ReportedScore { get; set; }
    public double PlayedSeconds { get; set; }
    public string EndReason { get; set; } = "time_up";
    public CaughtFishBreakdown CaughtFish { get; set; } = new();
    public List<string> SelectedPerks { get; set; } = [];
}

public class SubmitResultResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsSuspicious { get; set; }
    public int VerifiedScore { get; set; }
    public int BestScore { get; set; }
    public bool IsNewRecord { get; set; }
    public int AttemptsUsed { get; set; }
    public int MaxAttempts { get; set; }
    public int PondPointsEarned { get; set; }
    public int TotalPondPoints { get; set; }
    public AwardedFishDto? AwardedFish { get; set; }
    public IReadOnlyList<LeaderboardEntryViewModel> Leaderboard { get; set; } = [];
}
