using Ielts.Domain.Common;

namespace Ielts.Domain.Analytics;

public enum AssessmentSource { Placement, Lesson, MockTest, Writing, Speaking, Vocabulary }

/// <summary>Historical skill measurement (append-only). Band is an estimate, never authoritative.</summary>
public class SkillAssessment : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Skill Skill { get; set; }
    public decimal? Band { get; set; }
    /// <summary>0..100 percentage when a band is not meaningful (e.g. placement grammar).</summary>
    public decimal? Percent { get; set; }
    public AssessmentSource Source { get; set; }
    public Guid? SourceId { get; set; }
    public bool IsDemo { get; set; }
    public DateTime AssessedAt { get; set; }
}

public class LearningEvent : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Type { get; set; } = "";          // lesson.completed, writing.evaluated, ...
    public string PayloadJson { get; set; } = "{}";
    public DateTime OccurredAt { get; set; }
}

public enum WeaknessStatus { Active, Improving, Resolved }

/// <summary>Aggregated recurring mistake keyed by knowledge tag (e.g. grammar.past-simple).</summary>
public class UserWeakness : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Tag { get; set; } = "";
    public Skill Skill { get; set; }
    public string Label { get; set; } = "";
    public int ErrorCount { get; set; }
    public int CorrectStreak { get; set; }
    public DateTime LastSeenAt { get; set; }
    public WeaknessStatus Status { get; set; }
}

public enum RecommendationStatus { Active, Done, Dismissed }

public class Recommendation : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Type { get; set; } = "lesson";    // lesson, review, writing, speaking, test
    public Guid? LessonId { get; set; }
    public string Title { get; set; } = "";
    public string Reason { get; set; } = "";
    public int Priority { get; set; }
    public string? Tag { get; set; }
    public RecommendationStatus Status { get; set; }
}
