using Ielts.Domain.Common;

namespace Ielts.Domain.Vocabulary;

public class VocabularyItem : Entity, ISeedable
{
    public string Word { get; set; } = "";
    public string? Phonetic { get; set; }
    public string PartOfSpeech { get; set; } = "";
    public string MeaningVi { get; set; } = "";
    public string? MeaningEn { get; set; }
    public string Level { get; set; } = "A1";        // CEFR
    public string Topic { get; set; } = "";
    public List<string> Collocations { get; set; } = [];
    public List<string> Synonyms { get; set; } = [];
    public List<string> Antonyms { get; set; } = [];
    /// <summary>Part of the Academic Word List style vocabulary for IELTS writing/reading.</summary>
    public bool IsAcademic { get; set; }
    /// <summary>Null for shared content; set for words a learner added to their own notebook.</summary>
    public Guid? OwnerUserId { get; set; }
    public bool IsSeed { get; set; }

    public List<VocabularyExample> Examples { get; set; } = [];
}

public class VocabularyExample : Entity
{
    public Guid ItemId { get; set; }
    public VocabularyItem? Item { get; set; }
    public string Sentence { get; set; } = "";
    public string? TranslationVi { get; set; }
}

public enum VocabStatus { Learning, Reviewing, Mastered }

/// <summary>SM-2 spaced repetition state for one word of one user.</summary>
public class UserVocabulary : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid ItemId { get; set; }
    public VocabularyItem? Item { get; set; }
    public double EaseFactor { get; set; } = 2.5;
    public int IntervalDays { get; set; }
    public int Repetitions { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? LastReviewedAt { get; set; }
    public VocabStatus Status { get; set; }
    public int Lapses { get; set; }
    public bool IsFavorite { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    /// <summary>When the learner first studied the word (null = only favourited/saved, not studied yet).</summary>
    public DateTime? FirstLearnedAt { get; set; }
}

public enum VocabRating { Again, Hard, Good, Easy }

public class VocabularyQuizAttempt : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    /// <summary>meaning | word | fill-blank | listen | match | scramble | collocation | mixed</summary>
    public string Mode { get; set; } = "mixed";
    public int Total { get; set; }
    public int Correct { get; set; }
    /// <summary>Generated questions including the answer key (never sent to the client before submission).</summary>
    public string QuestionsJson { get; set; } = "[]";
    public string? AnswersJson { get; set; }
    public DateTime? SubmittedAt { get; set; }
}

public class VocabularyReview : Entity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid UserVocabularyId { get; set; }
    /// <summary>0..5 (SM-2 quality)</summary>
    public int Quality { get; set; }
    public VocabRating Rating { get; set; }
    /// <summary>review | quiz</summary>
    public string Source { get; set; } = "review";
    public int PreviousInterval { get; set; }
    public int NewInterval { get; set; }
}
