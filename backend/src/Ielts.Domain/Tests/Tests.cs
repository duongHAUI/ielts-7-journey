using Ielts.Domain.Common;

namespace Ielts.Domain.Tests;

public enum TestCategory { Placement, Listening, Reading, Writing, Speaking, Full, Practice }

public enum QuestionType
{
    MultipleChoice,
    MultipleSelect,
    TrueFalseNotGiven,
    YesNoNotGiven,
    MatchingHeadings,
    MatchingInformation,
    Matching,
    SentenceCompletion,
    FormCompletion,
    NoteCompletion,
    ShortAnswer,
    TableCompletion,
    MapLabelling,
    MatchingFeatures,
    MatchingSentenceEndings,
    SummaryCompletion,
    WritingTask,
    SpeakingPrompt,
}

public enum AttemptStatus { InProgress, Submitted, Abandoned }

/// <summary>Practice: replay audio, change speed, no time limit. Exam: official timing and single playback.</summary>
public enum AttemptMode { Practice, Exam }

public class Test : Entity, ISeedable
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public TestCategory Category { get; set; }
    public Difficulty Difficulty { get; set; }
    public int DurationMinutes { get; set; }
    public bool IsPublished { get; set; } = true;
    public bool IsSeed { get; set; }
    /// <summary>
    /// Scoring configuration (JSON). Per skill: raw-score → band conversion table.
    /// Lets each test set define its own conversion instead of a hard-coded formula.
    /// </summary>
    public string ScoringConfigJson { get; set; } = "{}";
    public List<string> Topics { get; set; } = [];
    /// <summary>Beginner | Elementary | IELTS — used to group practice content.</summary>
    public string Level { get; set; } = "IELTS";
    /// <summary>Academic | General (mock tests).</summary>
    public string Format { get; set; } = "Academic";
    /// <summary>Hash of the imported content file; seeding skips unchanged tests.</summary>
    public string? ContentHash { get; set; }

    public List<TestSection> Sections { get; set; } = [];
}

public class TestSection : Entity
{
    public Guid TestId { get; set; }
    public Test? Test { get; set; }
    public int Order { get; set; }
    public Skill Skill { get; set; }
    public string Title { get; set; } = "";
    public string Instructions { get; set; } = "";
    /// <summary>Reading passage (markdown).</summary>
    public string? Passage { get; set; }
    /// <summary>Listening audio URL/object key. When null, frontend may use TTS of the transcript (flagged).</summary>
    public string? AudioUrl { get; set; }
    public string? Transcript { get; set; }
    public int? DurationMinutes { get; set; }

    public List<Question> Questions { get; set; } = [];
}

public class Question : Entity
{
    public Guid SectionId { get; set; }
    public TestSection? Section { get; set; }
    public int Order { get; set; }
    public int Number { get; set; }
    public QuestionType Type { get; set; }
    public string? GroupInstruction { get; set; }
    public string Prompt { get; set; } = "";
    /// <summary>All accepted answers (case/space-insensitive). For multi-select: every key required.</summary>
    public List<string> AcceptedAnswers { get; set; } = [];
    public string Explanation { get; set; } = "";
    public decimal Points { get; set; } = 1;
    public List<string> Tags { get; set; } = [];
    /// <summary>Exact quote from the passage/transcript that proves the answer (highlighted after submission).</summary>
    public string? Evidence { get; set; }
    /// <summary>Extra settings: word limit, etc.</summary>
    public string MetaJson { get; set; } = "{}";

    public List<QuestionOption> Options { get; set; } = [];
}

public class QuestionOption : Entity
{
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public int Order { get; set; }
    public string Key { get; set; } = "";
    public string Text { get; set; } = "";
}

public class TestAttempt : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid TestId { get; set; }
    public Test? Test { get; set; }
    public AttemptStatus Status { get; set; }
    public AttemptMode Mode { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int ElapsedSeconds { get; set; }
    public Guid? CurrentQuestionId { get; set; }

    public List<TestAnswer> Answers { get; set; } = [];
    public TestResult? Result { get; set; }
}

public class TestAnswer : Entity
{
    public Guid AttemptId { get; set; }
    public TestAttempt? Attempt { get; set; }
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public string? Value { get; set; }
    public bool IsFlagged { get; set; }
    public bool? IsCorrect { get; set; }
    public decimal? PointsAwarded { get; set; }
}

public class TestResult : Entity
{
    public Guid AttemptId { get; set; }
    public TestAttempt? Attempt { get; set; }
    public int Correct { get; set; }
    public int Incorrect { get; set; }
    public int Unanswered { get; set; }
    public int TotalAutoScored { get; set; }
    public decimal? OverallBand { get; set; }
    /// <summary>[{skill, correct, total, rawScore, band, percent}]</summary>
    public string SkillScoresJson { get; set; } = "[]";
    /// <summary>[{tag, label, wrong, total}]</summary>
    public string WeaknessesJson { get; set; } = "[]";
    public List<string> RecommendedTags { get; set; } = [];
    /// <summary>Sections requiring separate evaluation (writing/speaking) and whether they are done.</summary>
    public string PendingJson { get; set; } = "[]";
}
