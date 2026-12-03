using System.ComponentModel.DataAnnotations;
using Ielts.Application.Common;
using Ielts.Domain.Common;
using Ielts.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Users;

public record ProfileDto(
    Guid UserId,
    string Email,
    string DisplayName,
    EnglishLevel SelfReportedLevel,
    EnglishLevel? AssessedLevel,
    decimal TargetBand,
    DateOnly? ExamDate,
    int DailyMinutes,
    int StudyDaysPerWeek,
    IReadOnlyList<string> SelfReportedWeaknesses,
    string? Purpose,
    string OnboardingStep,
    bool OnboardingCompleted,
    PreferencesDto Preferences,
    DateTime CreatedAt);

public record PreferencesDto(
    string TimeZone,
    ExplanationLanguage ExplanationLanguage,
    bool DailyReminder,
    TimeOnly? ReminderTime,
    int WeeklyGoalDays);

public class UpdateProfileRequest
{
    [StringLength(80, MinimumLength = 1)] public string? DisplayName { get; set; }
    public EnglishLevel? SelfReportedLevel { get; set; }
    [Range(4.0, 9.0)] public decimal? TargetBand { get; set; }
    public DateOnly? ExamDate { get; set; }
    public bool ClearExamDate { get; set; }
    [Range(10, 300)] public int? DailyMinutes { get; set; }
    [Range(1, 7)] public int? StudyDaysPerWeek { get; set; }
    [MaxLength(10)] public List<string>? SelfReportedWeaknesses { get; set; }
    [StringLength(200)] public string? Purpose { get; set; }
}

public class UpdatePreferencesRequest
{
    [StringLength(64)] public string? TimeZone { get; set; }
    public ExplanationLanguage? ExplanationLanguage { get; set; }
    public bool? DailyReminder { get; set; }
    public TimeOnly? ReminderTime { get; set; }
    [Range(1, 7)] public int? WeeklyGoalDays { get; set; }
}

public interface IProfileService
{
    Task<ProfileDto> GetAsync(CancellationToken ct);
    Task<ProfileDto> GetForUserAsync(Guid userId, CancellationToken ct);
    Task<ProfileDto> UpdateAsync(UpdateProfileRequest req, CancellationToken ct);
    Task<ProfileDto> UpdatePreferencesAsync(UpdatePreferencesRequest req, CancellationToken ct);
    Task EnsureCreatedAsync(Guid userId, CancellationToken ct);
}

public class ProfileService(IAppDbContext db, ICurrentUser me) : IProfileService
{
    public static readonly string[] AllowedWeaknesses =
        ["vocabulary", "grammar", "listening", "reading", "writing", "speaking", "pronunciation"];

    public async Task<ProfileDto> GetAsync(CancellationToken ct)
    {
        var user = await LoadAsync(me.Id, ct);
        return ToDto(user);
    }

    public async Task<ProfileDto> GetForUserAsync(Guid userId, CancellationToken ct) =>
        ToDto(await LoadAsync(userId, ct));

    public async Task<ProfileDto> UpdateAsync(UpdateProfileRequest r, CancellationToken ct)
    {
        var user = await LoadAsync(me.Id, ct);
        var p = user.Profile!;

        if (r.DisplayName is not null) user.DisplayName = r.DisplayName.Trim();
        if (r.SelfReportedLevel is not null) p.SelfReportedLevel = r.SelfReportedLevel.Value;
        if (r.TargetBand is not null)
        {
            if (r.TargetBand.Value * 2 % 1 != 0)
                throw new AppValidationException("Band mục tiêu phải là bội số của 0.5.");
            p.TargetBand = r.TargetBand.Value;
        }
        if (r.ClearExamDate) p.ExamDate = null;
        else if (r.ExamDate is not null)
        {
            if (r.ExamDate.Value < DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)))
                throw new AppValidationException("Ngày thi không được ở quá khứ.");
            p.ExamDate = r.ExamDate;
        }
        if (r.DailyMinutes is not null) p.DailyMinutes = r.DailyMinutes.Value;
        if (r.StudyDaysPerWeek is not null) p.StudyDaysPerWeek = r.StudyDaysPerWeek.Value;
        if (r.SelfReportedWeaknesses is not null)
            p.SelfReportedWeaknesses = r.SelfReportedWeaknesses
                .Select(w => w.Trim().ToLowerInvariant())
                .Where(AllowedWeaknesses.Contains)
                .Distinct().ToList();
        if (r.Purpose is not null) p.Purpose = string.IsNullOrWhiteSpace(r.Purpose) ? null : r.Purpose.Trim();

        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    public async Task<ProfileDto> UpdatePreferencesAsync(UpdatePreferencesRequest r, CancellationToken ct)
    {
        var user = await LoadAsync(me.Id, ct);
        var pref = user.Preferences!;
        if (r.TimeZone is not null)
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(r.TimeZone, out _))
                throw new AppValidationException("Múi giờ không hợp lệ.");
            pref.TimeZone = r.TimeZone;
        }
        if (r.ExplanationLanguage is not null) pref.ExplanationLanguage = r.ExplanationLanguage.Value;
        if (r.DailyReminder is not null) pref.DailyReminder = r.DailyReminder.Value;
        if (r.ReminderTime is not null) pref.ReminderTime = r.ReminderTime;
        if (r.WeeklyGoalDays is not null) pref.WeeklyGoalDays = r.WeeklyGoalDays.Value;
        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    public async Task EnsureCreatedAsync(Guid userId, CancellationToken ct)
    {
        if (!await db.UserProfiles.AnyAsync(x => x.UserId == userId, ct))
            db.UserProfiles.Add(new UserProfile { UserId = userId });
        if (!await db.UserPreferences.AnyAsync(x => x.UserId == userId, ct))
            db.UserPreferences.Add(new UserPreferences { UserId = userId });
        await db.SaveChangesAsync(ct);
    }

    private async Task<AppUser> LoadAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users
            .Include(u => u.Profile)
            .Include(u => u.Preferences)
            .FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        if (user.Profile is null || user.Preferences is null)
        {
            await EnsureCreatedAsync(userId, ct);
            return await LoadAsync(userId, ct);
        }
        return user;
    }

    private static ProfileDto ToDto(AppUser u)
    {
        var p = u.Profile!;
        var pr = u.Preferences!;
        return new ProfileDto(
            u.Id, u.Email ?? "", u.DisplayName,
            p.SelfReportedLevel, p.AssessedLevel, p.TargetBand, p.ExamDate,
            p.DailyMinutes, p.StudyDaysPerWeek, p.SelfReportedWeaknesses, p.Purpose,
            p.OnboardingStep, p.OnboardingCompletedAt is not null,
            new PreferencesDto(pr.TimeZone, pr.ExplanationLanguage, pr.DailyReminder, pr.ReminderTime, pr.WeeklyGoalDays),
            u.CreatedAt);
    }
}
