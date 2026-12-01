namespace WebApp.Models;

/// <summary>場地開放租借時段與狀態機</summary>
public class VenueSlot
{
    public int Id { get; set; }

    public int VenueId { get; set; }
    public Venue? Venue { get; set; }

    /// <summary>場地借用開始時間</summary>
    public DateTime StartTime { get; set; }

    /// <summary>場地借用結束時間</summary>
    public DateTime EndTime { get; set; }

    /// <summary>登記截止時間</summary>
    public DateTime RegistrationDeadline { get; set; }

    /// <summary>撈金魚競賽開始時間</summary>
    public DateTime CompetitionStartTime { get; set; }

    /// <summary>撈金魚競賽結束時間</summary>
    public DateTime CompetitionEndTime { get; set; }

    /// <summary>每人於限時競賽期可遊玩之最大局數（1~3 局）</summary>
    public int MaxAttemptsPerUser { get; set; } = 3;

    /// <summary>時段目前生命週期狀態</summary>
    public SlotStatus Status { get; set; } = SlotStatus.RegistrationOpen;

    /// <summary>結算後正取中選者 ID</summary>
    public int? WinnerUserId { get; set; }
    public User? WinnerUser { get; set; }

    public ICollection<Registration> Registrations { get; set; } = [];
    public ICollection<GameSession> GameSessions { get; set; } = [];
}
