using System.ComponentModel.DataAnnotations;

namespace WebApp.Models;

/// <summary>高科大校園場地</summary>
public class Venue
{
    public int Id { get; set; }

    /// <summary>所屬校區</summary>
    public Campus Campus { get; set; }

    /// <summary>場地類型</summary>
    public VenueCategory Category { get; set; }

    /// <summary>場地名稱</summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>大樓與樓層位置</summary>
    [Required]
    [MaxLength(100)]
    public string Location { get; set; } = string.Empty;

    /// <summary>容納人數</summary>
    public int Capacity { get; set; }

    /// <summary>場地簡介與設備說明</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>是否啟用開放租借</summary>
    public bool IsActive { get; set; } = true;

    public ICollection<VenueSlot> Slots { get; set; } = [];
}
