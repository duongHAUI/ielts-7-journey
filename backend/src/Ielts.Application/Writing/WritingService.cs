using System.Text.Json;
using Ielts.Application.Analytics;
using Ielts.Application.Common;
using Ielts.Application.Learning;
using Ielts.Application.Tests;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Writing;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Writing;

public interface IWritingService
{
    Task<IReadOnlyList<PromptDto>> PromptsAsync(string? level, WritingTaskType? task, CancellationToken ct);
    Task<WritingDashboardDto> DashboardAsync(CancellationToken ct);
    Task<PagedResult<SubmissionListItemDto>> HistoryAsync(PageQuery page, CancellationToken ct);
    Task<SubmissionDto> CreateAsync(CreateSubmissionRequest req, CancellationToken ct);
    Task<SubmissionDto> GetAsync(Guid id, CancellationToken ct);
    Task<SubmissionDto> SaveAsync(Guid id, SaveTextRequest req, CancellationToken ct);
    Task<RevisionDto> RevisionAsync(Guid id, Guid revisionId, CancellationToken ct);
    Task<SubmissionDto> EvaluateAsync(Guid id, CancellationToken ct);
    Task<CorrectionDto> RewriteAsync(Guid id, Guid correctionId, RewriteRequest req, CancellationToken ct);
    Task<IReadOnlyList<TutorMessageDto>> TutorHistoryAsync(Guid id, CancellationToken ct);
    Task<TutorMessageDto> AskTutorAsync(Guid id, TutorAskRequest req, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}

public class WritingService(
    IAppDbContext db,
    ICurrentUser me,
    TimeProvider clock,
    IWritingEvaluationService evaluator,
    IWritingTutorService tutor,
    ILearnerContextProvider learners,
    IWeaknessTracker weaknesses,
    ILessonRecommender recommender,
    IStudyTracker study,
    IDailyPlanService plans,
    ITagCatalog tags) : IWritingService
{
    /// <summary>Minimum interval between automatic revision snapshots (autosave still updates the text).</summary>
    public static readonly TimeSpan AutosaveSnapshotInterval = TimeSpan.FromMinutes(3);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------------- prompts / dashboard ----------------
    public async Task<IReadOnlyList<PromptDto>> PromptsAsync(string? level, WritingTaskType? task, CancellationToken ct)
    {
        var q = db.WritingPrompts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(level)) q = q.Where(p => p.Level == level);
        if (task is not null) q = q.Where(p => p.TaskType == task);
        var prompts = await q.OrderBy(p => p.Level == "Beginner" ? 0 : p.Level == "Elementary" ? 1 : 2).ThenBy(p => p.TaskType).ThenBy(p => p.Difficulty).ThenBy(p => p.Title).ToListAsync(ct);
        var stats = await db.WritingSubmissions.AsNoTracking().Where(s => s.UserId == me.Id && s.PromptId != null)
            .Select(s => new { s.PromptId, Band = s.Evaluations.OrderByDescending(e => e.OverallBand).Select(e => (decimal?)e.OverallBand).FirstOrDefault() })
            .ToListAsync(ct);
        return prompts.Select(p =>
        {
            var mine = stats.Where(x => x.PromptId == p.Id).ToList();
            return new PromptDto(p.Id, p.Slug, p.TaskType, p.Level, p.Title, p.PromptText, p.VisualJson, p.Topic, p.Difficulty, p.MinWords,
                p.SuggestedMinutes, p.Guidance, p.UsefulPhrases, mine.Count, mine.Max(x => x.Band));
        }).ToList();
    }

    public async Task<WritingDashboardDto> DashboardAsync(CancellationToken ct)
    {
        var list = await ListItemsQuery().ToListAsync(ct);
        var evals = await db.WritingEvaluations.AsNoTracking()
            .Where(e => e.Submission!.UserId == me.Id)
            .OrderBy(e => e.CreatedAt)
            .Select(e => new BandPointDto(e.CreatedAt, e.OverallBand, e.TaskScore, e.CoherenceCohesion, e.LexicalResource, e.Grammar, e.IsDemo, e.SubmissionId))
            .ToListAsync(ct);
        var real = evals.Where(e => !e.IsDemo).ToList();
        var basis = real.Count > 0 ? real : evals;
        var latest = evals.LastOrDefault();

        var errors = await db.WritingCorrections.AsNoTracking()
            .Where(c => c.Evaluation!.Submission!.UserId == me.Id && c.Kind == CorrectionKind.Error)
            .GroupBy(c => c.Tag ?? c.Category)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count).Take(8).ToListAsync(ct);

