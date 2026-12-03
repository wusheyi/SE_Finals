using System.ComponentModel.DataAnnotations;

namespace WebApp.Models;

/// <summary>系統使用者（學生、社團或場地管理員）</summary>
public class User
{
    public int Id { get; set; }

    /// <summary>學號或管理員帳號（例如 C112156001、ADMIN001）</summary>
    [Required]
    [MaxLength(20)]
    public string StudentId { get; set; } = string.Empty;

    /// <summary>顯示姓名</summary>
    [Required]
    [MaxLength(50)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>密碼雜湊值</summary>
    [Required]
    [MaxLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>帳號角色</summary>
    public UserRole Role { get; set; } = UserRole.Student;

    /// <summary>校園信用幣（局外強化貨幣）</summary>
    public int CampusCoins { get; set; }

    /// <summary>魚池養魚積分（由撈金魚單局成績累積，可用於購買飼料與魚池裝飾）</summary>
    public int PondPoints { get; set; }

    /// <summary>校園信用積分（預設 100，放鳥會扣分）</summary>
    public int CreditScore { get; set; } = 100;

    /// <summary>停權截止時間（若為 null 或已過期代表正常可登記）</summary>
    public DateTime? SuspendedUntil { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Registration> Registrations { get; set; } = [];
    public ICollection<UserUpgrade> Upgrades { get; set; } = [];
    public ICollection<GameSession> GameSessions { get; set; } = [];
    public ICollection<PondFish> PondFishes { get; set; } = [];
    public ICollection<UserFoodInventory> FoodInventories { get; set; } = [];
    public ICollection<UserPondDecoration> PondDecorations { get; set; } = [];
}
