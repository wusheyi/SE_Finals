using System.ComponentModel.DataAnnotations;

namespace WebApp.Models.ViewModels;

public class CreateVenueViewModel
{
    [Required(ErrorMessage = "請選擇校區")]
    [Display(Name = "所屬校區")]
    public Campus Campus { get; set; } = Campus.Jiangong;

    [Required(ErrorMessage = "請選擇場地類型")]
    [Display(Name = "場地類型")]
    public VenueCategory Category { get; set; } = VenueCategory.Sports;

    [Required(ErrorMessage = "請輸入場地名稱")]
    [MaxLength(100)]
    [Display(Name = "場地名稱")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入大樓與樓層位置")]
    [MaxLength(100)]
    [Display(Name = "位置")]
    public string Location { get; set; } = string.Empty;

    [Range(1, 1000, ErrorMessage = "容納人數須介於 1 至 1000 人")]
    [Display(Name = "容納人數")]
    public int Capacity { get; set; } = 10;

    [MaxLength(500)]
    [Display(Name = "場地簡介")]
    public string? Description { get; set; }
}

public class CreateSlotViewModel
{
    [Required(ErrorMessage = "請選擇場地")]
    [Display(Name = "選擇場地")]
    public int VenueId { get; set; }

    [Required(ErrorMessage = "請選擇借用日期")]
    [DataType(DataType.Date)]
    [Display(Name = "借用日期")]
    public DateTime Date { get; set; } = DateTime.Today.AddDays(2);

    [Range(6, 22, ErrorMessage = "開始小時須介於 6 至 22")]
    [Display(Name = "開始小時")]
    public int StartHour { get; set; } = 18;

    [Range(1, 6, ErrorMessage = "借用時數須介於 1 至 6 小時")]
    [Display(Name = "借用時數（小時）")]
    public int DurationHours { get; set; } = 2;

    [Range(1, 3, ErrorMessage = "每人局數上限須介於 1 至 3 局")]
    [Display(Name = "每人競賽局數上限")]
    public int MaxAttemptsPerUser { get; set; } = 3;

    [Display(Name = "初始狀態")]
    public SlotStatus InitialStatus { get; set; } = SlotStatus.RegistrationOpen;
}

public class AdminSlotRowViewModel
{
    public int SlotId { get; set; }
    public Campus Campus { get; set; }
    public VenueCategory Category { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public SlotStatus Status { get; set; }
    public int RegistrationCount { get; set; }
    public int ParticipantCount { get; set; }
    public int? WinnerUserId { get; set; }
    public string? WinnerDisplayName { get; set; }
    public string? WinnerStudentId { get; set; }
    public int WinnerBestScore { get; set; }
    public int WaitlistCount { get; set; }
    public string? NextWaitlistDisplayName { get; set; }
    public int CompensatedCount { get; set; }
}

public class AdminDashboardViewModel
{
    public int TotalVenues { get; set; }
    public int TotalSlots { get; set; }
    public int OpenSlotsCount { get; set; }
    public int CompetitionSlotsCount { get; set; }
    public int SettledOrCheckedInCount { get; set; }
    public int SuspendedStudentCount { get; set; }

    public IReadOnlyList<Venue> Venues { get; set; } = [];
    public IReadOnlyList<AdminSlotRowViewModel> Slots { get; set; } = [];
    public IReadOnlyList<User> Students { get; set; } = [];

    public CreateVenueViewModel NewVenue { get; set; } = new();
    public CreateSlotViewModel NewSlot { get; set; } = new();
}
