using System.ComponentModel.DataAnnotations;

namespace WebApp.Models;

/// <summary>單局《金魚すくい》遊戲工作階段與防作弊驗算紀錄</summary>
public class GameSession
{
    /// <summary>後端開局核發的唯一 SessionId</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    public int UserId { get; set; }
    public User? User { get; set; }

    public int VenueSlotId { get; set; }
    public VenueSlot? VenueSlot { get; set; }

    /// <summary>開局時間（用於防作弊時長檢核）</summary>
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    /// <summary>結算送出時間</summary>
    public DateTime? EndedAt { get; set; }

    /// <summary>開局當下局外屬性快照：防刺厚紙等級</summary>
    public int PaperLevelSnapshot { get; set; }

    /// <summary>開局當下局外屬性快照：特大網框等級</summary>
    public int NetFrameLevelSnapshot { get; set; }

    /// <summary>開局當下局外屬性快照：好運招財貓等級</summary>
    public int LuckyCatLevelSnapshot { get; set; }

    /// <summary>前端回報分數</summary>
    public int ReportedScore { get; set; }

    /// <summary>後端重算驗證後分數</summary>
    public int VerifiedScore { get; set; }

    /// <summary>撈取魚種明細 JSON</summary>
    [MaxLength(4000)]
    public string? CaughtFishJson { get; set; }

    /// <summary>局內選擇之肉鴿天賦清單 JSON</summary>
    [MaxLength(1000)]
    public string? SelectedPerksJson { get; set; }

    /// <summary>是否已完成結算</summary>
    public bool IsCompleted { get; set; }

    /// <summary>是否觸發防作弊異常標記</summary>
    public bool IsSuspicious { get; set; }
}
