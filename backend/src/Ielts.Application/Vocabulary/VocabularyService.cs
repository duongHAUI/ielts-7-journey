using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Ielts.Application.Analytics;
using Ielts.Application.Common;
using Ielts.Application.Learning;
using Ielts.Domain.Common;
using Ielts.Domain.Vocabulary;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Vocabulary;

// ---------------- DTOs ----------------
public record WordStateDto(VocabStatus Status, DateTime DueAt, int IntervalDays, int Repetitions, int Lapses, bool IsFavorite, int CorrectCount, int WrongCount, DateTime? FirstLearnedAt, DateTime? LastReviewedAt);

public record ExampleDto(string Sentence, string? TranslationVi);

public record WordDto(
    Guid Id, string Word, string? Phonetic, string PartOfSpeech, string MeaningVi, string? MeaningEn, string Level, string Category,
    string Topic, bool IsAcademic, bool IsPersonal, IReadOnlyList<string> Collocations, IReadOnlyList<string> Synonyms,
    IReadOnlyList<string> Antonyms, IReadOnlyList<ExampleDto> Examples, WordStateDto? State);

public record ReviewCardDto(WordDto Word, bool IsNew, IReadOnlyDictionary<VocabRating, string> Intervals);

public record DayCountDto(DateOnly Date, int Reviews, int NewWords);

public record VocabSummaryDto(
    int TotalWords, int Learned, int Mastered, int DueNow, int NewToday, int DailyNewGoal, int ReviewedToday,
    int Streak, int Favorites, IReadOnlyList<DayCountDto> Last14Days);

public record FacetDto(string Value, string Label, int Count, int Learned);

public record VocabFacetsDto(IReadOnlyList<FacetDto> Categories, IReadOnlyList<FacetDto> Topics);

public record WeakWordDto(Guid Id, string Word, string MeaningVi, int WrongCount, int Lapses, VocabStatus Status, DateTime DueAt);

public record WeekCountDto(DateOnly WeekStart, int Reviews, int NewWords);

public record VocabStatsDto(
    int Learning, int Reviewing, int Mastered, int Due, decimal? RetentionRate30d, int Reviews30d,
    IReadOnlyList<WeakWordDto> FrequentlyWrong, IReadOnlyList<DayCountDto> Daily30, IReadOnlyList<WeekCountDto> Weekly12,
    IReadOnlyList<QuizHistoryDto> RecentQuizzes);

public record QuizHistoryDto(Guid Id, string Mode, int Total, int Correct, DateTime CreatedAt);

public record QuizStartDto(Guid AttemptId, string Mode, IReadOnlyList<QuizQuestionDto> Questions);

public record QuizQuestionDto(string Id, string Type, string Prompt, IReadOnlyList<string> Options, string? AudioText, IReadOnlyList<string> Letters, IReadOnlyList<string> Left, IReadOnlyList<string> Right);

public record QuizResultItemDto(string QuestionId, string Type, string Prompt, bool Correct, string? Given, string Answer, string Explanation);

public record QuizResultDto(Guid AttemptId, int Total, int Correct, int Score, IReadOnlyList<QuizResultItemDto> Items, IReadOnlyList<WordDto> WordsToReview);

public class WordQuery
{
    public string? Search { get; set; }
    public string? Category { get; set; }
    public string? Topic { get; set; }
    /// <summary>new | learning | reviewing | mastered | due | favorite | personal</summary>
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
}

public class ReviewRequest
{
    public Guid ItemId { get; set; }
    public VocabRating Rating { get; set; }
    [Range(0, 600)] public int ElapsedSeconds { get; set; }
}

public class QuizRequest
{
    /// <summary>meaning | word | fill-blank | listen | match | scramble | collocation | mixed</summary>
    public string Mode { get; set; } = "mixed";
    /// <summary>due | learned | weak | favorites | topic</summary>
    public string Source { get; set; } = "learned";
    public string? Topic { get; set; }
    public string? Category { get; set; }
    [Range(4, 30)] public int Count { get; set; } = 10;
}

public class QuizSubmitRequest
{
    public Dictionary<string, string?> Answers { get; set; } = [];
    [Range(0, 7200)] public int ElapsedSeconds { get; set; }
}

public class PersonalWordRequest
{
    [Required, StringLength(80, MinimumLength = 1)] public string Word { get; set; } = "";
    [StringLength(20)] public string PartOfSpeech { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 1)] public string MeaningVi { get; set; } = "";
    [StringLength(300)] public string? MeaningEn { get; set; }
    [StringLength(300)] public string? Example { get; set; }
}

