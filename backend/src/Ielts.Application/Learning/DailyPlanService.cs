using Ielts.Application.Common;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Learning;

public record PlanLessonCandidate(Guid Id, string Slug, string Title, Skill Skill, int Minutes, int StageOrder, int ModuleOrder, int Order, IReadOnlyList<string> Tags);

public record PlanReviewCandidate(PlanLessonCandidate Lesson, string Reason);

public record PlanInput(
    int DailyMinutes,
    IReadOnlyList<Skill> PrioritySkills,
    IReadOnlyList<PlanReviewCandidate> Reviews,
    IReadOnlyList<PlanLessonCandidate> Available,
    int VocabularyDue,
    bool VocabularyAvailable,
    bool WritingAvailable,
    bool SpeakingAvailable,
    int CurrentStageOrder);

public record PlannedTask(Skill Skill, string Title, string Reason, int Minutes, string TargetType, Guid? LessonId, string? TargetUrl);

/// <summary>Pure daily plan builder (unit-tested).</summary>
public static class DailyPlanBuilder
{
    public const int MaxLessons = 4;

    public static List<PlannedTask> Build(PlanInput input)
    {
        var budget = Math.Max(10, input.DailyMinutes);
        var tasks = new List<PlannedTask>();
        var used = new HashSet<Guid>();

        if (input.VocabularyAvailable)
        {
            var m = Math.Clamp(budget / 6, 5, 15);
            tasks.Add(input.VocabularyDue > 0
                ? new PlannedTask(Skill.Vocabulary, $"Ôn {input.VocabularyDue} từ vựng đến hạn", "Ôn đúng lúc giúp ghi nhớ lâu (spaced repetition).", m, "vocabulary-review", null, "/vocabulary/review")
                : new PlannedTask(Skill.Vocabulary, "Học từ vựng mới", "Mỗi ngày một ít từ mới giúp bạn hiểu bài nghe/đọc tốt hơn.", m, "vocabulary-review", null, "/vocabulary"));
            budget -= m;
        }

        // At most one review lesson per day so new progress continues.
        var review = input.Reviews.FirstOrDefault();
        if (review is not null && budget >= Math.Min(review.Lesson.Minutes, 10))
        {
            tasks.Add(LessonTask(review.Lesson, review.Reason));
            used.Add(review.Lesson.Id);
            budget -= review.Lesson.Minutes;
        }

        // Practice tasks for skills that need production practice (from Pre-IELTS on).
        var practiceReserve = 0;
        var wantWriting = input.WritingAvailable && input.CurrentStageOrder >= 3 && (input.PrioritySkills.Contains(Skill.Writing) || input.DailyMinutes >= 45);
        var wantSpeaking = input.SpeakingAvailable && input.CurrentStageOrder >= 2 && (input.PrioritySkills.Contains(Skill.Speaking) || input.DailyMinutes >= 30);
        if (wantWriting) practiceReserve += 15;
        if (wantSpeaking) practiceReserve += 10;

        var ordered = input.Available
            .Where(l => !used.Contains(l.Id))
            .OrderBy(l => input.PrioritySkills.Contains(l.Skill) ? 0 : 1)
            .ThenBy(l => l.StageOrder).ThenBy(l => l.ModuleOrder).ThenBy(l => l.Order)
            .ToList();

        var perSkill = new Dictionary<Skill, int>();
        var lessons = 0;
        foreach (var l in ordered)
        {
            if (lessons >= MaxLessons) break;
            if (budget - practiceReserve < Math.Max(5, (int)(l.Minutes * 0.6))) break;
            if (perSkill.GetValueOrDefault(l.Skill) >= 2) continue; // keep the day varied
            tasks.Add(LessonTask(l, input.PrioritySkills.Contains(l.Skill)
                ? $"Bài tiếp theo – {RoadmapEngine.SkillVi(l.Skill)} là kỹ năng bạn đang ưu tiên."
                : "Bài tiếp theo trong lộ trình của bạn."));
            perSkill[l.Skill] = perSkill.GetValueOrDefault(l.Skill) + 1;
            budget -= l.Minutes;
            lessons++;
        }

        if (wantWriting && budget >= 10)
        {
            var m = Math.Min(20, budget);
            tasks.Add(new PlannedTask(Skill.Writing, "Luyện viết với AI Writing Coach", "Viết thường xuyên và đọc nhận xét là cách nhanh nhất để tiến bộ Writing.", m, "writing", null, "/writing"));
            budget -= m;
        }
        if (wantSpeaking && budget >= 5)
        {
            var m = Math.Min(10, budget);
            tasks.Add(new PlannedTask(Skill.Speaking, "Luyện nói với AI Speaking Partner", "Nói mỗi ngày vài phút giúp bạn tự tin và trôi chảy hơn.", m, "speaking", null, "/speaking"));
        }

        return tasks;
    }

