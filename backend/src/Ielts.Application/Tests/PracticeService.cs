using Ielts.Application.Common;
using Ielts.Domain.Common;
using Ielts.Domain.Tests;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Tests;

public record TypePerformanceDto(QuestionType Type, int Correct, int Total, decimal Percent);

public record PartPerformanceDto(string Part, int Correct, int Total, decimal Percent);

public record PracticeHistoryItemDto(Guid AttemptId, Guid TestId, string Title, string Level, AttemptMode Mode, DateTime SubmittedAt, int Correct, int Total, decimal Percent, decimal? Band, int DurationSeconds);

public record PracticeSummaryDto(
    Skill Skill, int AvailableTests, int CompletedTests, int Attempts, int PracticeMinutes,
    PracticeHistoryItemDto? Latest, decimal? LatestBand, decimal? BestPercent, decimal? AverageAccuracy, int? AverageReadingWpm,
    IReadOnlyList<PartPerformanceDto> Parts, IReadOnlyList<TypePerformanceDto> QuestionTypes,
    IReadOnlyList<TypePerformanceDto> WeakTypes, IReadOnlyList<PracticeHistoryItemDto> History);

public interface IPracticeService
{
    Task<PracticeSummaryDto> SummaryAsync(Skill skill, CancellationToken ct);
}

/// <summary>Per-skill practice analytics computed from real submitted attempts (no estimates without data).</summary>
public class PracticeService(IAppDbContext db, ICurrentUser me) : IPracticeService
{
    public async Task<PracticeSummaryDto> SummaryAsync(Skill skill, CancellationToken ct)
    {
        var category = skill switch
        {
            Skill.Listening => TestCategory.Listening,
            Skill.Reading => TestCategory.Reading,
            _ => throw new AppValidationException("Chỉ hỗ trợ Listening hoặc Reading."),
        };
        var available = await db.Tests.CountAsync(t => t.IsPublished && t.Category == category, ct);

        var attempts = await db.TestAttempts.AsNoTracking()
            .Where(a => a.UserId == me.Id && a.Status == AttemptStatus.Submitted && a.Test!.Category == category)
            .OrderByDescending(a => a.SubmittedAt)
            .Select(a => new
            {
                a.Id, a.TestId, a.Test!.Title, a.Test.Level, a.Mode, SubmittedAt = a.SubmittedAt!.Value, a.ElapsedSeconds,
                Correct = a.Result!.Correct, Total = a.Result.TotalAutoScored, Band = a.Result.OverallBand,
                Words = a.Test.Sections.Where(s => s.Passage != null).Select(s => s.Passage!.Length).Sum(),
            })
            .ToListAsync(ct);

        var history = attempts.Select(a => new PracticeHistoryItemDto(a.Id, a.TestId, a.Title, a.Level, a.Mode, a.SubmittedAt, a.Correct, a.Total,
            a.Total == 0 ? 0 : Math.Round(100m * a.Correct / a.Total, 1), a.Band, a.ElapsedSeconds)).ToList();

        // Per question type and per part (section title like "Section 1") accuracy across all answers.
        var answers = await db.TestAnswers.AsNoTracking()
            .Where(x => x.Attempt!.UserId == me.Id && x.Attempt.Status == AttemptStatus.Submitted && x.Attempt.Test!.Category == category && x.IsCorrect != null)
            .Select(x => new { x.Question!.Type, x.IsCorrect, Part = x.Question.Section!.Title, x.Attempt!.Test!.Level })
            .ToListAsync(ct);
        var types = answers.GroupBy(x => x.Type)
            .Select(g => new TypePerformanceDto(g.Key, g.Count(x => x.IsCorrect == true), g.Count(), Math.Round(100m * g.Count(x => x.IsCorrect == true) / g.Count(), 1)))
            .OrderBy(t => t.Percent).ToList();
        var parts = answers.Where(x => x.Level == "IELTS")
            .GroupBy(x => x.Part.StartsWith("Section", StringComparison.OrdinalIgnoreCase) || x.Part.StartsWith("Passage", StringComparison.OrdinalIgnoreCase) ? x.Part.Split(' ', 3).Take(2).Aggregate((p, c) => p + " " + c) : x.Part)
            .Select(g => new PartPerformanceDto(g.Key, g.Count(x => x.IsCorrect == true), g.Count(), Math.Round(100m * g.Count(x => x.IsCorrect == true) / g.Count(), 1)))
            .OrderBy(p => p.Part).ToList();

        var minutes = await db.StudySessions.Where(s => s.UserId == me.Id && s.Skill == skill).SumAsync(s => (int?)s.DurationSeconds, ct) ?? 0;

        // Reading speed: characters/5.5 ≈ words, over the time spent on the attempt.
        var wpm = skill == Skill.Reading
            ? attempts.Where(a => a.Words > 0 && a.ElapsedSeconds >= 30).Select(a => a.Words / 5.5 / (a.ElapsedSeconds / 60.0)).DefaultIfEmpty().Average()
            : 0;

        return new PracticeSummaryDto(skill, available, attempts.Select(a => a.TestId).Distinct().Count(), attempts.Count, minutes / 60,
            history.FirstOrDefault(),
            attempts.Where(a => a.Band != null).Select(a => a.Band).FirstOrDefault(),
            history.Count == 0 ? null : history.Max(h => h.Percent),
            history.Count == 0 ? null : Math.Round(history.Average(h => h.Percent), 1),
            wpm > 0 ? (int)Math.Round(wpm) : null,
            parts, types, types.Where(t => t.Total >= 3 && t.Percent < 60).Take(4).ToList(), history.Take(15).ToList());
    }
}