public interface IVocabularyService
{
    Task<VocabSummaryDto> SummaryAsync(CancellationToken ct);
    Task<VocabFacetsDto> FacetsAsync(CancellationToken ct);
    Task<PagedResult<WordDto>> WordsAsync(WordQuery q, CancellationToken ct);
    Task<WordDto> GetAsync(Guid id, CancellationToken ct);
    Task<WordDto?> LookupAsync(string text, CancellationToken ct);
    Task<WordDto> LearnAsync(Guid id, CancellationToken ct);
    Task<WordDto> SetFavoriteAsync(Guid id, bool favorite, CancellationToken ct);
    Task<WordDto> AddPersonalAsync(PersonalWordRequest req, CancellationToken ct);
    Task DeletePersonalAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ReviewCardDto>> ReviewQueueAsync(string? topic, string? category, int limit, CancellationToken ct);
    Task<ReviewCardDto> ReviewAsync(ReviewRequest req, CancellationToken ct);
    Task<QuizStartDto> StartQuizAsync(QuizRequest req, CancellationToken ct);
    Task<QuizResultDto> SubmitQuizAsync(Guid attemptId, QuizSubmitRequest req, CancellationToken ct);
    Task<VocabStatsDto> StatsAsync(CancellationToken ct);
    /// <summary>Adds shared words to the learner's notebook (e.g. words taught in a completed lesson).</summary>
    Task AddWordsToNotebookAsync(Guid userId, IEnumerable<string> words, CancellationToken ct);
}

