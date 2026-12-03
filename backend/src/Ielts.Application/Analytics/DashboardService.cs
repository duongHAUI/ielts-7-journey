using Ielts.Application.Common;
using Ielts.Application.Learning;
using Ielts.Application.Onboarding;
using Ielts.Application.Tests;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Analytics;

public record SkillOverviewDto(
    Skill Skill, decimal? LatestBand, decimal? LatestPercent, string? LatestSource, DateTime? AssessedAt,
    decimal? Trend, decimal TargetBand, NextLessonDto? NextLesson, bool Assessed);

public record StreakDayDto(DateOnly Date, int Minutes, bool Studied);

public record StreakDto(int Current, int Longest, int WeekGoalDays, int StudiedThisWeek, IReadOnlyList<StreakDayDto> Days);

public record WeaknessDto(string Tag, string Label, Skill Skill, int ErrorCount, WeaknessStatus Status, DateTime LastSeenAt, LessonRefDto? Lesson);

public record DashboardDto(
    string DisplayName,
    decimal TargetBand,
    DateOnly? ExamDate,
    int? DaysToExam,
    EnglishLevel CurrentLevel,
    string CurrentLevelLabel,
    string CurrentStageTitle,
    int CurrentStageOrder,
    decimal OverallProgressPercent,
    decimal? EstimatedOverallBand,
    string? EstimatedOverallSource,
    int DaysStudied,
    int TotalMinutes,
    NextLessonDto? ContinueLesson,
    IReadOnlyList<SkillOverviewDto> Skills,
    DailyPlanDto TodayPlan,
    IReadOnlyList<WeaknessDto> Weaknesses,
    IReadOnlyList<Skill> PrioritySkills,
    StreakDto Streak);

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(CancellationToken ct);
    Task<StreakDto> StreakAsync(Guid userId, int days, CancellationToken ct);
}