    private static PlannedTask LessonTask(PlanLessonCandidate l, string reason) =>
        new(l.Skill, l.Title, reason, l.Minutes, "lesson", l.Id, $"/lessons/{l.Slug}");
}

public record DailyTaskDto(Guid Id, int Order, Skill Skill, string Title, string Reason, int Minutes, ProgressStatus Status, string TargetType, Guid? LessonId, string? TargetUrl);

public record DailyPlanDto(Guid Id, DateOnly Date, int TotalMinutes, int CompletedMinutes, int CompletedTasks, IReadOnlyList<DailyTaskDto> Tasks);

public interface IDailyPlanService
{
    Task<DailyPlanDto> GetTodayAsync(CancellationToken ct);
    Task<DailyPlanDto> RegenerateTodayAsync(CancellationToken ct);
    Task<DailyPlanDto> UpdateTaskStatusAsync(Guid taskId, ProgressStatus status, CancellationToken ct);
    Task MarkLessonAsync(Guid userId, Guid lessonId, ProgressStatus status, CancellationToken ct);
    Task MarkTargetAsync(Guid userId, string targetType, ProgressStatus status, CancellationToken ct);
}

public class DailyPlanService(IAppDbContext db, ICurrentUser me, IUserClock userClock, IRoadmapService roadmaps) : IDailyPlanService
{
    public async Task<DailyPlanDto> GetTodayAsync(CancellationToken ct)
    {
        var today = await userClock.TodayAsync(me.Id, ct);
        var plan = await db.DailyStudyPlans.AsNoTracking().Include(p => p.Tasks)
            .FirstOrDefaultAsync(p => p.UserId == me.Id && p.Date == today, ct);
        return ToDto(plan ?? await CreateAsync(today, ct));
    }

    public async Task<DailyPlanDto> RegenerateTodayAsync(CancellationToken ct)
    {
        var today = await userClock.TodayAsync(me.Id, ct);
        var existing = await db.DailyStudyPlans.Include(p => p.Tasks).FirstOrDefaultAsync(p => p.UserId == me.Id && p.Date == today, ct);
        if (existing is not null)
        {
            // Keep finished work; rebuild the rest.
            var keep = existing.Tasks.Where(t => t.Status is ProgressStatus.Completed).ToList();
            db.DailyStudyTasks.RemoveRange(existing.Tasks.Except(keep));
            await db.SaveChangesAsync(ct);
            var fresh = await BuildTasksAsync(ct);
            var order = keep.Count;
            foreach (var t in fresh.Where(f => f.LessonId is null || keep.All(k => k.LessonId != f.LessonId)))
                existing.Tasks.Add(ToEntity(t, ++order));
            existing.TotalMinutes = existing.Tasks.Sum(t => t.Minutes);
            await db.SaveChangesAsync(ct);
            return ToDto(existing);
        }
        return ToDto(await CreateAsync(today, ct));
    }

