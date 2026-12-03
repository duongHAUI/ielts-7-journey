using Ielts.Application.Common;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Learning;
using Ielts.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Learning;

public record RoadmapLessonDto(
    Guid Id, string Slug, string Title, string Summary, Skill Skill, LessonType Type, int EstimatedMinutes,
    LessonState State, int? BestScore, bool IsRecommended);

public record RoadmapModuleDto(Guid Id, int Order, string Title, string Description, Skill Skill, IReadOnlyList<RoadmapLessonDto> Lessons);

public record RoadmapStageDto(
    Guid Id, int Order, string Code, string Title, string Subtitle, string Description, string BandLabel,
    int EstimatedHours, IReadOnlyList<string> Goals, StageState State,
    int TotalLessons, int CompletedLessons, decimal ProgressPercent, int RemainingMinutes, decimal? AverageScore,
    IReadOnlyList<RoadmapModuleDto> Modules);

public record RoadmapInfoDto(
    Guid Id, int Version, int StartStageOrder, int TargetStageOrder, IReadOnlyList<Skill> PrioritySkills,
    int DailyMinutes, int StudyDaysPerWeek, int EstimatedHours, int EstimatedWeeks, string Rationale,
    IReadOnlyList<string> Warnings, bool Confirmed, DateTime CreatedAt);

public record NextLessonDto(Guid Id, string Slug, string Title, Skill Skill, int EstimatedMinutes, string StageTitle, LessonState State);

public record RoadmapDto(
    RoadmapInfoDto? Roadmap, IReadOnlyList<RoadmapStageDto> Stages, int CurrentStageOrder,
    decimal OverallProgressPercent, NextLessonDto? NextLesson);

public class GenerateRoadmapRequest
{
    public int? DailyMinutes { get; set; }
    public int? StudyDaysPerWeek { get; set; }
    public int? StartStageOrder { get; set; }
}

public interface IRoadmapService
{
    Task<RoadmapDto> GetAsync(CancellationToken ct);
    Task<RoadmapInfoDto> GenerateAsync(GenerateRoadmapRequest req, CancellationToken ct);
    Task<RoadmapInfoDto> ConfirmAsync(CancellationToken ct);
    /// <summary>Computed state used by lessons/daily plan.</summary>
    Task<RoadmapSnapshot> SnapshotAsync(Guid userId, CancellationToken ct);
}

/// <summary>In-memory view of the roadmap with computed unlock states.</summary>
public record RoadmapSnapshot(
    UserRoadmap? Roadmap,
    IReadOnlyList<LearningStage> Stages,
    IReadOnlyDictionary<Guid, LessonProgress> Progress,
    IReadOnlyDictionary<int, StageState> StageStates,
    IReadOnlyDictionary<Guid, LessonState> LessonStates)
{
    public int CurrentStageOrder =>
        StageStates.Where(kv => kv.Value == StageState.Current).Select(kv => kv.Key).DefaultIfEmpty(Stages.Count == 0 ? 1 : Stages.Max(s => s.Order)).First();

    public IEnumerable<(Lesson Lesson, LearningModule Module, LearningStage Stage)> AllLessons() =>
        Stages.OrderBy(s => s.Order).SelectMany(s => s.Modules.OrderBy(m => m.Order)
            .SelectMany(m => m.Lessons.OrderBy(l => l.Order).Select(l => (l, m, s))));
}

public class RoadmapService(IAppDbContext db, ICurrentUser me, IUserClock userClock, TimeProvider clock) : IRoadmapService
{
    public async Task<RoadmapSnapshot> SnapshotAsync(Guid userId, CancellationToken ct)
    {
        var stages = await db.LearningStages.AsNoTracking()
            .Include(s => s.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .OrderBy(s => s.Order)
            .ToListAsync(ct);
        var roadmap = await db.UserRoadmaps.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId && r.IsActive, ct);
        var progress = await db.LessonProgress.AsNoTracking().Where(p => p.UserId == userId).ToDictionaryAsync(p => p.LessonId, ct);

        var nodes = stages.Select(s => new StageNode(s.Order,
            s.Modules.SelectMany(m => m.Lessons.Select(l => new LessonNode(l.Id, m.Order, l.Order))).ToList())).ToList();
        var (stageStates, lessonStates) = RoadmapProgression.Compute(
            nodes, progress.ToDictionary(kv => kv.Key, kv => kv.Value.Status), roadmap?.StartStageOrder ?? 1);

        return new RoadmapSnapshot(roadmap, stages, progress, stageStates, lessonStates);
    }