public class DashboardService(
    IAppDbContext db,
    ICurrentUser me,
    IRoadmapService roadmaps,
    IDailyPlanService plans,
    ILessonRecommender recommender,
    IUserClock userClock) : IDashboardService
{
    public async Task<DashboardDto> GetAsync(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Profile).Include(u => u.Preferences)
            .FirstAsync(u => u.Id == me.Id, ct);
        var profile = user.Profile!;
        var roadmap = await roadmaps.GetAsync(ct);
        var snap = await roadmaps.SnapshotAsync(me.Id, ct);
        var today = await userClock.TodayAsync(me.Id, ct);

        var plan = await plans.GetTodayAsync(ct);
        var streak = await StreakAsync(me.Id, 28, ct);

        var sessions = db.StudySessions.AsNoTracking().Where(s => s.UserId == me.Id);
        var totalSeconds = await sessions.SumAsync(s => (long?)s.DurationSeconds, ct) ?? 0;
        var daysStudied = await sessions.Where(s => s.DurationSeconds >= 60).Select(s => s.LocalDate).Distinct().CountAsync(ct);

        // Skill overview from assessment history (append-only); trend = latest vs previous band/percent.
        var history = await db.SkillAssessments.AsNoTracking()
            .Where(a => a.UserId == me.Id && TestScorer.IeltsSkills.Contains(a.Skill))
            .OrderByDescending(a => a.AssessedAt)
            .ToListAsync(ct);

        var skills = TestScorer.IeltsSkills.Select(skill =>
        {
            var list = history.Where(h => h.Skill == skill).ToList();
            var withBand = list.Where(h => h.Band is not null).ToList();
            var latest = withBand.FirstOrDefault() ?? list.FirstOrDefault();
            decimal? trend = null;
            if (withBand.Count >= 2) trend = withBand[0].Band - withBand[1].Band;
            var next = snap.AllLessons()
                .Where(x => x.Lesson.Skill == skill && snap.LessonStates.GetValueOrDefault(x.Lesson.Id) is LessonState.Available or LessonState.InProgress)
                .Select(x => new NextLessonDto(x.Lesson.Id, x.Lesson.Slug, x.Lesson.Title, x.Lesson.Skill, x.Lesson.EstimatedMinutes, x.Stage.Title, snap.LessonStates[x.Lesson.Id]))
                .FirstOrDefault();
            return new SkillOverviewDto(skill, latest?.Band, latest?.Percent, latest?.Source.ToString(), latest?.AssessedAt,
                trend, profile.TargetBand, next, latest is not null);
        }).ToList();

        // Estimated overall only from real band data across all four skills.
        var bands = skills.Where(s => s.LatestBand is not null).Select(s => s.LatestBand!.Value).ToList();
        decimal? estimated = bands.Count == 4 ? BandMath.RoundOverall(bands) : null;

        var weaknessRows = await db.UserWeaknesses.AsNoTracking()
            .Where(w => w.UserId == me.Id && w.Status != WeaknessStatus.Resolved)
            .OrderByDescending(w => w.ErrorCount).ThenByDescending(w => w.LastSeenAt)
            .Take(5).ToListAsync(ct);
        var weaknesses = new List<WeaknessDto>();
        foreach (var w in weaknessRows)
        {
            var lesson = (await recommender.ForTagsAsync([w.Tag], 1, ct)).FirstOrDefault();
            weaknesses.Add(new WeaknessDto(w.Tag, w.Label, w.Skill, w.ErrorCount, w.Status, w.LastSeenAt, lesson));
        }

        var level = profile.AssessedLevel ?? profile.SelfReportedLevel;
        var currentStage = roadmap.Stages.FirstOrDefault(s => s.Order == roadmap.CurrentStageOrder);

        return new DashboardDto(
            user.DisplayName, profile.TargetBand, profile.ExamDate,
            profile.ExamDate is { } d ? Math.Max(0, d.DayNumber - today.DayNumber) : null,
            level, OnboardingService.LevelVi(level),
            currentStage?.Title ?? "", roadmap.CurrentStageOrder,
            roadmap.OverallProgressPercent,
            estimated, estimated is null ? null : "Trung bình band gần nhất của 4 kỹ năng",
            daysStudied, (int)(totalSeconds / 60),
            roadmap.NextLesson, skills, plan, weaknesses,
            roadmap.Roadmap?.PrioritySkills ?? [],
            streak);
    }

    public async Task<StreakDto> StreakAsync(Guid userId, int days, CancellationToken ct)
    {
        var today = await userClock.TodayAsync(userId, ct);
        var from = today.AddDays(-Math.Max(days, 7) - 400); // enough history for "longest"
        var perDay = await db.StudySessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.LocalDate >= from)
            .GroupBy(s => s.LocalDate)
            .Select(g => new { Date = g.Key, Seconds = g.Sum(s => s.DurationSeconds) })
            .ToListAsync(ct);
        var minutes = perDay.ToDictionary(x => x.Date, x => x.Seconds / 60);
        var goal = await db.UserPreferences.Where(p => p.UserId == userId).Select(p => p.WeeklyGoalDays).FirstOrDefaultAsync(ct);
        return StreakCalculator.Compute(minutes, today, days, goal == 0 ? 5 : goal);
    }
}

/// <summary>Pure streak computation (unit-tested). A day counts when the learner studied ≥ 1 minute.</summary>
public static class StreakCalculator
{
    public static StreakDto Compute(IReadOnlyDictionary<DateOnly, int> minutesPerDay, DateOnly today, int windowDays, int weekGoalDays)
    {
        bool Studied(DateOnly d) => minutesPerDay.GetValueOrDefault(d) >= 1;

        // Current streak: counting back from today; if today has no study yet, start from yesterday.
        var cursor = Studied(today) ? today : today.AddDays(-1);
        var current = 0;
        while (Studied(cursor)) { current++; cursor = cursor.AddDays(-1); }

        var longest = 0;
        var run = 0;
        foreach (var d in minutesPerDay.Keys.Where(Studied).Order())
        {
            run = minutesPerDay.ContainsKey(d.AddDays(-1)) && Studied(d.AddDays(-1)) ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }

        // ISO week (Monday start).
        var offset = ((int)today.DayOfWeek + 6) % 7;
        var monday = today.AddDays(-offset);
        var studiedThisWeek = Enumerable.Range(0, offset + 1).Count(i => Studied(monday.AddDays(i)));

        var days = Enumerable.Range(0, windowDays).Select(i => today.AddDays(-(windowDays - 1) + i))
            .Select(d => new StreakDayDto(d, minutesPerDay.GetValueOrDefault(d), Studied(d))).ToList();

        return new StreakDto(current, Math.Max(longest, current), weekGoalDays, studiedThisWeek, days);
    }
}