    public async Task<DailyPlanDto> UpdateTaskStatusAsync(Guid taskId, ProgressStatus status, CancellationToken ct)
    {
        var task = await db.DailyStudyTasks.Include(t => t.Plan).ThenInclude(p => p!.Tasks)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.Plan!.UserId == me.Id, ct)
            ?? throw new NotFoundException("Không tìm thấy nhiệm vụ.");
        if (task.TargetType == "lesson" && status == ProgressStatus.Completed)
            throw new AppValidationException("Nhiệm vụ bài học sẽ tự hoàn thành khi bạn làm xong bài.");
        task.Status = status;
        await db.SaveChangesAsync(ct);
        return ToDto(task.Plan!);
    }

    public async Task MarkLessonAsync(Guid userId, Guid lessonId, ProgressStatus status, CancellationToken ct)
    {
        var today = await userClock.TodayAsync(userId, ct);
        var tasks = await db.DailyStudyTasks
            .Where(t => t.LessonId == lessonId && t.Plan!.UserId == userId && t.Plan.Date == today)
            .ToListAsync(ct);
        foreach (var t in tasks)
            if (t.Status != ProgressStatus.Completed) t.Status = status;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkTargetAsync(Guid userId, string targetType, ProgressStatus status, CancellationToken ct)
    {
        var today = await userClock.TodayAsync(userId, ct);
        var tasks = await db.DailyStudyTasks
            .Where(t => t.TargetType == targetType && t.Plan!.UserId == userId && t.Plan.Date == today && t.Status != ProgressStatus.Completed)
            .ToListAsync(ct);
        foreach (var t in tasks) t.Status = status;
        await db.SaveChangesAsync(ct);
    }

    private async Task<DailyStudyPlan> CreateAsync(DateOnly today, CancellationToken ct)
    {
        var tasks = await BuildTasksAsync(ct);
        var plan = new DailyStudyPlan
        {
            UserId = me.Id,
            Date = today,
            TotalMinutes = tasks.Sum(t => t.Minutes),
            Tasks = tasks.Select((t, i) => ToEntity(t, i + 1)).ToList(),
        };
        db.DailyStudyPlans.Add(plan);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another request created today's plan concurrently (unique index UserId+Date): use that one.
            db.DailyStudyPlans.Remove(plan);
            return await db.DailyStudyPlans.AsNoTracking().Include(p => p.Tasks).FirstAsync(p => p.UserId == me.Id && p.Date == today, ct);
        }
        return plan;
    }

    private async Task<List<PlannedTask>> BuildTasksAsync(CancellationToken ct)
    {
        var snap = await roadmaps.SnapshotAsync(me.Id, ct);
        var profile = await db.UserProfiles.AsNoTracking().FirstAsync(p => p.UserId == me.Id, ct);

        PlanLessonCandidate Cand((Lesson Lesson, LearningModule Module, LearningStage Stage) x) =>
            new(x.Lesson.Id, x.Lesson.Slug, x.Lesson.Title, x.Lesson.Skill, x.Lesson.EstimatedMinutes, x.Stage.Order, x.Module.Order, x.Lesson.Order, x.Lesson.Tags);

        var all = snap.AllLessons().ToList();
        // New lessons come from the current stage (plus anything already started elsewhere).
        var available = all.Where(x =>
                snap.LessonStates.GetValueOrDefault(x.Lesson.Id) == LessonState.InProgress ||
                (snap.LessonStates.GetValueOrDefault(x.Lesson.Id) == LessonState.Available && x.Stage.Order == snap.CurrentStageOrder))
            .Select(Cand).ToList();

        // Reviews: lessons not passed yet, then lessons that teach the learner's most frequent mistakes.
        var reviews = all.Where(x => snap.LessonStates.GetValueOrDefault(x.Lesson.Id) == LessonState.NeedsReview)
            .Select(x => new PlanReviewCandidate(Cand(x), "Lần trước bạn chưa đạt điểm yêu cầu – ôn lại để nắm chắc.")).ToList();

        var weaknesses = await db.UserWeaknesses.AsNoTracking()
            .Where(w => w.UserId == me.Id && w.Status == WeaknessStatus.Active)
            .OrderByDescending(w => w.ErrorCount).Take(5).ToListAsync(ct);
        foreach (var w in weaknesses)
        {
            var match = all.FirstOrDefault(x => x.Lesson.Tags.Contains(w.Tag)
                                                && snap.LessonStates.GetValueOrDefault(x.Lesson.Id) is LessonState.Completed or LessonState.Available
                                                && x.Stage.Order <= snap.CurrentStageOrder);
            if (match.Lesson is not null && reviews.All(r => r.Lesson.Id != match.Lesson.Id))
                reviews.Add(new PlanReviewCandidate(Cand(match), $"Bạn hay sai phần \"{w.Label}\" ({w.ErrorCount} lỗi) – ôn lại trước khi học bài khó hơn."));
        }

        var now = DateTime.UtcNow;
        var vocabAvailable = await db.VocabularyItems.AnyAsync(ct);
        var vocabDue = vocabAvailable ? await db.UserVocabulary.CountAsync(v => v.UserId == me.Id && v.DueAt <= now, ct) : 0;
        var writing = await db.WritingPrompts.AnyAsync(ct);
        var speaking = await db.SpeakingQuestions.AnyAsync(ct);

        var priority = snap.Roadmap?.PrioritySkills.Select(s => Enum.Parse<Skill>(s)).ToList() ?? [];
        return DailyPlanBuilder.Build(new PlanInput(profile.DailyMinutes, priority, reviews, available, vocabDue, vocabAvailable, writing, speaking, snap.CurrentStageOrder));
    }

    private static DailyStudyTask ToEntity(PlannedTask t, int order) => new()
    {
        Order = order, Skill = t.Skill, Title = t.Title, Reason = t.Reason, Minutes = t.Minutes,
        Status = ProgressStatus.NotStarted, TargetType = t.TargetType, LessonId = t.LessonId, TargetUrl = t.TargetUrl,
    };

    private static DailyPlanDto ToDto(DailyStudyPlan p)
    {
        var tasks = p.Tasks.OrderBy(t => t.Order).Select(t => new DailyTaskDto(t.Id, t.Order, t.Skill, t.Title, t.Reason, t.Minutes, t.Status, t.TargetType, t.LessonId, t.TargetUrl)).ToList();
        var done = tasks.Where(t => t.Status == ProgressStatus.Completed).ToList();
        return new DailyPlanDto(p.Id, p.Date, tasks.Sum(t => t.Minutes), done.Sum(t => t.Minutes), done.Count, tasks);
    }
}
