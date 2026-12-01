namespace WebApp.Models;

/// <summary>使用者局外強化裝備等級</summary>
public class UserUpgrade
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>裝備強化類型</summary>
    public UpgradeType UpgradeType { get; set; }

    /// <summary>目前強化等級（0 起跳）</summary>
    public int Level { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
