using System.ComponentModel.DataAnnotations;
using Ielts.Application.Tests;
using Ielts.Domain.Common;
using Ielts.Domain.Writing;

namespace Ielts.Application.Writing;

public record PromptDto(
    Guid Id, string Slug, WritingTaskType TaskType, string Level, string Title, string PromptText, string? VisualJson, string Topic,
    Difficulty Difficulty, int MinWords, int SuggestedMinutes, IReadOnlyList<string> Guidance, IReadOnlyList<string> UsefulPhrases,
    int Attempts, decimal? BestBand);

public record RevisionDto(Guid Id, int VersionNumber, RevisionSource Source, int WordCount, string? Note, DateTime CreatedAt, string? Text);

public record CorrectionDto(
    Guid Id, int SentenceIndex, string Original, string Suggested, string Category, CorrectionKind Kind, Severity Severity,
    string Explanation, string WhyBetter, string? StudyTopic, string? Tag, bool IsResolved, string? LearnerRewrite);

public record EvaluationDto(
    Guid Id, Guid RevisionId, int RevisionVersion, string Provider, string Model, bool IsDemo, DateTime CreatedAt,
    decimal OverallBand, decimal TaskScore, decimal CoherenceCohesion, decimal LexicalResource, decimal Grammar,
    string TaskCriterionName, string Summary, IReadOnlyList<string> Strengths, IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> TaskIssues, IReadOnlyList<string> StructureIssues, IReadOnlyList<string> Improvements,
    string VocabularyJson, string GrammarJson, string StructureJson, string PlanJson,
    IReadOnlyList<CorrectionDto> Corrections, IReadOnlyList<LessonRefDto> RecommendedLessons, string Language);

public record SubmissionDto(
    Guid Id, Guid? PromptId, WritingTaskType TaskType, string PromptText, string? VisualJson, string Title, int MinWords, int SuggestedMinutes,
    IReadOnlyList<string> Guidance, IReadOnlyList<string> UsefulPhrases, string CurrentText, int WordCount, WritingStatus Status,
    DateTime? SubmittedAt, int TimeSpentSeconds, DateTime UpdatedAt, IReadOnlyList<RevisionDto> Revisions, EvaluationDto? LatestEvaluation,
    IReadOnlyList<EvaluationSummaryDto> EvaluationHistory, bool AiConfigured, bool DemoAllowed);

public record EvaluationSummaryDto(Guid Id, int RevisionVersion, decimal OverallBand, bool IsDemo, DateTime CreatedAt);

public record SubmissionListItemDto(
    Guid Id, string Title, WritingTaskType TaskType, WritingStatus Status, int WordCount, decimal? LatestBand, bool LatestIsDemo,
    int Versions, DateTime UpdatedAt, int OpenMajorCorrections);

public record BandPointDto(DateTime Date, decimal Overall, decimal Task, decimal Coherence, decimal Lexical, decimal Grammar, bool IsDemo, Guid SubmissionId);

public record ErrorStatDto(string Key, string Label, int Count);

public record WritingDashboardDto(
    int TotalSubmissions, int Evaluated, decimal? LatestBand, bool LatestIsDemo, decimal TargetBand,
    IReadOnlyDictionary<string, decimal?> AverageCriteria, IReadOnlyList<BandPointDto> Trend,
    IReadOnlyList<ErrorStatDto> FrequentErrors, IReadOnlyList<SubmissionListItemDto> Recent, IReadOnlyList<SubmissionListItemDto> NeedsWork,
    bool AiConfigured, bool DemoAllowed, string RecommendedLevel);

public class CreateSubmissionRequest
{
    public Guid? PromptId { get; set; }
    /// <summary>For free writing without a prompt.</summary>
    public WritingTaskType? TaskType { get; set; }
    [StringLength(2000)] public string? CustomPrompt { get; set; }
}

public class SaveTextRequest
{
    [MaxLength(20000)] public string Text { get; set; } = "";
    /// <summary>autosave | manual</summary>
    public string Mode { get; set; } = "autosave";
    [StringLength(200)] public string? Note { get; set; }
    [Range(0, 7200)] public int ElapsedSeconds { get; set; }
}

public class RewriteRequest
{
    [Required, StringLength(1000, MinimumLength = 1)] public string Text { get; set; } = "";
}

public class TutorAskRequest
{
    [Required, StringLength(1000, MinimumLength = 2)] public string Question { get; set; } = "";
    [StringLength(1000)] public string? Sentence { get; set; }
}

public record TutorMessageDto(Guid Id, string Role, string Content, string? Sentence, bool IsDemo, DateTime CreatedAt);