    public async Task<RoadmapDto> GetAsync(CancellationToken ct)
    {
        var snap = await SnapshotAsync(me.Id, ct);
        var weaknessTags = await db.UserWeaknesses.AsNoTracking()
            .Where(w => w.UserId == me.Id && w.Status != WeaknessStatus.Resolved)
            .OrderByDescending(w => w.ErrorCount).Take(10).Select(w => w.Tag).ToListAsync(ct);

        var stageDtos = snap.Stages.Select(s =>
        {
            var lessons = s.Modules.SelectMany(m => m.Lessons).ToList();
            var completed = lessons.Count(l => snap.LessonStates.GetValueOrDefault(l.Id) == LessonState.Completed);
            var remaining = lessons.Where(l => snap.LessonStates.GetValueOrDefault(l.Id) != LessonState.Completed).Sum(l => l.EstimatedMinutes);
            var scores = lessons.Select(l => snap.Progress.GetValueOrDefault(l.Id)?.BestScore).Where(x => x is not null).Select(x => (decimal)x!.Value).ToList();

            return new RoadmapStageDto(s.Id, s.Order, s.Code, s.Title, s.Subtitle, s.Description, s.BandLabel, s.EstimatedHours, s.Goals,
                snap.StageStates.GetValueOrDefault(s.Order, StageState.Locked),
                lessons.Count, completed,
                lessons.Count == 0 ? 0 : Math.Round(100m * completed / lessons.Count, 1),
                remaining,
                scores.Count == 0 ? null : Math.Round(scores.Average(), 0),
                s.Modules.OrderBy(m => m.Order).Select(m => new RoadmapModuleDto(m.Id, m.Order, m.Title, m.Description, m.Skill,
                    m.Lessons.OrderBy(l => l.Order).Select(l => new RoadmapLessonDto(
                        l.Id, l.Slug, l.Title, l.Summary, l.Skill, l.Type, l.EstimatedMinutes,
                        snap.LessonStates.GetValueOrDefault(l.Id, LessonState.Locked),
                        snap.Progress.GetValueOrDefault(l.Id)?.BestScore,
                        l.Tags.Any(weaknessTags.Contains) && snap.LessonStates.GetValueOrDefault(l.Id) != LessonState.Locked)).ToList()
                )).ToList());
        }).ToList();

        var allLessons = stageDtos.Sum(s => s.TotalLessons);
        var target = snap.Roadmap is null ? stageDtos.Count : RoadmapEngine.TargetStageFor(await TargetBandAsync(ct));
        var inScope = stageDtos.Where(s => s.Order >= (snap.Roadmap?.StartStageOrder ?? 1) && s.Order <= target).ToList();
        var scopeTotal = inScope.Sum(s => s.TotalLessons);
        var overall = scopeTotal == 0 ? 0 : Math.Round(100m * inScope.Sum(s => s.CompletedLessons) / scopeTotal, 1);

        return new RoadmapDto(
            snap.Roadmap is null ? null : await ToInfoAsync(snap.Roadmap, ct),
            stageDtos, snap.CurrentStageOrder, allLessons == 0 ? 0 : overall, NextLesson(snap));
    }

    public static NextLessonDto? NextLesson(RoadmapSnapshot snap)
    {
        // Continue an in-progress lesson first, then the first available lesson in the current stage.
        var all = snap.AllLessons().ToList();
        var pick = all.FirstOrDefault(x => snap.LessonStates.GetValueOrDefault(x.Lesson.Id) == LessonState.InProgress);
        if (pick.Lesson is null)
            pick = all.FirstOrDefault(x => x.Stage.Order == snap.CurrentStageOrder && snap.LessonStates.GetValueOrDefault(x.Lesson.Id) == LessonState.Available);
        if (pick.Lesson is null) return null;
        return new NextLessonDto(pick.Lesson.Id, pick.Lesson.Slug, pick.Lesson.Title, pick.Lesson.Skill, pick.Lesson.EstimatedMinutes,
            pick.Stage.Title, snap.LessonStates[pick.Lesson.Id]);
    }

    public async Task<RoadmapInfoDto> GenerateAsync(GenerateRoadmapRequest req, CancellationToken ct)
    {
        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == me.Id, ct) ?? throw new NotFoundException();
        if (req.DailyMinutes is { } dm)
        {
            if (dm is < 10 or > 300) throw new AppValidationException("Thời gian học mỗi ngày phải từ 10 đến 300 phút.");
            profile.DailyMinutes = dm;
        }
        if (req.StudyDaysPerWeek is { } dw)
        {
            if (dw is < 1 or > 7) throw new AppValidationException("Số ngày học mỗi tuần phải từ 1 đến 7.");
            profile.StudyDaysPerWeek = dw;
        }

