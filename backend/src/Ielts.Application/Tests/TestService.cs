using System.Text.Json;
using Ielts.Application.Analytics;
using Ielts.Application.Common;
using Ielts.Application.Learning;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Tests;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Tests;

/// <summary>Side effects after an attempt is scored (placement processing, assessments...).</summary>
public interface ITestSubmittedHandler
{
    Task HandleAsync(TestAttempt attempt, Test test, ScoreOutcome outcome, CancellationToken ct);
}

public interface ITestService
{
    Task<IReadOnlyList<TestSummaryDto>> ListAsync(TestCategory? category, CancellationToken ct, string? level = null);
    Task<TestDetailDto> GetAsync(Guid testId, CancellationToken ct);
    Task<AttemptDto> StartOrResumeAsync(Guid testId, CancellationToken ct, AttemptMode mode = AttemptMode.Exam);
    Task<AttemptDto> GetAttemptAsync(Guid attemptId, CancellationToken ct);
    Task<AttemptDto> SaveAnswersAsync(Guid attemptId, SaveAnswersRequest req, CancellationToken ct);
    Task<TestResultDto> SubmitAsync(Guid attemptId, CancellationToken ct);
    Task AbandonAsync(Guid attemptId, CancellationToken ct);
    Task<TestResultDto> GetResultAsync(Guid attemptId, CancellationToken ct);
    Task<PagedResult<AttemptHistoryItemDto>> HistoryAsync(PageQuery page, CancellationToken ct);
}