public class VocabularyService(
    IAppDbContext db,
    ICurrentUser me,
    TimeProvider clock,
    IUserClock userClock,
    IStudyTracker study,
    IWeaknessTracker weaknesses,
    IDailyPlanService plans,
    IDashboardService dashboard) : IVocabularyService
{
    public static readonly (string Value, string Label, string[] Levels, bool Academic)[] Categories =
    [
        ("beginner", "Beginner", ["A1"], false),
        ("elementary", "Elementary", ["A2"], false),
        ("pre-ielts", "Pre-IELTS", ["B1"], false),
        ("intermediate", "Intermediate", ["B2"], false),
        ("advanced", "Advanced", ["C1", "C2"], false),
        ("academic", "Academic Vocabulary", [], true),
    ];

    public static readonly (string Value, string Label)[] Topics =
    [
        ("daily-life", "Daily life"), ("education", "Education"), ("environment", "Environment"), ("technology", "Technology"),
        ("health", "Health"), ("society", "Society"), ("work", "Work"), ("business", "Business"), ("travel", "Travel"),
        ("culture", "Culture"), ("government", "Government"), ("science", "Science"), ("crime", "Crime"), ("globalization", "Globalization"),
    ];

    public static string CategoryOf(string level) => level switch
    {
        "A1" => "beginner", "A2" => "elementary", "B1" => "pre-ielts", "B2" => "intermediate", _ => "advanced",
    };

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Shared words plus the current learner's personal words.</summary>
    private IQueryable<VocabularyItem> Visible => db.VocabularyItems.Where(v => v.OwnerUserId == null || v.OwnerUserId == me.Id);

    // ---------------- summary ----------------
    public async Task<VocabSummaryDto> SummaryAsync(CancellationToken ct)
    {
        var tz = await userClock.TimeZoneAsync(me.Id, ct);
        var today = userClock.ToLocalDate(Now, tz);
        var mine = db.UserVocabulary.AsNoTracking().Where(u => u.UserId == me.Id);
        var learned = await mine.CountAsync(u => u.FirstLearnedAt != null, ct);
        var mastered = await mine.CountAsync(u => u.Status == VocabStatus.Mastered, ct);
        var due = await mine.CountAsync(u => u.FirstLearnedAt != null && u.DueAt <= Now, ct);
        var favorites = await mine.CountAsync(u => u.IsFavorite, ct);
        var days = await DailyCountsAsync(14, tz, today, ct);
        var goal = await db.UserPreferences.Where(p => p.UserId == me.Id).Select(p => p.DailyNewWords).FirstOrDefaultAsync(ct);
        var streak = await dashboard.StreakAsync(me.Id, 7, ct);
        return new VocabSummaryDto(await Visible.CountAsync(ct), learned, mastered, due,
            days.Last().NewWords, goal == 0 ? 10 : goal, days.Last().Reviews, streak.Current, favorites, days);
    }

    private async Task<List<DayCountDto>> DailyCountsAsync(int n, TimeZoneInfo tz, DateOnly today, CancellationToken ct)
    {
        var fromUtc = Now.AddDays(-n - 1);
        var reviews = await db.VocabularyReviews.AsNoTracking().Where(r => r.UserId == me.Id && r.CreatedAt >= fromUtc).Select(r => r.CreatedAt).ToListAsync(ct);
        var news = await db.UserVocabulary.AsNoTracking().Where(u => u.UserId == me.Id && u.FirstLearnedAt >= fromUtc).Select(u => u.FirstLearnedAt!.Value).ToListAsync(ct);
        var rByDay = reviews.GroupBy(d => userClock.ToLocalDate(d, tz)).ToDictionary(g => g.Key, g => g.Count());
        var nByDay = news.GroupBy(d => userClock.ToLocalDate(d, tz)).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, n).Select(i => today.AddDays(-(n - 1) + i))
            .Select(d => new DayCountDto(d, rByDay.GetValueOrDefault(d), nByDay.GetValueOrDefault(d))).ToList();
    }

    // ---------------- browse ----------------
    public async Task<VocabFacetsDto> FacetsAsync(CancellationToken ct)
    {
        var rows = await Visible.AsNoTracking().Select(v => new
        {
            v.Level, v.Topic, v.IsAcademic,
            Learned = db.UserVocabulary.Any(u => u.UserId == me.Id && u.ItemId == v.Id && u.FirstLearnedAt != null),
        }).ToListAsync(ct);

        var cats = Categories.Select(c =>
        {
            var match = rows.Where(r => c.Academic ? r.IsAcademic : c.Levels.Contains(r.Level)).ToList();
            return new FacetDto(c.Value, c.Label, match.Count, match.Count(r => r.Learned));
        }).ToList();
        var topics = Topics.Select(t =>
        {
            var match = rows.Where(r => r.Topic == t.Value).ToList();
            return new FacetDto(t.Value, t.Label, match.Count, match.Count(r => r.Learned));
        }).Where(f => f.Count > 0).ToList();
        return new VocabFacetsDto(cats, topics);
    }

    public async Task<PagedResult<WordDto>> WordsAsync(WordQuery q, CancellationToken ct)
    {
        var page = new PageQuery(q.Page, q.PageSize);
        var items = Visible.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            items = items.Where(v => v.Word.ToLower().Contains(s) || v.MeaningVi.ToLower().Contains(s));
        }
        if (Categories.FirstOrDefault(c => c.Value == q.Category) is { Value: not null } cat)
            items = cat.Academic ? items.Where(v => v.IsAcademic) : items.Where(v => cat.Levels.Contains(v.Level));
        if (!string.IsNullOrWhiteSpace(q.Topic)) items = items.Where(v => v.Topic == q.Topic);

        var uid = me.Id;
        var now = Now;
        var mine = db.UserVocabulary.Where(u => u.UserId == uid);
        items = q.Status switch
        {
            "new" => items.Where(v => !mine.Any(u => u.ItemId == v.Id && u.FirstLearnedAt != null)),
            "learning" => items.Where(v => mine.Any(u => u.ItemId == v.Id && u.FirstLearnedAt != null && u.Status == VocabStatus.Learning)),
            "reviewing" => items.Where(v => mine.Any(u => u.ItemId == v.Id && u.Status == VocabStatus.Reviewing)),
            "mastered" => items.Where(v => mine.Any(u => u.ItemId == v.Id && u.Status == VocabStatus.Mastered)),
            "due" => items.Where(v => mine.Any(u => u.ItemId == v.Id && u.FirstLearnedAt != null && u.DueAt <= now)),
            "favorite" => items.Where(v => mine.Any(u => u.ItemId == v.Id && u.IsFavorite)),
            "personal" => items.Where(v => v.OwnerUserId == uid),
            _ => items,
        };

        var total = await items.CountAsync(ct);
        var list = await items.Include(v => v.Examples).OrderBy(v => v.Level).ThenBy(v => v.Word)
            .Skip(page.Skip).Take(page.SafeSize).ToListAsync(ct);
        var states = await StatesAsync(list.Select(v => v.Id), ct);
        return new PagedResult<WordDto>(list.Select(v => ToDto(v, states.GetValueOrDefault(v.Id))).ToList(), page.SafePage, page.SafeSize, total);
    }

    public async Task<WordDto> GetAsync(Guid id, CancellationToken ct)
    {
        var v = await Visible.AsNoTracking().Include(x => x.Examples).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Không tìm thấy từ vựng.");
        var st = await db.UserVocabulary.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == me.Id && u.ItemId == id, ct);
        return ToDto(v, st);
    }

    public async Task<WordDto?> LookupAsync(string text, CancellationToken ct)
    {
        var w = (text ?? "").Trim().ToLowerInvariant().Trim('.', ',', ';', ':', '!', '?', '"', '\'', '(', ')');
        if (w.Length is 0 or > 60) return null;
        // Try the word itself, then simple inflection stems.
        var candidates = new List<string> { w };
        if (w.EndsWith("ies")) candidates.Add(w[..^3] + "y");
        if (w.EndsWith("es")) candidates.Add(w[..^2]);
        if (w.EndsWith('s')) candidates.Add(w[..^1]);
        if (w.EndsWith("ed")) { candidates.Add(w[..^2]); candidates.Add(w[..^1]); }
        if (w.EndsWith("ing")) { candidates.Add(w[..^3]); candidates.Add(w[..^3] + "e"); }

        var items = await Visible.AsNoTracking().Include(v => v.Examples).Where(v => candidates.Contains(v.Word.ToLower())).ToListAsync(ct);
        var v = candidates.Select(c => items.FirstOrDefault(i => i.Word.ToLower() == c)).FirstOrDefault(x => x is not null);
        if (v is null) return null;
        var st = await db.UserVocabulary.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == me.Id && u.ItemId == v.Id, ct);
        return ToDto(v, st);
    }

    // ---------------- notebook ----------------
    public async Task<WordDto> LearnAsync(Guid id, CancellationToken ct)
    {
        await EnsureVisibleAsync(id, ct);
        var st = await GetOrCreateStateAsync(id, ct);
        if (st.FirstLearnedAt is null) { st.FirstLearnedAt = Now; st.DueAt = Now; }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<WordDto> SetFavoriteAsync(Guid id, bool favorite, CancellationToken ct)
    {
        await EnsureVisibleAsync(id, ct);
        var st = await GetOrCreateStateAsync(id, ct);
        st.IsFavorite = favorite;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<WordDto> AddPersonalAsync(PersonalWordRequest r, CancellationToken ct)
    {
        var word = r.Word.Trim();
        var pos = r.PartOfSpeech.Trim().ToLowerInvariant();
        var existing = await Visible.FirstOrDefaultAsync(v => v.Word.ToLower() == word.ToLower() && v.PartOfSpeech == pos, ct);
        if (existing is not null)
            return await LearnAsync(existing.Id, ct); // already in the shared bank or notebook

        var item = new VocabularyItem
        {
            Word = word, PartOfSpeech = pos, MeaningVi = r.MeaningVi.Trim(), MeaningEn = r.MeaningEn?.Trim(),
            Level = "B1", Topic = "personal", OwnerUserId = me.Id,
            Examples = string.IsNullOrWhiteSpace(r.Example) ? [] : [new VocabularyExample { Sentence = r.Example.Trim() }],
        };
        db.VocabularyItems.Add(item);
        db.UserVocabulary.Add(new UserVocabulary { UserId = me.Id, ItemId = item.Id, DueAt = Now, FirstLearnedAt = Now });
        await db.SaveChangesAsync(ct);
        return await GetAsync(item.Id, ct);
    }

    public async Task DeletePersonalAsync(Guid id, CancellationToken ct)
    {
        var item = await db.VocabularyItems.FirstOrDefaultAsync(v => v.Id == id && v.OwnerUserId == me.Id, ct)
                   ?? throw new NotFoundException("Chỉ có thể xóa từ bạn tự thêm.");
        db.VocabularyItems.Remove(item);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddWordsToNotebookAsync(Guid userId, IEnumerable<string> words, CancellationToken ct)
    {
        var list = words.Select(w => w.Trim().ToLowerInvariant()).Where(w => w.Length > 0).Distinct().ToList();
        if (list.Count == 0) return;
        var items = await db.VocabularyItems.Where(v => v.OwnerUserId == null && list.Contains(v.Word.ToLower())).Select(v => v.Id).ToListAsync(ct);
        var have = await db.UserVocabulary.Where(u => u.UserId == userId && items.Contains(u.ItemId)).ToListAsync(ct);
        foreach (var id in items)
        {
            var st = have.FirstOrDefault(h => h.ItemId == id);
            if (st is null) db.UserVocabulary.Add(new UserVocabulary { UserId = userId, ItemId = id, DueAt = Now.AddDays(1), FirstLearnedAt = Now });
            else if (st.FirstLearnedAt is null) { st.FirstLearnedAt = Now; st.DueAt = Now.AddDays(1); }
        }
        await db.SaveChangesAsync(ct);
    }

    // ---------------- review (SRS) ----------------
    public async Task<IReadOnlyList<ReviewCardDto>> ReviewQueueAsync(string? topic, string? category, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 50);
        var now = Now;
        var due = await db.UserVocabulary.AsNoTracking().Include(u => u.Item!).ThenInclude(i => i.Examples)
            .Where(u => u.UserId == me.Id && u.FirstLearnedAt != null && u.DueAt <= now)
            .OrderBy(u => u.DueAt).Take(limit).ToListAsync(ct);
        var cards = due.Select(u => Card(u.Item!, u, false)).ToList();

        var summary = await SummaryAsync(ct);
        var newSlots = Math.Min(limit - cards.Count, Math.Max(0, summary.DailyNewGoal - summary.NewToday));
        if (newSlots > 0)
        {
            var uid = me.Id;
            var q = Visible.AsNoTracking().Include(v => v.Examples)
                .Where(v => !db.UserVocabulary.Any(u => u.UserId == uid && u.ItemId == v.Id && u.FirstLearnedAt != null));
            if (!string.IsNullOrWhiteSpace(topic)) q = q.Where(v => v.Topic == topic);
            if (Categories.FirstOrDefault(c => c.Value == category) is { Value: not null } cat)
                q = cat.Academic ? q.Where(v => v.IsAcademic) : q.Where(v => cat.Levels.Contains(v.Level));
            var startLevel = await RecommendedLevelAsync(ct);
            var fresh = await q.OrderBy(v => string.Compare(v.Level, startLevel) < 0 ? 1 : 0).ThenBy(v => v.Level).ThenBy(v => v.Topic).ThenBy(v => v.Word)
                .Take(newSlots).ToListAsync(ct);
            var states = await StatesAsync(fresh.Select(f => f.Id), ct);
            cards.AddRange(fresh.Select(v => Card(v, states.GetValueOrDefault(v.Id), true)));
        }
        return cards;
    }

    private async Task<string> RecommendedLevelAsync(CancellationToken ct)
    {
        var p = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == me.Id).Select(x => new { x.AssessedLevel, x.SelfReportedLevel }).FirstOrDefaultAsync(ct);
        return (p?.AssessedLevel ?? p?.SelfReportedLevel) switch
        {
            EnglishLevel.Intermediate => "B1",
            EnglishLevel.UpperIntermediate or EnglishLevel.Advanced => "B2",
            EnglishLevel.PreIntermediate => "A2",
            _ => "A1",
        };
    }

    public async Task<ReviewCardDto> ReviewAsync(ReviewRequest r, CancellationToken ct)
    {
        await EnsureVisibleAsync(r.ItemId, ct);
        var st = await GetOrCreateStateAsync(r.ItemId, ct);
        var wasNew = st.FirstLearnedAt is null;
        var prev = st.IntervalDays;
        var res = Srs.Schedule(new SrsState(st.EaseFactor, st.IntervalDays, st.Repetitions, st.Lapses), r.Rating, Now);
        Apply(st, res);
        st.FirstLearnedAt ??= Now;
        if (r.Rating == VocabRating.Again) st.WrongCount++; else st.CorrectCount++;
        db.VocabularyReviews.Add(new VocabularyReview
        {
            UserId = me.Id, UserVocabularyId = st.Id, Quality = res.Quality, Rating = r.Rating, Source = "review",
            PreviousInterval = prev, NewInterval = res.IntervalDays,
        });
        await db.SaveChangesAsync(ct);

        var item = await db.VocabularyItems.AsNoTracking().Include(v => v.Examples).FirstAsync(v => v.Id == r.ItemId, ct);
        await weaknesses.RecordAsync(me.Id, [new TagOutcome($"vocab.{item.Topic}", r.Rating != VocabRating.Again)], ct);
        if (r.ElapsedSeconds > 0) await study.RecordAsync(me.Id, Skill.Vocabulary, "vocab-review", item.Id, Now.AddSeconds(-r.ElapsedSeconds), r.ElapsedSeconds, ct);
        await UpdatePlanAsync(ct);
        return Card(item, st, wasNew);
    }

    private async Task UpdatePlanAsync(CancellationToken ct)
    {
        var now = Now;
        var due = await db.UserVocabulary.CountAsync(u => u.UserId == me.Id && u.FirstLearnedAt != null && u.DueAt <= now, ct);
        var summary = await SummaryAsync(ct);
        var done = due == 0 || summary.ReviewedToday >= Math.Max(10, summary.DailyNewGoal);
        await plans.MarkTargetAsync(me.Id, "vocabulary-review", done ? ProgressStatus.Completed : ProgressStatus.InProgress, ct);
    }

    // ---------------- quiz ----------------
    public async Task<QuizStartDto> StartQuizAsync(QuizRequest r, CancellationToken ct)
    {
        var mode = r.Mode is "mixed" || VocabularyQuiz.Modes.Contains(r.Mode) ? r.Mode : throw new AppValidationException("Dạng bài không hợp lệ.");
        var now = Now;
        var mine = db.UserVocabulary.AsNoTracking().Include(u => u.Item!).ThenInclude(i => i.Examples).Where(u => u.UserId == me.Id);

        List<VocabularyItem> targets = r.Source switch
        {
            "due" => (await mine.Where(u => u.FirstLearnedAt != null && u.DueAt <= now).OrderBy(u => u.DueAt).Take(r.Count).ToListAsync(ct)).Select(u => u.Item!).ToList(),
            "weak" => (await mine.Where(u => u.WrongCount + u.Lapses > 0).OrderByDescending(u => u.WrongCount + u.Lapses).Take(r.Count).ToListAsync(ct)).Select(u => u.Item!).ToList(),
            "favorites" => (await mine.Where(u => u.IsFavorite).Take(r.Count * 3).ToListAsync(ct)).Select(u => u.Item!).ToList(),
            "topic" => await TopicWordsAsync(r, ct),
            _ => (await mine.Where(u => u.FirstLearnedAt != null).OrderBy(u => u.LastReviewedAt).Take(r.Count * 3).ToListAsync(ct)).Select(u => u.Item!).ToList(),
        };
        var rng = Random.Shared;
        targets = targets.OrderBy(_ => rng.Next()).Take(r.Count).ToList();
        var minimum = mode == "match" ? 2 : 4;
        if (targets.Count < minimum)
            throw new AppValidationException(r.Source switch
            {
                "due" => "Hiện chưa có đủ từ đến hạn ôn. Hãy chọn nguồn khác.",
                "weak" => "Bạn chưa có từ hay sai. Hãy làm thêm bài ôn tập.",
                "favorites" => "Bạn cần ít nhất 4 từ yêu thích để làm quiz.",
                "topic" => "Chủ đề này chưa đủ từ để tạo quiz.",
                _ => "Bạn cần học ít nhất 4 từ trước khi làm quiz. Hãy bắt đầu với Flashcards.",
            });

        var pool = await Visible.AsNoTracking().Include(v => v.Examples)
            .Where(v => targets.Select(t => t.Level).Contains(v.Level)).Take(200).ToListAsync(ct);
        var questions = VocabularyQuiz.Build(targets.Select(ToQuizWord).ToList(), pool.Select(ToQuizWord).ToList(), mode, rng);

        var attempt = new VocabularyQuizAttempt
        {
            UserId = me.Id, Mode = mode, Total = questions.Sum(q => q.Type == "match" ? q.Left.Count : 1),
            QuestionsJson = JsonSerializer.Serialize(questions, Json.Options),
        };
        db.VocabularyQuizAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        return new QuizStartDto(attempt.Id, mode, questions.Select(q => new QuizQuestionDto(q.Id, q.Type, q.Prompt, q.Options, q.AudioText, q.Letters, q.Left, q.Right)).ToList());
    }

    private async Task<List<VocabularyItem>> TopicWordsAsync(QuizRequest r, CancellationToken ct)
    {
        var q = Visible.AsNoTracking().Include(v => v.Examples).AsQueryable();
        if (!string.IsNullOrWhiteSpace(r.Topic)) q = q.Where(v => v.Topic == r.Topic);
        if (Categories.FirstOrDefault(c => c.Value == r.Category) is { Value: not null } cat)
            q = cat.Academic ? q.Where(v => v.IsAcademic) : q.Where(v => cat.Levels.Contains(v.Level));
        return await q.Take(r.Count * 3).ToListAsync(ct);
    }

    public async Task<QuizResultDto> SubmitQuizAsync(Guid attemptId, QuizSubmitRequest r, CancellationToken ct)
    {
        var a = await db.VocabularyQuizAttempts.FirstOrDefaultAsync(x => x.Id == attemptId && x.UserId == me.Id, ct)
                ?? throw new NotFoundException("Không tìm thấy bài quiz.");
        if (a.SubmittedAt is not null) throw new ConflictException("Bài quiz đã được nộp.");

        var questions = JsonSerializer.Deserialize<List<QuizQuestion>>(a.QuestionsJson, Json.Options) ?? [];
        var grades = VocabularyQuiz.Grade(questions, r.Answers);
        a.Correct = grades.Sum(g => g.Points);
        a.Total = grades.Sum(g => g.MaxPoints);
        a.SubmittedAt = Now;
        a.AnswersJson = JsonSerializer.Serialize(r.Answers, Json.Options);

        // Update spaced repetition: wrong words come back now, correct counts are tracked.
        var outcomes = grades.SelectMany(g => g.Words).GroupBy(w => w.ItemId).ToDictionary(g => g.Key, g => g.All(x => x.Correct));
        var states = await db.UserVocabulary.Where(u => u.UserId == me.Id && outcomes.Keys.Contains(u.ItemId)).ToListAsync(ct);
        var items = await db.VocabularyItems.AsNoTracking().Include(v => v.Examples).Where(v => outcomes.Keys.Contains(v.Id)).ToListAsync(ct);
        foreach (var (itemId, ok) in outcomes)
        {
            var st = states.FirstOrDefault(s => s.ItemId == itemId);
            if (st is null)
            {
                if (ok) continue; // correct on a word not in the notebook: nothing to schedule
                st = new UserVocabulary { UserId = me.Id, ItemId = itemId, DueAt = Now };
                db.UserVocabulary.Add(st);
            }
            if (ok) st.CorrectCount++;
            else
            {
                st.WrongCount++;
                var prev = st.IntervalDays;
                var res = Srs.Schedule(new SrsState(st.EaseFactor, st.IntervalDays, st.Repetitions, st.Lapses), VocabRating.Again, Now);
                Apply(st, res);
                st.DueAt = Now; // available immediately in "review the words you got wrong"
                st.FirstLearnedAt ??= Now;
                db.VocabularyReviews.Add(new VocabularyReview
                {
                    UserId = me.Id, UserVocabularyId = st.Id, Quality = res.Quality, Rating = VocabRating.Again, Source = "quiz",
                    PreviousInterval = prev, NewInterval = 0,
                });
            }
        }
        await db.SaveChangesAsync(ct);

        await weaknesses.RecordAsync(me.Id, outcomes.Select(o => new TagOutcome($"vocab.{items.First(i => i.Id == o.Key).Topic}", o.Value)), ct);
        if (r.ElapsedSeconds > 0) await study.RecordAsync(me.Id, Skill.Vocabulary, "vocab-quiz", a.Id, Now.AddSeconds(-r.ElapsedSeconds), r.ElapsedSeconds, ct);
        await UpdatePlanAsync(ct);

        var wrongIds = outcomes.Where(o => !o.Value).Select(o => o.Key).ToHashSet();
        var allStates = await StatesAsync(wrongIds, ct);
        return new QuizResultDto(a.Id, a.Total, a.Correct, a.Total == 0 ? 0 : (int)Math.Round(100.0 * a.Correct / a.Total),
            grades.Select(g => new QuizResultItemDto(g.QuestionId, g.Type, questions.First(q => q.Id == g.QuestionId).Prompt, g.Correct, g.Given, g.Answer, g.Explanation)).ToList(),
            items.Where(i => wrongIds.Contains(i.Id)).Select(i => ToDto(i, allStates.GetValueOrDefault(i.Id))).ToList());
    }

    // ---------------- stats ----------------
    public async Task<VocabStatsDto> StatsAsync(CancellationToken ct)
    {
        var tz = await userClock.TimeZoneAsync(me.Id, ct);
        var today = userClock.ToLocalDate(Now, tz);
        var mine = db.UserVocabulary.AsNoTracking().Where(u => u.UserId == me.Id && u.FirstLearnedAt != null);
        var counts = await mine.GroupBy(u => u.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var now = Now;
        var due = await mine.CountAsync(u => u.DueAt <= now, ct);

        var since = now.AddDays(-30);
        var reviews = await db.VocabularyReviews.AsNoTracking().Where(r => r.UserId == me.Id && r.CreatedAt >= since).Select(r => r.Rating).ToListAsync(ct);
        decimal? retention = reviews.Count == 0 ? null : Math.Round(100m * reviews.Count(x => x != VocabRating.Again) / reviews.Count, 1);

        var weak = await mine.Include(u => u.Item).Where(u => u.WrongCount + u.Lapses > 0)
            .OrderByDescending(u => u.WrongCount + u.Lapses).Take(10)
            .Select(u => new WeakWordDto(u.ItemId, u.Item!.Word, u.Item.MeaningVi, u.WrongCount, u.Lapses, u.Status, u.DueAt)).ToListAsync(ct);

        var daily = await DailyCountsAsync(84, tz, today, ct);
        var weekly = daily.GroupBy(d => d.Date.AddDays(-(((int)d.Date.DayOfWeek + 6) % 7)))
            .Select(g => new WeekCountDto(g.Key, g.Sum(x => x.Reviews), g.Sum(x => x.NewWords))).ToList();
        var quizzes = await db.VocabularyQuizAttempts.AsNoTracking().Where(q => q.UserId == me.Id && q.SubmittedAt != null)
            .OrderByDescending(q => q.CreatedAt).Take(8).Select(q => new QuizHistoryDto(q.Id, q.Mode, q.Total, q.Correct, q.CreatedAt)).ToListAsync(ct);

        int C(VocabStatus s) => counts.FirstOrDefault(c => c.Key == s)?.N ?? 0;
        return new VocabStatsDto(C(VocabStatus.Learning), C(VocabStatus.Reviewing), C(VocabStatus.Mastered), due, retention, reviews.Count,
            weak, daily.TakeLast(30).ToList(), weekly.TakeLast(12).ToList(), quizzes);
    }

    // ---------------- helpers ----------------
    private async Task EnsureVisibleAsync(Guid id, CancellationToken ct)
    {
        if (!await Visible.AnyAsync(v => v.Id == id, ct)) throw new NotFoundException("Không tìm thấy từ vựng.");
    }

    private async Task<UserVocabulary> GetOrCreateStateAsync(Guid itemId, CancellationToken ct)
    {
        var st = await db.UserVocabulary.FirstOrDefaultAsync(u => u.UserId == me.Id && u.ItemId == itemId, ct);
        if (st is not null) return st;
        st = new UserVocabulary { UserId = me.Id, ItemId = itemId, DueAt = Now };
        db.UserVocabulary.Add(st);
        return st;
    }

    private async Task<Dictionary<Guid, UserVocabulary>> StatesAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        return await db.UserVocabulary.AsNoTracking().Where(u => u.UserId == me.Id && list.Contains(u.ItemId)).ToDictionaryAsync(u => u.ItemId, ct);
    }

    private static void Apply(UserVocabulary st, SrsResult res)
    {
        st.EaseFactor = res.Ease;
        st.IntervalDays = res.IntervalDays;
        st.Repetitions = res.Repetitions;
        st.Lapses = res.Lapses;
        st.DueAt = res.DueAt;
        st.Status = res.Status;
        st.LastReviewedAt = DateTime.UtcNow;
    }

    private ReviewCardDto Card(VocabularyItem v, UserVocabulary? st, bool isNew)
    {
        var s = new SrsState(st?.EaseFactor ?? 2.5, st?.IntervalDays ?? 0, st?.Repetitions ?? 0, st?.Lapses ?? 0);
        var intervals = Enum.GetValues<VocabRating>().ToDictionary(r => r, r => Srs.Preview(s, r, Now));
        return new ReviewCardDto(ToDto(v, st), isNew, intervals);
    }

    private static QuizWord ToQuizWord(VocabularyItem v) =>
        new(v.Id, v.Word, v.PartOfSpeech, v.MeaningVi, v.Examples.FirstOrDefault()?.Sentence, v.Collocations, v.Topic);

    public static WordDto ToDto(VocabularyItem v, UserVocabulary? st) => new(
        v.Id, v.Word, v.Phonetic, v.PartOfSpeech, v.MeaningVi, v.MeaningEn, v.Level, v.IsAcademic ? "academic" : CategoryOf(v.Level),
        v.Topic, v.IsAcademic, v.OwnerUserId is not null, v.Collocations, v.Synonyms, v.Antonyms,
        v.Examples.Select(e => new ExampleDto(e.Sentence, e.TranslationVi)).ToList(),
        st is null ? null : new WordStateDto(st.Status, st.DueAt, st.IntervalDays, st.Repetitions, st.Lapses, st.IsFavorite,
            st.CorrectCount, st.WrongCount, st.FirstLearnedAt, st.LastReviewedAt));
}
