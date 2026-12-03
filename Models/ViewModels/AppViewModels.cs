using System.ComponentModel.DataAnnotations;

namespace WebApp.Models.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "請輸入學號或管理員帳號")]
    [Display(Name = "學號 / 帳號")]
    public string StudentId { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入密碼")]
    [DataType(DataType.Password)]
    [Display(Name = "密碼")]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    private string _studentId = string.Empty;
    private string _displayName = string.Empty;

    [Required(ErrorMessage = "請輸入學號／帳號")]
    [StringLength(20, MinimumLength = 4, ErrorMessage = "學號／帳號長度須為 4 至 20 碼")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "學號／帳號僅能包含英文字母、數字、底線或連字號")]
    [Display(Name = "學號／帳號")]
    public string StudentId
    {
        get => _studentId;
        set => _studentId = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = "請輸入姓名或社團名稱")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "姓名或社團名稱長度須為 2 至 50 個字元")]
    [Display(Name = "姓名／社團名稱")]
    public string DisplayName
    {
        get => _displayName;
        set => _displayName = value?.Trim() ?? string.Empty;
    }

    [AllowedValues(UserRole.Student, UserRole.Club, ErrorMessage = "請選擇學生或社團身分")]
    [Display(Name = "身分")]
    public UserRole Role { get; set; } = UserRole.Student;

    [Required(ErrorMessage = "請輸入密碼")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "密碼長度至少須為 6 碼")]
    [DataType(DataType.Password)]
    [Display(Name = "密碼")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "請再次輸入密碼")]
    [Compare(nameof(Password), ErrorMessage = "兩次輸入的密碼不一致")]
    [DataType(DataType.Password)]
    [Display(Name = "確認密碼")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class DemoAccountSwitcherViewModel
{
    public User? CurrentUser { get; set; }
    public IReadOnlyList<User> DemoUsers { get; set; } = [];
    public string ReturnUrl { get; set; } = "/";
}

public class VenueSlotCardViewModel
{
    public int SlotId { get; set; }
    public int VenueId { get; set; }
    public Campus Campus { get; set; }
    public VenueCategory Category { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string? Description { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public DateTime RegistrationDeadline { get; set; }
    public DateTime CompetitionStartTime { get; set; }
    public DateTime CompetitionEndTime { get; set; }
    public int MaxAttemptsPerUser { get; set; }
    public SlotStatus Status { get; set; }
    public int RegistrationCount { get; set; }
    public bool IsCurrentUserRegistered { get; set; }
    public int CurrentUserBestScore { get; set; }
    public int CurrentUserAttemptsUsed { get; set; }
    public RegistrationResult? CurrentUserResult { get; set; }
    public int? CurrentUserWaitlistOrder { get; set; }
    public string? WinnerDisplayName { get; set; }
}

public class VenueListViewModel
{
    public Campus? SelectedCampus { get; set; }
    public VenueCategory? SelectedCategory { get; set; }
    public SlotStatus? SelectedStatus { get; set; }
    public User? CurrentUser { get; set; }
    public IReadOnlyList<VenueSlotCardViewModel> Slots { get; set; } = [];
}

public class HomeIndexViewModel
{
    public User? CurrentUser { get; set; }
    public int TotalVenues { get; set; }
    public int OpenSlotCount { get; set; }
    public int ActiveCompetitionCount { get; set; }
    public int MyRegistrationCount { get; set; }
    public IReadOnlyList<VenueSlotCardViewModel> FeaturedSlots { get; set; } = [];
}
