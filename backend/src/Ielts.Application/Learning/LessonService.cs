using System.Text.Json;
using Ielts.Application.Analytics;
using Ielts.Application.Common;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Learning;

public record LessonBlockDto(Guid Id, int Order, LessonContentKind Kind, string BodyJson);

public record LessonNavDto(Guid Id, string Slug, string Title, LessonState State);

public record LessonProgressDto(ProgressStatus Status, int? BestScore, int? LastScore, int Attempts, DateTime? CompletedAt);

public record LessonDetailDto(
    Guid Id, string Slug, string Title, string Summary, Skill Skill, LessonType Type, Difficulty Difficulty,
    int EstimatedMinutes, int PassScore, IReadOnlyList<string> Tags, bool IsSeed,
    string StageTitle, int StageOrder, string ModuleTitle, LessonState State,
    LessonProgressDto? Progress, IReadOnlyList<LessonBlockDto> Blocks,
    LessonNavDto? Previous, LessonNavDto? Next);

public class CompleteLessonRequest
{
    public Guid LessonId { get; set; }
    /// <summary>Quiz answers keyed by "{blockId}:{itemId}".</summary>
    public Dictionary<string, string?> Answers { get; set; } = [];
    public int TimeSpentSeconds { get; set; }
}

public record QuizItemResultDto(string Key, bool Correct, string? Given, IReadOnlyList<string> Answers, string Explanation);

public record CompleteLessonResultDto(
    Guid LessonId, ProgressStatus Status, int Score, int PassScore, bool Passed, int? BestScore,
    IReadOnlyList<QuizItemResultDto> Items, LessonNavDto? Next, string Message);

public interface ILessonService
{
    Task<LessonDetailDto> GetAsync(string idOrSlug, CancellationToken ct);
    Task StartAsync(Guid lessonId, CancellationToken ct);
    Task<CompleteLessonResultDto> CompleteAsync(CompleteLessonRequest req, CancellationToken ct);
}

