using Ielts.Domain.Common;
using Ielts.Domain.Tests;

namespace Ielts.Application.Tests;

public record LastAttemptDto(Guid Id, AttemptStatus Status, decimal? OverallBand, DateTime StartedAt, DateTime? SubmittedAt);

public record TestSummaryDto(
    Guid Id, string Slug, string Title, string Description, TestCategory Category, Difficulty Difficulty, string Level, string Format,
    int DurationMinutes, int QuestionCount, IReadOnlyList<Skill> Skills, IReadOnlyList<string> Topics, bool IsSeed,
    LastAttemptDto? LastAttempt, Guid? InProgressAttemptId);

public record OptionDto(string Key, string Text);

public record QuestionDto(
    Guid Id, int Number, QuestionType Type, string? GroupInstruction, string Prompt,
    IReadOnlyList<OptionDto> Options, string MetaJson, Guid SectionId);

public record SectionDto(
    Guid Id, int Order, Skill Skill, string Title, string Instructions, string? Passage,
    string? AudioUrl,
    /// <summary>Only when no recorded audio exists: text read aloud by browser TTS (flagged in UI).</summary>
    string? SpeechScript,
    int? DurationMinutes, IReadOnlyList<QuestionDto> Questions);

public record TestDetailDto(
    Guid Id, string Slug, string Title, string Description, TestCategory Category, Difficulty Difficulty, string Level,
    int DurationMinutes, bool IsSeed, IReadOnlyList<SectionDto> Sections);

public record AnswerStateDto(Guid QuestionId, string? Value, bool IsFlagged);

public record AttemptDto(
    Guid Id, Guid TestId, AttemptStatus Status, AttemptMode Mode, DateTime StartedAt, DateTime? ExpiresAt, int? RemainingSeconds,
    Guid? CurrentQuestionId, IReadOnlyList<AnswerStateDto> Answers);

public record SaveAnswerItem(Guid QuestionId, string? Value, bool? IsFlagged);

public class SaveAnswersRequest
{
    public List<SaveAnswerItem> Answers { get; set; } = [];
    public Guid? CurrentQuestionId { get; set; }
    public int? ElapsedSeconds { get; set; }
}

public record SkillScoreDto(Skill Skill, int Correct, int Total, decimal Percent, decimal? Band);

public record WeaknessItemDto(string Tag, string Label, int Wrong, int Total);

public record LessonRefDto(Guid Id, string Slug, string Title, Skill Skill, int EstimatedMinutes, string? Reason);

public record QuestionReviewDto(
    Guid QuestionId, int Number, Skill Skill, string SectionTitle, QuestionType Type, string Prompt,
    IReadOnlyList<OptionDto> Options, string? YourAnswer, IReadOnlyList<string> AcceptedAnswers,
    bool? IsCorrect, string Explanation, string? Evidence, Guid SectionId, IReadOnlyList<string> Tags);

public record SectionResultDto(Guid SectionId, int Order, Skill Skill, string Title, int Correct, int Total, string? Passage);

public record PendingSectionDto(Skill Skill, string Title, string Status, string? Link);

public record TestResultDto(
    Guid AttemptId, Guid TestId, string TestTitle, TestCategory Category, string Level, AttemptMode Mode, DateTime? SubmittedAt, int DurationSeconds,
    int RecommendedSeconds, int? ReadingWordsPerMinute, IReadOnlyList<SectionResultDto> Sections,
    int Correct, int Incorrect, int Unanswered, int TotalAutoScored, decimal? OverallBand,
    IReadOnlyList<SkillScoreDto> Skills, IReadOnlyList<WeaknessItemDto> Weaknesses,
    IReadOnlyList<LessonRefDto> RecommendedLessons, IReadOnlyList<PendingSectionDto> Pending,
    IReadOnlyList<QuestionReviewDto> Review, IReadOnlyDictionary<Guid, string> Transcripts);

public record AttemptHistoryItemDto(
    Guid AttemptId, Guid TestId, string TestTitle, TestCategory Category, AttemptStatus Status,
    DateTime StartedAt, DateTime? SubmittedAt, decimal? OverallBand, int Correct, int TotalAutoScored);