        var learner = await learners.GetAsync(me.Id, ct);
        decimal? Avg(Func<BandPointDto, decimal> f) => basis.Count == 0 ? null : BandMath.ToHalf(basis.TakeLast(5).Average(f));

        return new WritingDashboardDto(
            list.Count, list.Count(x => x.LatestBand != null), latest?.Overall, latest?.IsDemo ?? false, learner.TargetBand,
            new Dictionary<string, decimal?> { ["task"] = Avg(x => x.Task), ["coherence"] = Avg(x => x.Coherence), ["lexical"] = Avg(x => x.Lexical), ["grammar"] = Avg(x => x.Grammar) },
            evals.TakeLast(20).ToList(),
            errors.Select(e => new ErrorStatDto(e.Key, e.Key.Contains('.') ? tags.Get(e.Key).Label : CategoryVi(e.Key), e.Count)).ToList(),
            list.Take(6).ToList(),
            list.Where(x => x.OpenMajorCorrections > 0 || (x.LatestBand is { } b && b < learner.TargetBand - 1)).Take(5).ToList(),
            evaluator.AiConfigured, evaluator.DemoAllowed,
            learner.Level switch
            {
                EnglishLevel.Beginner or EnglishLevel.Unknown => "Beginner",
                EnglishLevel.Elementary or EnglishLevel.PreIntermediate => "Elementary",
                _ => "IELTS",
            });
    }

    public async Task<PagedResult<SubmissionListItemDto>> HistoryAsync(PageQuery page, CancellationToken ct)
    {
        var q = ListItemsQuery();
        var total = await db.WritingSubmissions.CountAsync(s => s.UserId == me.Id, ct);
        var items = await q.Skip(page.Skip).Take(page.SafeSize).ToListAsync(ct);
        return new PagedResult<SubmissionListItemDto>(items, page.SafePage, page.SafeSize, total);
    }

    private IQueryable<SubmissionListItemDto> ListItemsQuery() =>
        db.WritingSubmissions.AsNoTracking().Where(s => s.UserId == me.Id).OrderByDescending(s => s.UpdatedAt)
            .Select(s => new SubmissionListItemDto(
                s.Id,
                s.Prompt != null ? s.Prompt.Title : (s.PromptText.Length > 60 ? s.PromptText.Substring(0, 60) + "…" : s.PromptText),
                s.TaskType, s.Status, s.WordCount,
                s.Evaluations.OrderByDescending(e => e.CreatedAt).Select(e => (decimal?)e.OverallBand).FirstOrDefault(),
                s.Evaluations.OrderByDescending(e => e.CreatedAt).Select(e => e.IsDemo).FirstOrDefault(),
                s.Revisions.Count, s.UpdatedAt,
                s.Evaluations.OrderByDescending(e => e.CreatedAt).Take(1).SelectMany(e => e.Corrections).Count(c => !c.IsResolved && c.Severity == Severity.Major)));

    // ---------------- submissions ----------------
    public async Task<SubmissionDto> CreateAsync(CreateSubmissionRequest r, CancellationToken ct)
    {
        WritingPrompt? prompt = null;
        if (r.PromptId is { } pid)
        {
            prompt = await db.WritingPrompts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid, ct) ?? throw new NotFoundException("Không tìm thấy đề bài.");
            // Resume an existing unfinished draft for the same prompt instead of creating duplicates.
            var draft = await db.WritingSubmissions.Where(s => s.UserId == me.Id && s.PromptId == pid && s.Status == WritingStatus.Draft)
                .OrderByDescending(s => s.UpdatedAt).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
            if (draft is { } d) return await GetAsync(d, ct);
        }
        else if (string.IsNullOrWhiteSpace(r.CustomPrompt) || r.TaskType is null)
            throw new AppValidationException("Hãy chọn đề bài hoặc nhập đề tự do và loại bài.");

        var s = new WritingSubmission
        {
            UserId = me.Id,
            PromptId = prompt?.Id,
            TaskType = prompt?.TaskType ?? r.TaskType!.Value,
            PromptText = prompt?.PromptText ?? r.CustomPrompt!.Trim(),
            Status = WritingStatus.Draft,
        };
        db.WritingSubmissions.Add(s);
        await db.SaveChangesAsync(ct);
        return await GetAsync(s.Id, ct);
    }

    public async Task<SubmissionDto> GetAsync(Guid id, CancellationToken ct)
    {
        var s = await db.WritingSubmissions.AsNoTracking()
            .Include(x => x.Prompt)
            .Include(x => x.Revisions)
            .FirstOrDefaultAsync(x => x.Id == id && x.UserId == me.Id, ct) ?? throw new NotFoundException("Không tìm thấy bài viết.");
        var evals = await db.WritingEvaluations.AsNoTracking().Where(e => e.SubmissionId == id).OrderByDescending(e => e.CreatedAt)
            .Include(e => e.Corrections).ToListAsync(ct);
        var latest = evals.FirstOrDefault();
        var versions = s.Revisions.ToDictionary(r => r.Id, r => r.VersionNumber);

        return new SubmissionDto(
            s.Id, s.PromptId, s.TaskType, s.PromptText, s.Prompt?.VisualJson, s.Prompt?.Title ?? TaskVi(s.TaskType),
            s.Prompt?.MinWords ?? DefaultMinWords(s.TaskType), s.Prompt?.SuggestedMinutes ?? DefaultMinutes(s.TaskType),
            s.Prompt?.Guidance ?? [], s.Prompt?.UsefulPhrases ?? [],
            s.CurrentText, s.WordCount, s.Status, s.SubmittedAt, s.TimeSpentSeconds, s.UpdatedAt,
            s.Revisions.OrderByDescending(r => r.VersionNumber).Select(r => new RevisionDto(r.Id, r.VersionNumber, r.Source, r.WordCount, r.Note, r.CreatedAt, null)).ToList(),
            latest is null ? null : await ToDtoAsync(latest, versions, s.TaskType, ct),
            evals.Select(e => new EvaluationSummaryDto(e.Id, versions.GetValueOrDefault(e.RevisionId), e.OverallBand, e.IsDemo, e.CreatedAt)).ToList(),
            evaluator.AiConfigured, evaluator.DemoAllowed);
    }

    public async Task<SubmissionDto> SaveAsync(Guid id, SaveTextRequest r, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct);
        if (s.Status == WritingStatus.Evaluating) throw new ConflictException("Bài viết đang được chấm. Vui lòng đợi.");
        var text = r.Text ?? "";
        var changed = text != s.CurrentText;
        s.CurrentText = text;
        s.WordCount = WritingText.CountWords(text);
        s.TimeSpentSeconds += Math.Clamp(r.ElapsedSeconds, 0, 600);
        // Editing an evaluated essay starts a new draft version – the evaluated revision stays untouched in history.
        if (changed && s.Status is WritingStatus.Evaluated or WritingStatus.Failed or WritingStatus.Submitted) s.Status = WritingStatus.Draft;

        var last = await db.WritingRevisions.Where(x => x.SubmissionId == id).OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
        var manual = r.Mode == "manual";
        var snapshotDue = changed && (last is null || Now - last.CreatedAt >= AutosaveSnapshotInterval);
        if ((manual && (last is null || last.Text != text)) || (!manual && snapshotDue && text.Trim().Length > 0))
            AddRevision(s, last, text, manual ? RevisionSource.Manual : RevisionSource.Autosave, manual ? r.Note : null);

        await db.SaveChangesAsync(ct);
        if (r.ElapsedSeconds > 0) await study.RecordAsync(me.Id, Skill.Writing, "writing", s.Id, Now.AddSeconds(-r.ElapsedSeconds), Math.Min(r.ElapsedSeconds, 600), ct);
        return await GetAsync(id, ct);
    }

    public async Task<RevisionDto> RevisionAsync(Guid id, Guid revisionId, CancellationToken ct)
    {
        var r = await db.WritingRevisions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == revisionId && x.SubmissionId == id && x.Submission!.UserId == me.Id, ct)
                ?? throw new NotFoundException("Không tìm thấy phiên bản.");
        return new RevisionDto(r.Id, r.VersionNumber, r.Source, r.WordCount, r.Note, r.CreatedAt, r.Text);
    }

    public async Task<SubmissionDto> EvaluateAsync(Guid id, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct);
        if (s.Status == WritingStatus.Evaluating) throw new ConflictException("Bài viết đang được chấm.");
        var minWords = s.Prompt?.MinWords ?? DefaultMinWords(s.TaskType);
        var words = WritingText.CountWords(s.CurrentText);
        var floor = s.TaskType switch { WritingTaskType.Sentences => 15, WritingTaskType.Paragraph => 40, _ => 80 };
        if (words < floor) throw new AppValidationException($"Bài viết cần ít nhất {floor} từ để được chấm (hiện có {words} từ).");

        var last = await db.WritingRevisions.Where(x => x.SubmissionId == id).OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
        // The exact text being evaluated is frozen as a Submit revision.
        var revision = last is not null && last.Text == s.CurrentText && last.Source == RevisionSource.Submit
            ? last : AddRevision(s, last, s.CurrentText, RevisionSource.Submit, null);
        var already = await db.WritingEvaluations.AnyAsync(e => e.RevisionId == revision.Id, ct);
        if (already) throw new ConflictException("Phiên bản này đã được chấm. Hãy chỉnh sửa bài để tạo phiên bản mới rồi chấm lại.");

        s.Status = WritingStatus.Evaluating;
        s.SubmittedAt ??= Now;
        await db.SaveChangesAsync(ct);

        var learner = await learners.GetAsync(me.Id, ct);
        EvaluationOutcome outcome;
        try
        {
            outcome = await evaluator.EvaluateAsync(s.TaskType, s.PromptText, s.CurrentText, minWords, learner, ct);
        }
        catch
        {
            s.Status = WritingStatus.Failed;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        var p = outcome.Payload;
        var ev = new WritingEvaluation
        {
            SubmissionId = s.Id, RevisionId = revision.Id, Provider = outcome.Provider, Model = outcome.Model, IsDemo = outcome.IsDemo,
            OverallBand = p.Overall, TaskScore = p.Task, CoherenceCohesion = p.Coherence, LexicalResource = p.Lexical, Grammar = p.Grammar,
            Summary = p.Summary, Strengths = p.Strengths, Weaknesses = p.Weaknesses, Improvements = p.Improvements,
            StructureIssues = p.StructureIssues, TaskIssues = p.TaskIssues,
            VocabularyJson = p.Vocabulary.ToJsonString(), GrammarJson = p.Grammar_.ToJsonString(), StructureJson = p.Structure.ToJsonString(), PlanJson = p.Plan.ToJsonString(),
            RecommendedTags = p.Corrections.Where(c => c.Tag != null).GroupBy(c => c.Tag!).OrderByDescending(g => g.Count()).Take(5).Select(g => g.Key).ToList(),
            Language = outcome.Language, InputTokens = outcome.InputTokens, OutputTokens = outcome.OutputTokens,
            Corrections = p.Corrections.Select((c, i) => new WritingCorrection
            {
                Order = i + 1, SentenceIndex = c.SentenceIndex, Original = c.Original, Suggested = c.Suggested, Category = c.Category, Kind = c.Kind,
                Severity = c.Severity, Explanation = c.Explanation, WhyBetter = c.WhyBetter, Tag = c.Tag,
                // A raw tag key is replaced by its human-readable label.
                StudyTopic = c.StudyTopic is { } st && st.Contains('.') && !st.Contains(' ') ? tags.Get(st).Label : c.StudyTopic,
            }).ToList(),
        };
        db.WritingEvaluations.Add(ev);

        // Track fixed mistakes: corrections from the previous evaluation whose original text no longer appears.
        var previous = await db.WritingEvaluations.Include(e => e.Corrections).Where(e => e.SubmissionId == s.Id && e.Id != ev.Id)
            .OrderByDescending(e => e.CreatedAt).FirstOrDefaultAsync(ct);
        if (previous is not null)
            foreach (var c in previous.Corrections.Where(c => !c.IsResolved && c.Kind == CorrectionKind.Error && !WritingText.Contains(s.CurrentText, c.Original)))
            { c.IsResolved = true; c.ResolvedInRevisionId = revision.Id; }

        s.Status = WritingStatus.Evaluated;
        db.SkillAssessments.Add(new SkillAssessment
        {
            UserId = me.Id, Skill = Skill.Writing, Band = s.TaskType is WritingTaskType.Task1 or WritingTaskType.Task2 ? p.Overall : null,
            Percent = null, Source = AssessmentSource.Writing, SourceId = ev.Id, IsDemo = outcome.IsDemo, AssessedAt = Now,
        });
        db.LearningEvents.Add(new LearningEvent
        {
            UserId = me.Id, Type = "writing.evaluated", OccurredAt = Now,
            PayloadJson = JsonSerializer.Serialize(new { submissionId = s.Id, band = p.Overall, demo = outcome.IsDemo, tokens = outcome.InputTokens + outcome.OutputTokens }, Json.Options),
        });
        await db.SaveChangesAsync(ct);

        // Real errors feed the personalised learning loop (demo results too, but only objective rule-based errors exist there).
        await weaknesses.RecordAsync(me.Id, ev.Corrections.Where(c => c.Kind == CorrectionKind.Error && c.Tag != null).Select(c => new TagOutcome(c.Tag!, false)), ct);
        if (previous is not null)
            await weaknesses.RecordAsync(me.Id, previous.Corrections.Where(c => c.IsResolved && c.ResolvedInRevisionId == revision.Id && c.Tag != null).Select(c => new TagOutcome(c.Tag!, true)), ct);
        await plans.MarkTargetAsync(me.Id, "writing", ProgressStatus.Completed, ct);
        return await GetAsync(id, ct);
    }

    public async Task<CorrectionDto> RewriteAsync(Guid id, Guid correctionId, RewriteRequest r, CancellationToken ct)
    {
        var c = await db.WritingCorrections.FirstOrDefaultAsync(x => x.Id == correctionId && x.Evaluation!.SubmissionId == id && x.Evaluation.Submission!.UserId == me.Id, ct)
                ?? throw new NotFoundException("Không tìm thấy lỗi cần sửa.");
        var s = await LoadAsync(id, ct);
        c.LearnerRewrite = r.Text.Trim();
        // Apply the learner's own rewrite to the current draft (never the AI's version automatically).
        if (WritingText.Contains(s.CurrentText, c.Original))
        {
            var idx = s.CurrentText.IndexOf(c.Original, StringComparison.Ordinal);
            if (idx >= 0)
            {
                var last = await db.WritingRevisions.Where(x => x.SubmissionId == id).OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
                s.CurrentText = s.CurrentText[..idx] + c.LearnerRewrite + s.CurrentText[(idx + c.Original.Length)..];
                s.WordCount = WritingText.CountWords(s.CurrentText);
                if (s.Status != WritingStatus.Draft) s.Status = WritingStatus.Draft;
                AddRevision(s, last, s.CurrentText, RevisionSource.SentenceRevision, $"Sửa câu: {Truncate(c.Original, 80)}");
            }
        }
        await db.SaveChangesAsync(ct);
        return ToDto(c);
    }

    public async Task<IReadOnlyList<TutorMessageDto>> TutorHistoryAsync(Guid id, CancellationToken ct)
    {
        await LoadAsync(id, ct);
        return await db.WritingTutorMessages.AsNoTracking().Where(m => m.SubmissionId == id).OrderBy(m => m.CreatedAt)
            .Select(m => new TutorMessageDto(m.Id, m.Role, m.Content, m.Sentence, m.IsDemo, m.CreatedAt)).ToListAsync(ct);
    }

    public async Task<TutorMessageDto> AskTutorAsync(Guid id, TutorAskRequest r, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct);
        var ev = await db.WritingEvaluations.AsNoTracking().Include(e => e.Corrections).Where(e => e.SubmissionId == id).OrderByDescending(e => e.CreatedAt).FirstOrDefaultAsync(ct);
        var history = await db.WritingTutorMessages.AsNoTracking().Where(m => m.SubmissionId == id).OrderBy(m => m.CreatedAt).ToListAsync(ct);
        var learner = await learners.GetAsync(me.Id, ct);
        var (answer, demo) = await tutor.AnswerAsync(s, ev, history, r.Question.Trim(), r.Sentence?.Trim(), learner, ct);

        db.WritingTutorMessages.Add(new WritingTutorMessage { SubmissionId = id, Role = "user", Content = r.Question.Trim(), Sentence = r.Sentence?.Trim() });
        var reply = new WritingTutorMessage { SubmissionId = id, Role = "assistant", Content = answer, IsDemo = demo, CreatedAt = Now.AddMilliseconds(1) };
        db.WritingTutorMessages.Add(reply);
        await db.SaveChangesAsync(ct);
        return new TutorMessageDto(reply.Id, reply.Role, reply.Content, null, demo, reply.CreatedAt);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct);
        s.DeletedAt = Now; // soft delete keeps analytics consistent; filtered from every query
        await db.SaveChangesAsync(ct);
    }

    // ---------------- helpers ----------------
    private async Task<WritingSubmission> LoadAsync(Guid id, CancellationToken ct) =>
        await db.WritingSubmissions.Include(x => x.Prompt).FirstOrDefaultAsync(x => x.Id == id && x.UserId == me.Id, ct)
        ?? throw new NotFoundException("Không tìm thấy bài viết.");

    private WritingRevision AddRevision(WritingSubmission s, WritingRevision? last, string text, RevisionSource source, string? note)
    {
        var rev = new WritingRevision
        {
            SubmissionId = s.Id, VersionNumber = (last?.VersionNumber ?? 0) + 1, Text = text, WordCount = WritingText.CountWords(text), Source = source, Note = note,
        };
        db.WritingRevisions.Add(rev);
        return rev;
    }

    private async Task<EvaluationDto> ToDtoAsync(WritingEvaluation e, IReadOnlyDictionary<Guid, int> versions, WritingTaskType task, CancellationToken ct)
    {
        var lessons = await recommender.ForTagsAsync(e.RecommendedTags, 4, ct);
        return new EvaluationDto(e.Id, e.RevisionId, versions.GetValueOrDefault(e.RevisionId), e.Provider, e.Model, e.IsDemo, e.CreatedAt,
            e.OverallBand, e.TaskScore, e.CoherenceCohesion, e.LexicalResource, e.Grammar, WritingEvaluationService.CriterionName(task),
            e.Summary, e.Strengths, e.Weaknesses, e.TaskIssues, e.StructureIssues, e.Improvements,
            e.VocabularyJson, e.GrammarJson, e.StructureJson, e.PlanJson,
            e.Corrections.OrderBy(c => c.Order).Select(ToDto).ToList(), lessons, e.Language);
    }

    private static CorrectionDto ToDto(WritingCorrection c) => new(c.Id, c.SentenceIndex, c.Original, c.Suggested, c.Category, c.Kind, c.Severity,
        c.Explanation, c.WhyBetter, c.StudyTopic, c.Tag, c.IsResolved, c.LearnerRewrite);

    public static int DefaultMinWords(WritingTaskType t) => t switch { WritingTaskType.Task1 => 150, WritingTaskType.Task2 => 250, WritingTaskType.Paragraph => 60, _ => 30 };
    public static int DefaultMinutes(WritingTaskType t) => t switch { WritingTaskType.Task1 => 20, WritingTaskType.Task2 => 40, WritingTaskType.Paragraph => 15, _ => 10 };
    private static string TaskVi(WritingTaskType t) => t switch { WritingTaskType.Task1 => "Writing Task 1", WritingTaskType.Task2 => "Writing Task 2", WritingTaskType.Paragraph => "Viết đoạn văn", _ => "Viết câu" };
    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
    private static string CategoryVi(string c) => c switch
    {
        "Grammar" => "Ngữ pháp", "Vocabulary" => "Từ vựng", "Coherence" => "Mạch lạc", "TaskResponse" => "Đáp ứng đề bài",
        "Punctuation" => "Dấu câu & viết hoa", "Spelling" => "Chính tả", _ => c,
    };
}
