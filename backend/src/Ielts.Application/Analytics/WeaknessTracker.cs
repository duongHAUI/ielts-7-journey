using Ielts.Application.Common;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Analytics;

public record TagInfo(string Tag, string Label, Skill Skill);

/// <summary>Human-readable labels for knowledge tags (loaded from content/tags.json).</summary>
public interface ITagCatalog
{
    TagInfo Get(string tag);
    /// <summary>Tags that describe knowledge (not difficulty/level markers).</summary>
    bool IsKnowledgeTag(string tag);
}

public record TagOutcome(string Tag, bool Correct);

public interface IWeaknessTracker
{
    /// <summary>Aggregates right/wrong outcomes per knowledge tag into <see cref="UserWeakness"/>.</summary>
    Task RecordAsync(Guid userId, IEnumerable<TagOutcome> outcomes, CancellationToken ct);
}

public class WeaknessTracker(IAppDbContext db, ITagCatalog tags, TimeProvider clock) : IWeaknessTracker
{
    /// <summary>Consecutive correct answers needed to mark a weakness as resolved.</summary>
    public const int ResolveStreak = 3;

    public async Task RecordAsync(Guid userId, IEnumerable<TagOutcome> outcomes, CancellationToken ct)
    {
        var grouped = outcomes
            .Where(o => tags.IsKnowledgeTag(o.Tag))
            .GroupBy(o => o.Tag)
            .ToDictionary(g => g.Key, g => g.ToList());
        if (grouped.Count == 0) return;

        var keys = grouped.Keys.ToList();
        var existing = await db.UserWeaknesses
            .Where(w => w.UserId == userId && keys.Contains(w.Tag))
            .ToDictionaryAsync(w => w.Tag, ct);
        var now = clock.GetUtcNow().UtcDateTime;

        foreach (var (tag, list) in grouped)
        {
            existing.TryGetValue(tag, out var w);
            foreach (var o in list)
            {
                if (!o.Correct)
                {
                    if (w is null)
                    {
                        var info = tags.Get(tag);
                        w = new UserWeakness { UserId = userId, Tag = tag, Label = info.Label, Skill = info.Skill };
                        db.UserWeaknesses.Add(w);
                        existing[tag] = w;
                    }
                    w.ErrorCount++;
                    w.CorrectStreak = 0;
                    w.LastSeenAt = now;
                    w.Status = WeaknessStatus.Active;
                }
                else if (w is not null && w.Status != WeaknessStatus.Resolved)
                {
                    w.CorrectStreak++;
                    w.Status = w.CorrectStreak >= ResolveStreak ? WeaknessStatus.Resolved : WeaknessStatus.Improving;
                }
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