        var plan = await BuildPlanAsync(profile, req.StartStageOrder, ct);
        var previous = await db.UserRoadmaps.Where(r => r.UserId == me.Id).ToListAsync(ct);
        foreach (var r in previous) r.IsActive = false;

        var roadmap = new UserRoadmap
        {
            UserId = me.Id,
            Version = previous.Count == 0 ? 1 : previous.Max(r => r.Version) + 1,
            IsActive = true,
            StartStageOrder = plan.StartStageOrder,
            PrioritySkills = plan.PrioritySkills.Select(s => s.ToString()).ToList(),
            DailyMinutes = profile.DailyMinutes,
            StudyDaysPerWeek = profile.StudyDaysPerWeek,
            EstimatedWeeks = plan.EstimatedWeeks,
            Rationale = plan.Rationale,
            // Regenerating after onboarding keeps it confirmed; during onboarding the learner confirms explicitly.
            ConfirmedAt = profile.OnboardingCompletedAt is null ? null : clock.GetUtcNow().UtcDateTime,
        };
        db.UserRoadmaps.Add(roadmap);
        if (profile.OnboardingCompletedAt is null) profile.OnboardingStep = "roadmap";

        // Today's plan must reflect the new roadmap.
        var today = await userClock.TodayAsync(me.Id, ct);
        var todayPlan = await db.DailyStudyPlans.Include(p => p.Tasks).FirstOrDefaultAsync(p => p.UserId == me.Id && p.Date == today, ct);
        if (todayPlan is not null && todayPlan.Tasks.All(t => t.Status == ProgressStatus.NotStarted))
            db.DailyStudyPlans.Remove(todayPlan);

        await db.SaveChangesAsync(ct);
        return await ToInfoAsync(roadmap, ct);
    }

    public async Task<RoadmapInfoDto> ConfirmAsync(CancellationToken ct)
    {
        var roadmap = await db.UserRoadmaps.FirstOrDefaultAsync(r => r.UserId == me.Id && r.IsActive, ct)
                      ?? throw new ConflictException("Bạn chưa có lộ trình. Hãy tạo lộ trình trước.");
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == me.Id, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        roadmap.ConfirmedAt ??= now;
        profile.OnboardingStep = "done";
        profile.OnboardingCompletedAt ??= now;
        await db.SaveChangesAsync(ct);
        return await ToInfoAsync(roadmap, ct);
    }

    internal async Task<RoadmapPlan> BuildPlanAsync(UserProfile profile, int? startOverride, CancellationToken ct)
    {
        var stages = await db.LearningStages.AsNoTracking().OrderBy(s => s.Order)
            .Select(s => new StageHours(s.Order, s.Title, s.EstimatedHours)).ToListAsync(ct);

        var placement = await db.SkillAssessments.AsNoTracking()
            .Where(a => a.UserId == profile.UserId && a.Source == AssessmentSource.Placement && a.Percent != null)
            .GroupBy(a => a.Skill)
            .Select(g => g.OrderByDescending(a => a.AssessedAt).First())
            .ToListAsync(ct);

        var today = await userClock.TodayAsync(profile.UserId, ct);
        return RoadmapEngine.Generate(new RoadmapInput(
            profile.AssessedLevel ?? profile.SelfReportedLevel,
            profile.AssessedLevel is not null,
            placement.ToDictionary(a => a.Skill, a => a.Percent!.Value),
            profile.SelfReportedWeaknesses,
            profile.DailyMinutes, profile.StudyDaysPerWeek, profile.TargetBand, profile.ExamDate, today, stages,
            startOverride));
    }

    private async Task<decimal> TargetBandAsync(CancellationToken ct) =>
        await db.UserProfiles.Where(p => p.UserId == me.Id).Select(p => p.TargetBand).FirstOrDefaultAsync(ct);

    private async Task<RoadmapInfoDto> ToInfoAsync(UserRoadmap r, CancellationToken ct)
    {
        var profile = await db.UserProfiles.AsNoTracking().FirstAsync(p => p.UserId == r.UserId, ct);
        var plan = await BuildPlanAsync(profile, r.StartStageOrder, ct);
        return new RoadmapInfoDto(r.Id, r.Version, r.StartStageOrder, plan.TargetStageOrder,
            r.PrioritySkills.Select(s => Enum.Parse<Skill>(s)).ToList(),
            r.DailyMinutes, r.StudyDaysPerWeek, plan.EstimatedHours, plan.EstimatedWeeks, r.Rationale, plan.Warnings,
            r.ConfirmedAt is not null, r.CreatedAt);
    }
}
