using Ielts.Application.Common;
using Ielts.Application.Tests;
using Ielts.Domain.Common;
using Ielts.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Learning;

/// <summary>Resolves the learner's local date (streaks, daily plans) from their time zone preference.</summary>
public interface IUserClock
{
    Task<TimeZoneInfo> TimeZoneAsync(Guid userId, CancellationToken ct);
    Task<DateOnly> TodayAsync(Guid userId, CancellationToken ct);
    DateOnly ToLocalDate(DateTime utc, TimeZoneInfo tz);
}

public class UserClock(IAppDbContext db, TimeProvider clock) : IUserClock
{
    public async Task<TimeZoneInfo> TimeZoneAsync(Guid userId, CancellationToken ct)
    {
        var id = await db.UserPreferences.Where(p => p.UserId == userId).Select(p => p.TimeZone).FirstOrDefaultAsync(ct);
        return Resolve(id);
    }

    public async Task<DateOnly> TodayAsync(Guid userId, CancellationToken ct) =>
        ToLocalDate(clock.GetUtcNow().UtcDateTime, await TimeZoneAsync(userId, ct));

    public DateOnly ToLocalDate(DateTime utc, TimeZoneInfo tz) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz));

    public static TimeZoneInfo Resolve(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz)) return tz;
        return TimeZoneInfo.TryFindSystemTimeZoneById("Asia/Ho_Chi_Minh", out var vn) ? vn : TimeZoneInfo.Utc;
    }
}

public interface IStudyTracker
{
    Task RecordAsync(Guid userId, Skill skill, string activity, Guid? referenceId, DateTime startedAtUtc, int durationSeconds, CancellationToken ct);
}

public class StudyTracker(IAppDbContext db, IUserClock userClock, TimeProvider clock) : IStudyTracker
{
    /// <summary>Upper bound for a single session so an idle open tab cannot inflate study time.</summary>
    public const int MaxSessionSeconds = 3 * 3600;

    public async Task RecordAsync(Guid userId, Skill skill, string activity, Guid? referenceId, DateTime startedAtUtc, int durationSeconds, CancellationToken ct)
    {
        var seconds = Math.Clamp(durationSeconds, 0, MaxSessionSeconds);
        var tz = await userClock.TimeZoneAsync(userId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        db.StudySessions.Add(new StudySession
        {
            UserId = userId,
            Skill = skill,
            Activity = activity,
            ReferenceId = referenceId,
            StartedAt = startedAtUtc,
            EndedAt = now,
            DurationSeconds = seconds,
            LocalDate = userClock.ToLocalDate(now, tz),
        });
        await db.SaveChangesAsync(ct);
    }
}

public interface ILessonRecommender
{
    /// <summary>Lessons covering the given knowledge tags, limited to stages the learner can access.</summary>
    Task<IReadOnlyList<LessonRefDto>> ForTagsAsync(IReadOnlyCollection<string> tags, int limit, CancellationToken ct);
}

public class LessonRecommender(IAppDbContext db, ICurrentUser me) : ILessonRecommender
{
    public async Task<IReadOnlyList<LessonRefDto>> ForTagsAsync(IReadOnlyCollection<string> tags, int limit, CancellationToken ct)
    {
        if (tags.Count == 0) return [];
        var tagList = tags.ToList();

        var maxStage = await MaxAccessibleStageAsync(ct);
        var candidates = await db.Lessons.AsNoTracking()
            .Where(l => l.Tags.Any(t => tagList.Contains(t)) && l.Module!.Stage!.Order <= maxStage)
            .Select(l => new { l.Id, l.Slug, l.Title, l.Skill, l.EstimatedMinutes, l.Tags, StageOrder = l.Module!.Stage!.Order, l.Module.Order, LessonOrder = l.Order })
            .ToListAsync(ct);

        // Rank: more matching tags first, then earlier (more fundamental) lessons.
        return candidates
            .Select(c => new { c, Match = c.Tags.Count(tagList.Contains) })
            .OrderByDescending(x => x.Match).ThenBy(x => x.c.StageOrder).ThenBy(x => x.c.Order).ThenBy(x => x.c.LessonOrder)
            .Take(limit)
            .Select(x => new LessonRefDto(x.c.Id, x.c.Slug, x.c.Title, x.c.Skill, x.c.EstimatedMinutes,
                $"Ôn lại: {string.Join(", ", x.c.Tags.Where(tagList.Contains).Take(2))}"))
            .ToList();
    }

    private async Task<int> MaxAccessibleStageAsync(CancellationToken ct)
    {
        if (!me.IsAuthenticated) return 1;
        var roadmap = await db.UserRoadmaps.AsNoTracking()
            .Where(r => r.UserId == me.Id && r.IsActive).Select(r => (int?)r.StartStageOrder).FirstOrDefaultAsync(ct);
        // Learners can always review anything up to one stage beyond where they started.
        return (roadmap ?? 1) + 1;
    }
}