public class TestService(
    IAppDbContext db,
    ICurrentUser me,
    TimeProvider clock,
    IWeaknessTracker weaknesses,
    ITagCatalog tags,
    ILessonRecommender recommender,
    IStudyTracker study,
    IEnumerable<ITestSubmittedHandler> handlers) : ITestService
{
    /// <summary>Extra seconds after the official end to absorb network latency on submit.</summary>
    private const int GraceSeconds = 30;

    public async Task<IReadOnlyList<TestSummaryDto>> ListAsync(TestCategory? category, CancellationToken ct, string? level = null)
    {
        var q = db.Tests.AsNoTracking().Where(t => t.IsPublished && t.Category != TestCategory.Placement);
        if (category is not null) q = q.Where(t => t.Category == category);
        if (!string.IsNullOrWhiteSpace(level)) q = q.Where(t => t.Level == level);

        var tests = await q
            .OrderBy(t => t.Category).ThenBy(t => t.Difficulty).ThenBy(t => t.Title)
            .Select(t => new
            {
                t.Id, t.Slug, t.Title, t.Description, t.Category, t.Difficulty, t.Level, t.Format, t.DurationMinutes, t.Topics, t.IsSeed,
                Questions = t.Sections.SelectMany(s => s.Questions).Count(),
                Skills = t.Sections.Select(s => s.Skill).Distinct().ToList(),
            })
            .ToListAsync(ct);

        var ids = tests.Select(t => t.Id).ToList();
        var attempts = await db.TestAttempts.AsNoTracking()
            .Where(a => a.UserId == me.Id && ids.Contains(a.TestId))
            .OrderByDescending(a => a.StartedAt)
            .Select(a => new { a.Id, a.TestId, a.Status, a.StartedAt, a.SubmittedAt, Band = a.Result == null ? null : a.Result.OverallBand })
            .ToListAsync(ct);

        return tests.Select(t =>
        {
            var last = attempts.FirstOrDefault(a => a.TestId == t.Id && a.Status == AttemptStatus.Submitted);
            var inProgress = attempts.FirstOrDefault(a => a.TestId == t.Id && a.Status == AttemptStatus.InProgress);
            return new TestSummaryDto(t.Id, t.Slug, t.Title, t.Description, t.Category, t.Difficulty, t.Level, t.Format, t.DurationMinutes,
                t.Questions, t.Skills, t.Topics, t.IsSeed,
                last is null ? null : new LastAttemptDto(last.Id, last.Status, last.Band, last.StartedAt, last.SubmittedAt),
                inProgress?.Id);
        }).ToList();
    }

    public async Task<TestDetailDto> GetAsync(Guid testId, CancellationToken ct)
    {
        var t = await LoadTestAsync(testId, ct);
        return new TestDetailDto(t.Id, t.Slug, t.Title, t.Description, t.Category, t.Difficulty, t.Level, t.DurationMinutes, t.IsSeed,
            t.Sections.OrderBy(s => s.Order).Select(s => new SectionDto(
                s.Id, s.Order, s.Skill, s.Title, s.Instructions, s.Passage, s.AudioUrl,
                s.AudioUrl is null && s.Skill == Skill.Listening ? s.Transcript : null,
                s.DurationMinutes,
                s.Questions.OrderBy(q => q.Order).Select(q => new QuestionDto(
                    q.Id, q.Number, q.Type, q.GroupInstruction, q.Prompt,
                    q.Options.OrderBy(o => o.Order).Select(o => new OptionDto(o.Key, o.Text)).ToList(),
                    q.MetaJson, s.Id)).ToList()
            )).ToList());
    }

    public async Task<AttemptDto> StartOrResumeAsync(Guid testId, CancellationToken ct, AttemptMode mode = AttemptMode.Exam)
    {
        var test = await db.Tests.AsNoTracking().FirstOrDefaultAsync(t => t.Id == testId && t.IsPublished, ct)
                   ?? throw new NotFoundException("Không tìm thấy bài thi.");

        var existing = await db.TestAttempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.UserId == me.Id && a.TestId == testId && a.Status == AttemptStatus.InProgress, ct);
        if (existing is not null)
        {
            if (!IsExpired(existing)) return ToDto(existing);
            await SubmitInternalAsync(existing, ct); // time ran out while away: score what was saved
        }

        var now = Now;
        var attempt = new TestAttempt
        {
            UserId = me.Id,
            TestId = testId,
            Status = AttemptStatus.InProgress,
            Mode = mode,
            StartedAt = now,
            // Practice mode has no time limit; exam mode follows the test's official duration.
            ExpiresAt = mode == AttemptMode.Exam && test.DurationMinutes > 0 ? now.AddMinutes(test.DurationMinutes) : null,
        };
        db.TestAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        return ToDto(attempt);
    }

    public async Task<AttemptDto> GetAttemptAsync(Guid attemptId, CancellationToken ct)
    {
        var a = await LoadAttemptAsync(attemptId, ct);
        if (a.Status == AttemptStatus.InProgress && IsExpired(a))
            await SubmitInternalAsync(a, ct);
        return ToDto(a);
    }

    public async Task<AttemptDto> SaveAnswersAsync(Guid attemptId, SaveAnswersRequest req, CancellationToken ct)
    {
        var a = await LoadAttemptAsync(attemptId, ct);
        if (a.Status != AttemptStatus.InProgress)
            throw new ConflictException("Bài thi đã được nộp, không thể thay đổi câu trả lời.");
        if (IsExpired(a, GraceSeconds))
            throw new ConflictException("Đã hết thời gian làm bài.");
        if (req.Answers.Count > 200)
            throw new AppValidationException("Quá nhiều câu trả lời trong một lần lưu.");

        var questionIds = await db.Questions.Where(q => q.Section!.TestId == a.TestId).Select(q => q.Id).ToListAsync(ct);
        var valid = questionIds.ToHashSet();

        foreach (var item in req.Answers)
        {
            if (!valid.Contains(item.QuestionId))
                throw new AppValidationException("Câu hỏi không thuộc bài thi này.");
            var value = item.Value is { Length: > 20000 } ? item.Value[..20000] : item.Value;
            var ans = a.Answers.FirstOrDefault(x => x.QuestionId == item.QuestionId);
            if (ans is null)
            {
                ans = new TestAnswer { AttemptId = a.Id, QuestionId = item.QuestionId };
                a.Answers.Add(ans);
                db.TestAnswers.Add(ans);
            }
            ans.Value = value;
            if (item.IsFlagged is not null) ans.IsFlagged = item.IsFlagged.Value;
        }
        if (req.CurrentQuestionId is { } cq && valid.Contains(cq)) a.CurrentQuestionId = cq;
        if (req.ElapsedSeconds is { } el) a.ElapsedSeconds = Math.Max(a.ElapsedSeconds, Math.Min(el, 6 * 3600));

        await db.SaveChangesAsync(ct);
        return ToDto(a);
    }

    public async Task<TestResultDto> SubmitAsync(Guid attemptId, CancellationToken ct)
    {
        var a = await LoadAttemptAsync(attemptId, ct);
        if (a.Status == AttemptStatus.Abandoned)
            throw new ConflictException("Lượt làm bài này đã bị hủy.");
        if (a.Status == AttemptStatus.InProgress)
            await SubmitInternalAsync(a, ct);
        return await GetResultAsync(attemptId, ct);
    }

    public async Task AbandonAsync(Guid attemptId, CancellationToken ct)
    {
        var a = await LoadAttemptAsync(attemptId, ct);
        if (a.Status != AttemptStatus.InProgress) throw new ConflictException("Chỉ có thể hủy bài đang làm.");
        a.Status = AttemptStatus.Abandoned;
        await db.SaveChangesAsync(ct);
    }

    private async Task SubmitInternalAsync(TestAttempt a, CancellationToken ct)
    {
        var test = await LoadTestAsync(a.TestId, ct);
        var answers = a.Answers.ToDictionary(x => x.QuestionId, x => x.Value);
        var outcome = TestScorer.Score(test, answers);

        foreach (var qo in outcome.Questions)
        {
            var ans = a.Answers.FirstOrDefault(x => x.QuestionId == qo.Question.Id);
            if (ans is null)
            {
                ans = new TestAnswer { AttemptId = a.Id, QuestionId = qo.Question.Id };
                a.Answers.Add(ans);
                db.TestAnswers.Add(ans);
            }
            ans.IsCorrect = qo.IsCorrect;
            ans.PointsAwarded = qo.IsCorrect is null ? null : qo.Points;
        }

        var now = Now;
        a.Status = AttemptStatus.Submitted;
        a.SubmittedAt = now;
        var elapsed = (int)(now - a.StartedAt).TotalSeconds;
        if (a.ExpiresAt is { } exp) elapsed = Math.Min(elapsed, (int)(exp - a.StartedAt).TotalSeconds + GraceSeconds);
        a.ElapsedSeconds = Math.Max(a.ElapsedSeconds, elapsed);

        var weak = outcome.Questions
            .Where(q => q.IsCorrect == false)
            .SelectMany(q => q.Question.Tags.Where(tags.IsKnowledgeTag))
            .GroupBy(t => t)
            .Select(g =>
            {
                var total = outcome.Questions.Count(q => q.IsCorrect is not null && q.Question.Tags.Contains(g.Key));
                return new WeaknessItemDto(g.Key, tags.Get(g.Key).Label, g.Count(), total);
            })
            .OrderByDescending(w => w.Wrong).ThenBy(w => w.Label)
            .ToList();

        var pending = test.Sections
            .Where(s => s.Questions.Any(q => !AnswerMatcher.IsAutoScored(q.Type)))
            .Select(s => new PendingSectionDto(s.Skill, s.Title,
                s.Questions.Any(q => !string.IsNullOrWhiteSpace(answers.GetValueOrDefault(q.Id))) ? "submitted" : "empty",
                null))
            .ToList();

        a.Result = new TestResult
        {
            AttemptId = a.Id,
            Correct = outcome.Correct,
            Incorrect = outcome.Incorrect,
            Unanswered = outcome.Unanswered,
            TotalAutoScored = outcome.TotalAutoScored,
            OverallBand = outcome.OverallBand,
            SkillScoresJson = JsonSerializer.Serialize(outcome.Skills.Select(s =>
                new SkillScoreDto(s.Skill, s.Correct, s.Total, s.Percent, s.Band)), Json.Options),
            WeaknessesJson = JsonSerializer.Serialize(weak, Json.Options),
            RecommendedTags = weak.Take(5).Select(w => w.Tag).ToList(),
            PendingJson = JsonSerializer.Serialize(pending, Json.Options),
        };
        db.TestResults.Add(a.Result);

        if (test.Category != TestCategory.Placement)
        {
            foreach (var s in outcome.Skills.Where(s => s.Band is not null || TestScorer.IeltsSkills.Contains(s.Skill)))
                db.SkillAssessments.Add(new SkillAssessment
                {
                    UserId = a.UserId, Skill = s.Skill, Band = s.Band, Percent = s.Percent,
                    Source = AssessmentSource.MockTest, SourceId = a.Id, AssessedAt = now,
                });
        }
        db.LearningEvents.Add(new LearningEvent
        {
            UserId = a.UserId, Type = "test.submitted", OccurredAt = now,
            PayloadJson = JsonSerializer.Serialize(new { testId = test.Id, test.Category, outcome.Correct, outcome.TotalAutoScored, outcome.OverallBand }, Json.Options),
        });
        await db.SaveChangesAsync(ct);

        await weaknesses.RecordAsync(a.UserId,
            outcome.Questions.Where(q => q.IsCorrect is not null)
                .SelectMany(q => q.Question.Tags.Select(t => new TagOutcome(t, q.IsCorrect == true))), ct);

        var primary = test.Sections.Select(s => s.Skill).Distinct().Count() == 1 ? test.Sections[0].Skill : Skill.Strategy;
        await study.RecordAsync(a.UserId, primary, "test", a.Id, a.StartedAt, a.ElapsedSeconds, ct);

        foreach (var h in handlers)
            await h.HandleAsync(a, test, outcome, ct);
    }

    public async Task<TestResultDto> GetResultAsync(Guid attemptId, CancellationToken ct)
    {
        var a = await db.TestAttempts.AsNoTracking()
            .Include(x => x.Answers)
            .Include(x => x.Result)
            .FirstOrDefaultAsync(x => x.Id == attemptId && x.UserId == me.Id, ct)
            ?? throw new NotFoundException("Không tìm thấy lượt làm bài.");
        if (a.Status != AttemptStatus.Submitted || a.Result is null)
            throw new ConflictException("Bài thi chưa được nộp.");

        var test = await LoadTestAsync(a.TestId, ct);
        var r = a.Result;
        var skills = JsonSerializer.Deserialize<List<SkillScoreDto>>(r.SkillScoresJson, Json.Options) ?? [];
        var weak = JsonSerializer.Deserialize<List<WeaknessItemDto>>(r.WeaknessesJson, Json.Options) ?? [];
        var pending = JsonSerializer.Deserialize<List<PendingSectionDto>>(r.PendingJson, Json.Options) ?? [];
        var lessons = await recommender.ForTagsAsync(r.RecommendedTags, 4, ct);
        var answers = a.Answers.ToDictionary(x => x.QuestionId);

        var review = test.Sections.OrderBy(s => s.Order)
            .SelectMany(s => s.Questions.OrderBy(q => q.Order).Select(q =>
            {
                answers.TryGetValue(q.Id, out var ans);
                return new QuestionReviewDto(q.Id, q.Number, s.Skill, s.Title, q.Type, q.Prompt,
                    q.Options.OrderBy(o => o.Order).Select(o => new OptionDto(o.Key, o.Text)).ToList(),
                    ans?.Value, q.AcceptedAnswers, ans?.IsCorrect, q.Explanation, q.Evidence, s.Id, q.Tags);
            })).ToList();

        var sections = test.Sections.OrderBy(s => s.Order).Select(s =>
        {
            var auto = s.Questions.Where(q => AnswerMatcher.IsAutoScored(q.Type)).ToList();
            return new SectionResultDto(s.Id, s.Order, s.Skill, s.Title, auto.Count(q => answers.GetValueOrDefault(q.Id)?.IsCorrect == true), auto.Count, s.Passage);
        }).ToList();
        var readingWords = test.Sections.Where(s => s.Skill == Skill.Reading && s.Passage != null).Sum(s => s.Passage!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
        int? wpm = readingWords > 0 && a.ElapsedSeconds >= 30 ? (int)Math.Round(readingWords / (a.ElapsedSeconds / 60.0)) : null;

        var transcripts = test.Sections.Where(s => s.Transcript is not null).ToDictionary(s => s.Id, s => s.Transcript!);

        return new TestResultDto(a.Id, test.Id, test.Title, test.Category, test.Level, a.Mode, a.SubmittedAt, a.ElapsedSeconds,
            test.DurationMinutes * 60, wpm, sections,
            r.Correct, r.Incorrect, r.Unanswered, r.TotalAutoScored, r.OverallBand, skills, weak, lessons, pending, review, transcripts);
    }

    public async Task<PagedResult<AttemptHistoryItemDto>> HistoryAsync(PageQuery page, CancellationToken ct)
    {
        var q = db.TestAttempts.AsNoTracking()
            .Where(a => a.UserId == me.Id && a.Status != AttemptStatus.Abandoned && a.Test!.Category != TestCategory.Placement);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.StartedAt).Skip(page.Skip).Take(page.SafeSize)
            .Select(a => new AttemptHistoryItemDto(a.Id, a.TestId, a.Test!.Title, a.Test.Category, a.Status, a.StartedAt, a.SubmittedAt,
                a.Result == null ? null : a.Result.OverallBand,
                a.Result == null ? 0 : a.Result.Correct,
                a.Result == null ? 0 : a.Result.TotalAutoScored))
            .ToListAsync(ct);
        return new PagedResult<AttemptHistoryItemDto>(items, page.SafePage, page.SafeSize, total);
    }

    // ---------------- helpers ----------------
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private bool IsExpired(TestAttempt a, int graceSeconds = 0) =>
        a.ExpiresAt is { } e && Now > e.AddSeconds(graceSeconds);

    private async Task<Test> LoadTestAsync(Guid id, CancellationToken ct) =>
        await db.Tests.AsNoTracking()
            .Include(t => t.Sections).ThenInclude(s => s.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new NotFoundException("Không tìm thấy bài thi.");

    private async Task<TestAttempt> LoadAttemptAsync(Guid id, CancellationToken ct) =>
        await db.TestAttempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == me.Id, ct)
        ?? throw new NotFoundException("Không tìm thấy lượt làm bài.");

    private AttemptDto ToDto(TestAttempt a)
    {
        int? remaining = a.ExpiresAt is { } e && a.Status == AttemptStatus.InProgress
            ? Math.Max(0, (int)(e - Now).TotalSeconds)
            : null;
        return new AttemptDto(a.Id, a.TestId, a.Status, a.Mode, a.StartedAt, a.ExpiresAt, remaining, a.CurrentQuestionId,
            a.Answers.Select(x => new AnswerStateDto(x.QuestionId, x.Value, x.IsFlagged)).ToList());
    }
}
