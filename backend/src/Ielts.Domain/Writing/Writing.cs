using Ielts.Domain.Common;

namespace Ielts.Domain.Writing;

/// <summary>Sentences/Paragraph are foundation tasks for beginners; Task1/Task2 are IELTS tasks.</summary>
public enum WritingTaskType { Task1, Task2, Sentences, Paragraph }

public enum WritingStatus { Draft, Submitted, Evaluating, Evaluated, Failed }

public enum RevisionSource { Autosave, Manual, Submit, SentenceRevision }

public enum CorrectionKind { Error, Unnatural, Advanced, Style }

public enum Severity { Minor, Moderate, Major }

public class WritingPrompt : Entity, ISeedable
{
    public string Slug { get; set; } = "";
    public WritingTaskType TaskType { get; set; }
    public string Title { get; set; } = "";
    public string PromptText { get; set; } = "";
    /// <summary>Optional chart/table data for Task 1 (JSON rendered by the frontend).</summary>
    public string? VisualJson { get; set; }
    public string Topic { get; set; } = "";
    public Difficulty Difficulty { get; set; }
    public int MinWords { get; set; }
    public int SuggestedMinutes { get; set; }
    /// <summary>Beginner | Elementary | IELTS</summary>
    public string Level { get; set; } = "IELTS";
    /// <summary>Vietnamese hints shown in the editor (structure, useful language).</summary>
    public List<string> Guidance { get; set; } = [];
    public List<string> UsefulPhrases { get; set; } = [];
    public bool IsSeed { get; set; }
}

public class WritingSubmission : Entity, IUserOwned, ISoftDelete
{
    public Guid UserId { get; set; }
    public Guid? PromptId { get; set; }
    public WritingPrompt? Prompt { get; set; }
    public WritingTaskType TaskType { get; set; }
    /// <summary>Snapshot of the prompt text (so history stays valid if the prompt changes).</summary>
    public string PromptText { get; set; } = "";
    public string CurrentText { get; set; } = "";
    public int WordCount { get; set; }
    public WritingStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public int TimeSpentSeconds { get; set; }
    public DateTime? DeletedAt { get; set; }

    public List<WritingRevision> Revisions { get; set; } = [];
    public List<WritingEvaluation> Evaluations { get; set; } = [];
}

public class WritingRevision : Entity
{
    public Guid SubmissionId { get; set; }
    public WritingSubmission? Submission { get; set; }
    public int VersionNumber { get; set; }
    public string Text { get; set; } = "";
    public int WordCount { get; set; }
    public RevisionSource Source { get; set; }
    public string? Note { get; set; }
}

public class WritingEvaluation : Entity
{
    public Guid SubmissionId { get; set; }
    public WritingSubmission? Submission { get; set; }
    public Guid RevisionId { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    /// <summary>True when produced by the mock provider (no real AI).</summary>
    public bool IsDemo { get; set; }
    public decimal OverallBand { get; set; }
    public decimal TaskScore { get; set; }          // TA (Task 1) or TR (Task 2)
    public decimal CoherenceCohesion { get; set; }
    public decimal LexicalResource { get; set; }
    public decimal Grammar { get; set; }
    public string Summary { get; set; } = "";
    public List<string> Strengths { get; set; } = [];
    public List<string> Weaknesses { get; set; } = [];
    public List<string> Improvements { get; set; } = [];
    public List<string> StructureIssues { get; set; } = [];
    public List<string> TaskIssues { get; set; } = [];
    public string NextExercisesJson { get; set; } = "[]";
    public List<string> RecommendedTags { get; set; } = [];
    /// <summary>Repeated words, weak choices, better alternatives, collocations.</summary>
    public string VocabularyJson { get; set; } = "{}";
    /// <summary>Grammar mistakes grouped by type, sentence variety.</summary>
    public string GrammarJson { get; set; } = "{}";
    /// <summary>Introduction / body / conclusion / progression feedback.</summary>
    public string StructureJson { get; set; } = "{}";
    /// <summary>Top weaknesses, recommended exercises, next suggested task.</summary>
    public string PlanJson { get; set; } = "{}";
    public string Language { get; set; } = "vi";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }

    public List<WritingCorrection> Corrections { get; set; } = [];
}

public class WritingTutorMessage : Entity
{
    public Guid SubmissionId { get; set; }
    public WritingSubmission? Submission { get; set; }
    /// <summary>user | assistant</summary>
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    /// <summary>Sentence the question refers to (optional).</summary>
    public string? Sentence { get; set; }
    public bool IsDemo { get; set; }
}

public class WritingCorrection : Entity
{
    public Guid EvaluationId { get; set; }
    public WritingEvaluation? Evaluation { get; set; }
    public int Order { get; set; }
    public int SentenceIndex { get; set; }
    public string Original { get; set; } = "";
    public string Suggested { get; set; } = "";
    public string Category { get; set; } = "";      // Grammar, Vocabulary, Coherence, TaskResponse, Punctuation, Spelling
    public CorrectionKind Kind { get; set; }
    public Severity Severity { get; set; }
    public string Explanation { get; set; } = "";
    public string WhyBetter { get; set; } = "";
    public string? StudyTopic { get; set; }
    public string? Tag { get; set; }
    public bool IsResolved { get; set; }
    public Guid? ResolvedInRevisionId { get; set; }
    public string? LearnerRewrite { get; set; }
}
