using Ielts.Domain.Common;

namespace Ielts.Domain.Speaking;

public enum SpeakingMode { Beginner, Guided, Simulator }

public enum SpeakingSessionStatus { Active, Ended, Evaluated, Failed }

public enum SpeakingTransport { Realtime, TurnBased, TextOnly }

public enum SpeakerRole { Examiner, Learner }

public class SpeakingQuestion : Entity, ISeedable
{
    public string Slug { get; set; } = "";
    public SpeakingMode Mode { get; set; }
    public int Part { get; set; }                   // 0 for non-IELTS modes, 1..3 for simulator
    public string Topic { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>Part 2 cue card bullet points.</summary>
    public List<string> CuePoints { get; set; } = [];
    public List<string> UsefulVocabulary { get; set; } = [];
    public List<string> SentenceStarters { get; set; } = [];
    public Difficulty Difficulty { get; set; }
    public bool IsSeed { get; set; }
}

public class SpeakingSession : Entity, IUserOwned, ISoftDelete
{
    public Guid UserId { get; set; }
    public SpeakingMode Mode { get; set; }
    public int? Part { get; set; }
    public string Topic { get; set; } = "";
    public SpeakingSessionStatus Status { get; set; }
    public SpeakingTransport Transport { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public List<SpeakingTurn> Turns { get; set; } = [];
    public SpeakingTranscript? Transcript { get; set; }
    public List<SpeakingEvaluation> Evaluations { get; set; } = [];
}

public class SpeakingTurn : Entity
{
    public Guid SessionId { get; set; }
    public SpeakingSession? Session { get; set; }
    public int Order { get; set; }
    public SpeakerRole Role { get; set; }
    public int? Part { get; set; }
    public string Text { get; set; } = "";
    /// <summary>Object storage key of the learner's audio (never the bytes themselves).</summary>
    public string? AudioKey { get; set; }
    public string? AudioContentType { get; set; }
    public int? DurationMs { get; set; }
    /// <summary>Pronunciation assessment JSON when an audio-based assessor processed this turn.</summary>
    public string? PronunciationJson { get; set; }
}

public class SpeakingTranscript : Entity
{
    public Guid SessionId { get; set; }
    public SpeakingSession? Session { get; set; }
    public string FullText { get; set; } = "";
    public int LearnerWordCount { get; set; }
}

public class SpeakingEvaluation : Entity
{
    public Guid SessionId { get; set; }
    public SpeakingSession? Session { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public bool IsDemo { get; set; }
    public decimal OverallBand { get; set; }
    public decimal FluencyCoherence { get; set; }
    public decimal LexicalResource { get; set; }
    public decimal Grammar { get; set; }
    /// <summary>Null when no audio-based pronunciation data was available.</summary>
    public decimal? Pronunciation { get; set; }
    public string? PronunciationSource { get; set; }
    public string Summary { get; set; } = "";
    public string CorrectionsJson { get; set; } = "[]";
    public List<string> VocabularyToLearn { get; set; } = [];
    public string SampleAnswersJson { get; set; } = "[]";
    public List<string> NextSteps { get; set; } = [];
    public List<string> RecommendedTags { get; set; } = [];
}
