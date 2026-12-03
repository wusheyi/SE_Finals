using System.ComponentModel.DataAnnotations;

namespace WebApp.Models;

/// <summary>學生個人魚池中的觀賞魚（由撈金魚單局積分頒發）</summary>
public class PondFish
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>來源遊戲工作階段（可追溯該魚由哪一局獲得，種子資料為 null）</summary>
    public Guid? SourceGameSessionId { get; set; }
    public GameSession? SourceGameSession { get; set; }

    /// <summary>魚隻品種</summary>
    public FishSpecies Species { get; set; }

    /// <summary>玩家自訂暱稱</summary>
    [Required]
    [MaxLength(30)]
    public string Nickname { get; set; } = string.Empty;

    /// <summary>成長等級（1～10）</summary>
    public int Level { get; set; } = 1;

    /// <summary>目前等級累積成長經驗</summary>
    public int Experience { get; set; }

    /// <summary>上次餵食後紀錄之飽食度（0～100）</summary>
    public int Hunger { get; set; } = 80;

    /// <summary>獲得該魚當局的驗證分數</summary>
    public int SourceScore { get; set; }

    public DateTime CaughtAt { get; set; } = DateTime.UtcNow;

    public DateTime LastFedAt { get; set; } = DateTime.UtcNow;

    /// <summary>上次飽食度結算時間（區分在線掛網每分鐘 -1 與離線每小時 -5，防重算與防多分頁重複扣）</summary>
    public DateTime HungerUpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>學生持有的魚飼料庫存</summary>
public class UserFoodInventory
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public FishFoodType FoodType { get; set; }

    public int Quantity { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>學生已購買與擺放的魚池裝飾品</summary>
public class UserPondDecoration
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public PondDecorationType DecorationType { get; set; }

    /// <summary>是否已擺放於個人魚池畫面中</summary>
    public bool IsEquipped { get; set; } = true;

    public DateTime PurchasedAt { get; set; } = DateTime.UtcNow;
}
