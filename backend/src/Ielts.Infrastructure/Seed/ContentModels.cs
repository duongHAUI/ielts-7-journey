using System.Text.Json;
using Ielts.Domain.Common;
using Ielts.Domain.Speaking;
using Ielts.Domain.Tests;
using Ielts.Domain.Writing;

namespace Ielts.Infrastructure.Seed;

// JSON file shapes under /content. Kept separate from entities so content files stay stable.

public class StageFile
{
    public string Code { get; set; } = "";
    public int Order { get; set; }
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Description { get; set; } = "";
    public string BandLabel { get; set; } = "";
    public int EstimatedHours { get; set; }
    public List<string> Goals { get; set; } = [];
    public List<ModuleFile> Modules { get; set; } = [];
}

public class ModuleFile
{
    public int Order { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public Skill Skill { get; set; }
    public List<LessonFile> Lessons { get; set; } = [];
}

public class LessonFile
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public Skill Skill { get; set; }
    public LessonType Type { get; set; } = LessonType.Theory;
    public Difficulty Difficulty { get; set; } = Difficulty.Easy;
    public int EstimatedMinutes { get; set; } = 10;
    public List<string> Tags { get; set; } = [];
    public int PassScore { get; set; } = 70;
    public List<LessonBlockFile> Contents { get; set; } = [];
}

public class LessonBlockFile
{
    public LessonContentKind Kind { get; set; }
    public JsonElement Body { get; set; }
}

public class VocabularyFile
{
    public string Word { get; set; } = "";
    public string? Phonetic { get; set; }
    public string Pos { get; set; } = "";
    public string MeaningVi { get; set; } = "";
    public string? MeaningEn { get; set; }
    public string Level { get; set; } = "A1";
    public string Topic { get; set; } = "";
    public List<string> Collocations { get; set; } = [];
    public List<string> Synonyms { get; set; } = [];
    public List<string> Antonyms { get; set; } = [];
    public bool Academic { get; set; }
    public List<VocabExampleFile> Examples { get; set; } = [];
}

public class VocabExampleFile
{
    public string Sentence { get; set; } = "";
    public string? Vi { get; set; }
}

public class WritingPromptFile
{
    public string Slug { get; set; } = "";
    public WritingTaskType TaskType { get; set; }
    public string Title { get; set; } = "";
    public string Prompt { get; set; } = "";
    public JsonElement? Visual { get; set; }
    public string Topic { get; set; } = "";
    public Difficulty Difficulty { get; set; }
    public int MinWords { get; set; }
    public int SuggestedMinutes { get; set; }
    public string Level { get; set; } = "IELTS";
    public List<string> Guidance { get; set; } = [];
    public List<string> UsefulPhrases { get; set; } = [];
}

public class SpeakingQuestionFile
{
    public string Slug { get; set; } = "";
    public SpeakingMode Mode { get; set; }
    public int Part { get; set; }
    public string Topic { get; set; } = "";
    public string Text { get; set; } = "";
    public List<string> CuePoints { get; set; } = [];
    public List<string> UsefulVocabulary { get; set; } = [];
    public List<string> SentenceStarters { get; set; } = [];
    public Difficulty Difficulty { get; set; }
}

public class TestFile
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public TestCategory Category { get; set; }
    public Difficulty Difficulty { get; set; }
    public int DurationMinutes { get; set; }
    public List<string> Topics { get; set; } = [];
    public string Level { get; set; } = "IELTS";
    public string Format { get; set; } = "Academic";
    public JsonElement? Scoring { get; set; }
    public List<SectionFile> Sections { get; set; } = [];
}

public class SectionFile
{
    public int Order { get; set; }
    public Skill Skill { get; set; }
    public string Title { get; set; } = "";
    public string Instructions { get; set; } = "";
    public string? Passage { get; set; }
    public string? AudioUrl { get; set; }
    public string? Transcript { get; set; }
    public int? DurationMinutes { get; set; }
    public List<QuestionFile> Questions { get; set; } = [];
}

public class QuestionFile
{
    public int Number { get; set; }
    public QuestionType Type { get; set; }
    public string? GroupInstruction { get; set; }
    public string Prompt { get; set; } = "";
    public List<OptionFile> Options { get; set; } = [];
    public List<string> Answers { get; set; } = [];
    public string Explanation { get; set; } = "";
    public decimal Points { get; set; } = 1;
    public List<string> Tags { get; set; } = [];
    public string? Evidence { get; set; }
    public JsonElement? Meta { get; set; }
}

public class OptionFile
{
    public string Key { get; set; } = "";
    public string Text { get; set; } = "";
}