public class LessonService(
    IAppDbContext db,
    ICurrentUser me,
    IRoadmapService roadmaps,
    IWeaknessTracker weaknesses,
    IStudyTracker study,
    IDailyPlanService plans,
    Vocabulary.IVocabularyService vocabulary,
    TimeProvider clock) : ILessonService
{
    public async Task<LessonDetailDto> GetAsync(string idOrSlug, CancellationToken ct)
    {
        var snap = await roadmaps.SnapshotAsync(me.Id, ct);
        var entry = snap.AllLessons().FirstOrDefault(x =>
            Guid.TryParse(idOrSlug, out var id) ? x.Lesson.Id == id : x.Lesson.Slug == idOrSlug);
        if (entry.Lesson is null) throw new NotFoundException("Không tìm thấy bài học.");

        var state = snap.LessonStates.GetValueOrDefault(entry.Lesson.Id, LessonState.Locked);
        var blocks = state == LessonState.Locked
            ? []
            : await db.LessonContents.AsNoTracking()
                .Where(c => c.LessonId == entry.Lesson.Id).OrderBy(c => c.Order)
                .Select(c => new LessonBlockDto(c.Id, c.Order, c.Kind, c.BodyJson))
                .ToListAsync(ct);
        blocks = blocks.Select(b => b.Kind == LessonContentKind.Quiz ? b with { BodyJson = LessonQuiz.StripAnswers(b.BodyJson) } : b).ToList();

        var (prev, next) = Neighbours(snap, entry.Lesson.Id);
        var p = snap.Progress.GetValueOrDefault(entry.Lesson.Id);
        var l = entry.Lesson;

        return new LessonDetailDto(l.Id, l.Slug, l.Title, l.Summary, l.Skill, l.Type, l.Difficulty, l.EstimatedMinutes, l.PassScore,
            l.Tags, l.IsSeed, entry.Stage.Title, entry.Stage.Order, entry.Module.Title, state,
            p is null ? null : new LessonProgressDto(p.Status, p.BestScore, p.LastScore, p.Attempts, p.CompletedAt),
            blocks, prev, next);
    }

    public async Task StartAsync(Guid lessonId, CancellationToken ct)
    {
        await EnsureUnlockedAsync(lessonId, ct);
        var p = await db.LessonProgress.FirstOrDefaultAsync(x => x.UserId == me.Id && x.LessonId == lessonId, ct);
        if (p is null)
        {
            db.LessonProgress.Add(new LessonProgress
            {
                UserId = me.Id, LessonId = lessonId, Status = ProgressStatus.InProgress, StartedAt = clock.GetUtcNow().UtcDateTime,
            });
        }
        else if (p.Status == ProgressStatus.NotStarted)
        {
            p.Status = ProgressStatus.InProgress;
            p.StartedAt ??= clock.GetUtcNow().UtcDateTime;
        }
        await db.SaveChangesAsync(ct);
        await plans.MarkLessonAsync(me.Id, lessonId, ProgressStatus.InProgress, ct);
    }

    public async Task<CompleteLessonResultDto> CompleteAsync(CompleteLessonRequest req, CancellationToken ct)
    {
        var lesson = await db.Lessons.AsNoTracking().Include(l => l.Contents)
            .FirstOrDefaultAsync(l => l.Id == req.LessonId, ct) ?? throw new NotFoundException("Không tìm thấy bài học.");
        await EnsureUnlockedAsync(lesson.Id, ct);

        // Grade every quiz block on the server.
        var results = new List<QuizItemResultDto>();
        var outcomes = new List<TagOutcome>();
        foreach (var block in lesson.Contents.Where(c => c.Kind == LessonContentKind.Quiz).OrderBy(c => c.Order))
        {
            var items = LessonQuiz.Parse(block.BodyJson);
            var given = items.ToDictionary(i => i.Id, i => req.Answers.GetValueOrDefault($"{block.Id}:{i.Id}"));
            foreach (var r in LessonQuiz.Grade(items, given))
            {
                results.Add(new QuizItemResultDto($"{block.Id}:{r.Id}", r.Correct, r.Given, r.Answers, r.Explanation));
                // Each quiz item counts once: its own tag, or the lesson's main tag.
                var tag = r.Tag ?? lesson.Tags.FirstOrDefault();
                if (tag is not null) outcomes.Add(new TagOutcome(tag, r.Correct));
            }
        }

        var hasQuiz = results.Count > 0;
        var score = hasQuiz ? (int)Math.Round(100.0 * results.Count(r => r.Correct) / results.Count) : 100;
        var passed = score >= lesson.PassScore;
        var now = clock.GetUtcNow().UtcDateTime;

        var p = await db.LessonProgress.FirstOrDefaultAsync(x => x.UserId == me.Id && x.LessonId == lesson.Id, ct);
        if (p is null)
        {
            p = new LessonProgress { UserId = me.Id, LessonId = lesson.Id, StartedAt = now };
            db.LessonProgress.Add(p);
        }
        p.Attempts++;
        p.LastScore = hasQuiz ? score : null;
        if (hasQuiz) p.BestScore = Math.Max(p.BestScore ?? 0, score);
        p.TimeSpentSeconds += Math.Clamp(req.TimeSpentSeconds, 0, StudyTracker.MaxSessionSeconds);
        // Once completed, a later lower score does not downgrade the lesson.
        if (passed || p.Status == ProgressStatus.Completed)
        {
            p.Status = ProgressStatus.Completed;
            p.CompletedAt ??= now;
        }
        else p.Status = ProgressStatus.NeedsReview;

        db.LearningEvents.Add(new LearningEvent
        {
            UserId = me.Id, Type = "lesson.completed", OccurredAt = now,
            PayloadJson = JsonSerializer.Serialize(new { lessonId = lesson.Id, score, passed }, Json.Options),
        });

        var recs = await db.Recommendations.Where(r => r.UserId == me.Id && r.LessonId == lesson.Id && r.Status == RecommendationStatus.Active).ToListAsync(ct);
        if (passed) foreach (var r in recs) r.Status = RecommendationStatus.Done;

        await db.SaveChangesAsync(ct);

        if (hasQuiz) await weaknesses.RecordAsync(me.Id, outcomes, ct);
        await study.RecordAsync(me.Id, lesson.Skill, "lesson", lesson.Id, now.AddSeconds(-req.TimeSpentSeconds), req.TimeSpentSeconds, ct);
        await plans.MarkLessonAsync(me.Id, lesson.Id, p.Status, ct);

        // Words taught in a passed lesson join the learner's spaced-repetition notebook.
        if (passed)
        {
            var words = lesson.Contents.Where(c => c.Kind == LessonContentKind.Vocabulary)
                .SelectMany(c => System.Text.Json.Nodes.JsonNode.Parse(c.BodyJson)?["items"]?.AsArray() ?? [])
                .Select(n => n?["word"]?.GetValue<string>() ?? "").ToList();
            await vocabulary.AddWordsToNotebookAsync(me.Id, words, ct);
        }

        var snap = await roadmaps.SnapshotAsync(me.Id, ct);
        var (_, next) = Neighbours(snap, lesson.Id);
        var message = !hasQuiz ? "Bạn đã hoàn thành bài học."
            : passed ? $"Tuyệt vời! Bạn đạt {score}% và đã hoàn thành bài học."
            : $"Bạn đạt {score}%, cần {lesson.PassScore}% để hoàn thành. Xem lại giải thích bên dưới và thử lại nhé — bài này sẽ được đưa vào kế hoạch ôn tập.";

        return new CompleteLessonResultDto(lesson.Id, p.Status, score, lesson.PassScore, passed, p.BestScore, results, next, message);
    }

    private async Task EnsureUnlockedAsync(Guid lessonId, CancellationToken ct)
    {
        var snap = await roadmaps.SnapshotAsync(me.Id, ct);
        if (!snap.LessonStates.TryGetValue(lessonId, out var state)) throw new NotFoundException("Không tìm thấy bài học.");
        if (state == LessonState.Locked)
            throw new ConflictException("Bài học này chưa được mở khóa. Hãy hoàn thành các bài trước trong lộ trình.");
    }

    private static (LessonNavDto? Prev, LessonNavDto? Next) Neighbours(RoadmapSnapshot snap, Guid lessonId)
    {
        var all = snap.AllLessons().ToList();
        var i = all.FindIndex(x => x.Lesson.Id == lessonId);
        LessonNavDto? Nav(int idx) => idx < 0 || idx >= all.Count ? null
            : new LessonNavDto(all[idx].Lesson.Id, all[idx].Lesson.Slug, all[idx].Lesson.Title,
                snap.LessonStates.GetValueOrDefault(all[idx].Lesson.Id, LessonState.Locked));
        return (Nav(i - 1), Nav(i + 1));
    }
}
