namespace WebApp.Models;

/// <summary>學生／社團對場地時段的搶位登記紀錄</summary>
public class Registration
{
    public int Id { get; set; }

    public int VenueSlotId { get; set; }
    public VenueSlot? VenueSlot { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>登記時間</summary>
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    /// <summary>該時段最高撈金魚分數</summary>
    public int BestScore { get; set; }

    /// <summary>已使用局數</summary>
    public int AttemptsUsed { get; set; }

    /// <summary>結算結果（已登記／正取／候補／陪跑補償）</summary>
    public RegistrationResult Result { get; set; } = RegistrationResult.Registered;

    /// <summary>候補順位（第 2、3 名為候補 1、2）</summary>
    public int? WaitlistOrder { get; set; }

    /// <summary>是否已報到核銷</summary>
    public bool IsCheckedIn { get; set; }

    /// <summary>報到核銷時間</summary>
    public DateTime? CheckedInAt { get; set; }
}
