using Ielts.Domain.Common;

namespace Ielts.Domain.Learning;

public class LearningStage : Entity, ISeedable
{
    public int Order { get; set; }
    public string Code { get; set; } = "";          // foundation, elementary, ...
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Description { get; set; } = "";
    public string BandLabel { get; set; } = "";     // e.g. "3.0 – 4.0" (orientation only)
    public int EstimatedHours { get; set; }
    public List<string> Goals { get; set; } = [];
    public bool IsSeed { get; set; }

    public List<LearningModule> Modules { get; set; } = [];
}

public class LearningModule : Entity, ISeedable
{
    public Guid StageId { get; set; }
    public LearningStage? Stage { get; set; }
    public int Order { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public Skill Skill { get; set; }
    public bool IsSeed { get; set; }

    public List<Lesson> Lessons { get; set; } = [];
}

public class Lesson : Entity, ISeedable
{
    public Guid ModuleId { get; set; }
    public LearningModule? Module { get; set; }
    public int Order { get; set; }
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public Skill Skill { get; set; }
    public LessonType Type { get; set; }
    public Difficulty Difficulty { get; set; }
    public int EstimatedMinutes { get; set; }
    /// <summary>Knowledge tags, e.g. "grammar.past-simple". Used to match weaknesses to lessons.</summary>
    public List<string> Tags { get; set; } = [];
    /// <summary>Minimum quiz score (0-100) to count as mastered.</summary>
    public int PassScore { get; set; } = 70;
    public bool IsSeed { get; set; }
    public string? ContentHash { get; set; }

    public List<LessonContent> Contents { get; set; } = [];
}

public class LessonContent : Entity
{
    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    public int Order { get; set; }
    public LessonContentKind Kind { get; set; }
    /// <summary>Kind-specific JSON payload (markdown text, quiz items, audio ref...).</summary>
    public string BodyJson { get; set; } = "{}";
}

public class LessonProgress : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    public ProgressStatus Status { get; set; }
    public int? BestScore { get; set; }
    public int? LastScore { get; set; }
    public int Attempts { get; set; }
    public int TimeSpentSeconds { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>The roadmap generated for a user. A new row is created on regeneration (history kept).</summary>
public class UserRoadmap : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public int Version { get; set; }
    public bool IsActive { get; set; }
    public int StartStageOrder { get; set; }
    public List<string> PrioritySkills { get; set; } = [];
    public int DailyMinutes { get; set; }
    public int StudyDaysPerWeek { get; set; }
    public int EstimatedWeeks { get; set; }
    /// <summary>Human-readable reasoning shown to the learner (why this roadmap).</summary>
    public string Rationale { get; set; } = "";
    public DateTime? ConfirmedAt { get; set; }
}

public class DailyStudyPlan : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    /// <summary>Local date in the user's time zone.</summary>
    public DateOnly Date { get; set; }
    public int TotalMinutes { get; set; }
    public List<DailyStudyTask> Tasks { get; set; } = [];
}

public class DailyStudyTask : Entity
{
    public Guid PlanId { get; set; }
    public DailyStudyPlan? Plan { get; set; }
    public int Order { get; set; }
    public Skill Skill { get; set; }
    public string Title { get; set; } = "";
    public string Reason { get; set; } = "";
    public int Minutes { get; set; }
    public ProgressStatus Status { get; set; }
    /// <summary>lesson | vocabulary-review | writing | speaking | mock-test</summary>
    public string TargetType { get; set; } = "lesson";
    public Guid? LessonId { get; set; }
    public string? TargetUrl { get; set; }
}

public class StudySession : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Skill Skill { get; set; }
    public string Activity { get; set; } = "";     // lesson, vocab-review, writing, speaking, test
    public Guid? ReferenceId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public int DurationSeconds { get; set; }
    /// <summary>Local date (user tz) — used for streaks/calendar.</summary>
    public DateOnly LocalDate { get; set; }
}
