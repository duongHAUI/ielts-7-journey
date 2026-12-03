using Ielts.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace Ielts.Domain.Users;

public class AppUser : IdentityUser<Guid>
{
    public AppUser() => Id = Guid.CreateVersion7();

    public string DisplayName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public UserProfile? Profile { get; set; }
    public UserPreferences? Preferences { get; set; }
}

public class UserProfile : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public EnglishLevel SelfReportedLevel { get; set; } = EnglishLevel.Unknown;
    public decimal TargetBand { get; set; } = 7.0m;
    public DateOnly? ExamDate { get; set; }
    public int DailyMinutes { get; set; } = 45;
    public int StudyDaysPerWeek { get; set; } = 5;
    public List<string> SelfReportedWeaknesses { get; set; } = [];
    public string? Purpose { get; set; }

    /// <summary>profile | placement | result | roadmap | done</summary>
    public string OnboardingStep { get; set; } = "profile";
    public DateTime? OnboardingCompletedAt { get; set; }

    /// <summary>Level determined by the placement test (not an IELTS band).</summary>
    public EnglishLevel? AssessedLevel { get; set; }
}

public class UserPreferences : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    /// <summary>IANA time zone used to compute "today", streaks and display.</summary>
    public string TimeZone { get; set; } = "Asia/Ho_Chi_Minh";
    public ExplanationLanguage ExplanationLanguage { get; set; } = ExplanationLanguage.Auto;
    public bool DailyReminder { get; set; } = true;
    public TimeOnly? ReminderTime { get; set; }
    public int WeeklyGoalDays { get; set; } = 5;
    /// <summary>New vocabulary words introduced per day by the review queue.</summary>
    public int DailyNewWords { get; set; } = 10;
}
