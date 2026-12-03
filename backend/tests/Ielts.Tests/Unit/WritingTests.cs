using Ielts.Application.Ai;
using Ielts.Application.Common;
using Ielts.Application.Writing;
using Ielts.Domain.Common;
using Ielts.Domain.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ielts.Tests.Unit;

public class EvaluationValidatorTests
{
    private const string Essay = "People is very busy today. I think technology make life easier. It is good.";
    private static readonly HashSet<string> Tags = ["grammar.subject-verb-agreement"];

    private static string Json(string corrections, string task = "6.3") => $$$"""
    {"criteria":{"task":{{{task}}},"coherence":6,"lexical":5.5,"grammar":5},"summary":"ok",
     "strengths":["a"],"weaknesses":["b"],"taskIssues":[],"structureIssues":[],"improvements":[],
     "corrections":[{{{corrections}}}],
     "vocabulary":{"repeatedWords":[],"weakChoices":[],"collocations":[],"comment":""},
     "grammar":{"mistakeTypes":[],"sentenceVariety":"","comment":""},
     "structure":{"introduction":"","body":"","conclusion":"","progression":""},
     "plan":{"topWeaknesses":[],"exercises":[],"nextTask":""}}
    """;

    private const string Good = """{"sentenceIndex":0,"original":"People is","suggested":"People are","category":"Grammar","kind":"Error","severity":"Major","explanation":"x","whyBetter":"y","studyTopic":"s","tag":"grammar.subject-verb-agreement"}""";
    private const string Invented = """{"sentenceIndex":1,"original":"Cars are dangerous","suggested":"x","category":"Grammar","kind":"Error","severity":"Minor","explanation":"x","whyBetter":"y","studyTopic":"","tag":"not.allowed"}""";

    [Fact]
    public void Keeps_only_corrections_for_text_in_the_essay_and_rounds_bands()
    {
        var (p, err) = EvaluationValidator.Parse("```json\n" + Json(Good + "," + Invented) + "\n```", Essay, Tags);
        Assert.Null(err);
        Assert.Single(p!.Corrections);
        Assert.Equal("grammar.subject-verb-agreement", p.Corrections[0].Tag);
        Assert.Equal(6.5m, p.Task);        // 6.3 → nearest half band
        Assert.Equal(6.0m, p.Overall);     // (6.5+6+5.5+5)/4 = 5.75 → .75 rounds up to 6.0 (recomputed server-side)
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("""{"summary":"x"}""")]
    public void Rejects_unusable_output(string text)
    {
        var (p, err) = EvaluationValidator.Parse(text, Essay, Tags);
        Assert.Null(p);
        Assert.NotNull(err);
    }

    [Fact]
    public void Rejects_out_of_range_bands()
    {
        var (p, err) = EvaluationValidator.Parse(Json("", "11"), Essay, Tags);
        Assert.Null(p);
        Assert.Contains("between 0 and 9", err);
    }

    [Fact]
    public void Schema_is_strict_objects()
    {
        var s = EvaluationSchema.Build();
        Assert.False(s["additionalProperties"]!.GetValue<bool>());
        Assert.Contains("corrections", s["required"]!.AsArray().Select(x => x!.GetValue<string>()));
    }
}

public class DemoEvaluatorTests
{
    [Fact]
    public void Detects_objective_errors_and_marks_bands_conservatively()
    {
        var essay = "people is busy. i think a apple is good. Although it is cheap, but it is bad. We need more informations.";
        var p = DemoWritingEvaluator.Evaluate(WritingTaskType.Paragraph, essay, 60);
        var tags = p.Corrections.Select(c => c.Tag).ToList();
        Assert.Contains("grammar.subject-verb-agreement", tags);
        Assert.Contains("grammar.articles", tags);
        Assert.Contains("grammar.plurals", tags);
        Assert.Contains("writing.common-errors", tags);
        Assert.All(new[] { p.Task, p.Coherence, p.Lexical, p.Grammar }, b => Assert.InRange(b, 3m, 6.5m));
        Assert.Contains("DEMO", p.Summary);
        Assert.All(p.Corrections, c => Assert.True(WritingText.Contains(essay, c.Original)));
    }

    [Fact]
    public async Task Without_provider_and_without_demo_permission_ai_is_reported_as_not_configured()
    {
        var svc = new WritingEvaluationService(new FakeUnavailable(), Options.Create(new AiOptions { AllowMock = false }), new NoKeys(), NullLogger<WritingEvaluationService>.Instance);
        var learner = new LearnerContext(EnglishLevel.Beginner, 7, "vi", []);
        await Assert.ThrowsAsync<AiNotConfiguredException>(() => svc.EvaluateAsync(WritingTaskType.Task2, "p", "essay text", 250, learner, CancellationToken.None));
    }

    [Fact]
    public void Language_adapts_to_level_unless_learner_chose()
    {
        Assert.Equal("vi", LearnerContextProvider.LanguageFor(EnglishLevel.Beginner, ExplanationLanguage.Auto));
        Assert.Equal("mixed", LearnerContextProvider.LanguageFor(EnglishLevel.Intermediate, ExplanationLanguage.Auto));
        Assert.Equal("en", LearnerContextProvider.LanguageFor(EnglishLevel.Advanced, ExplanationLanguage.Auto));
        Assert.Equal("vi", LearnerContextProvider.LanguageFor(EnglishLevel.Advanced, ExplanationLanguage.Vietnamese));
    }

    private sealed class FakeUnavailable : IAiTextClient
    {
        public bool IsRealProvider => false;
        public string ProviderName => "none";
        public Task<AiResult> GenerateAsync(AiRequest request, CancellationToken ct) => throw new InvalidOperationException();
    }

    private sealed class NoKeys : ITagCatalogKeys { public IReadOnlyCollection<string> Keys { get; } = []; }
}

public class WritingAiRetryTests
{
    private sealed class ScriptedAi(params string[] outputs) : IAiTextClient
    {
        public int Calls;
        public bool IsRealProvider => true;
        public string ProviderName => "fake";
        public Task<AiResult> GenerateAsync(AiRequest r, CancellationToken ct)
        {
            Assert.NotNull(r.Schema); // structured output is always requested
            return Task.FromResult(new AiResult(outputs[Math.Min(Calls++, outputs.Length - 1)], "fake", "m", 10, 20, false));
        }
    }

    private sealed class NoTags : ITagCatalogKeys { public IReadOnlyCollection<string> Keys { get; } = ["grammar.articles"]; }

    private const string Valid = """
    {"criteria":{"task":6,"coherence":6,"lexical":6,"grammar":5.5},"summary":"Good","strengths":[],"weaknesses":[],"taskIssues":[],"structureIssues":[],"improvements":[],
     "corrections":[{"sentenceIndex":0,"original":"a apple","suggested":"an apple","category":"Grammar","kind":"Error","severity":"Minor","explanation":"e","whyBetter":"w","studyTopic":"","tag":"grammar.articles"},
                    {"sentenceIndex":0,"original":"text that is not in the essay","suggested":"x","category":"Grammar","kind":"Error","severity":"Minor","explanation":"e","whyBetter":"w","studyTopic":"","tag":""}],
     "vocabulary":{"repeatedWords":[],"weakChoices":[],"collocations":[],"comment":""},"grammar":{"mistakeTypes":[],"sentenceVariety":"","comment":""},
     "structure":{"introduction":"","body":"","conclusion":"","progression":""},"plan":{"topWeaknesses":[],"exercises":[],"nextTask":""}}
    """;

    [Fact]
    public async Task Retries_once_on_invalid_output_then_validates()
    {
        var ai = new ScriptedAi("Sorry, here is my feedback without JSON", Valid);
        var svc = new WritingEvaluationService(ai, Options.Create(new AiOptions()), new NoTags(), NullLogger<WritingEvaluationService>.Instance);
        var outcome = await svc.EvaluateAsync(WritingTaskType.Paragraph, "p", "I ate a apple yesterday.", 10, new LearnerContext(EnglishLevel.Elementary, 7, "vi", []), CancellationToken.None);
        Assert.Equal(2, ai.Calls);
        Assert.False(outcome.IsDemo);
        Assert.Single(outcome.Payload.Corrections); // invented correction dropped
        Assert.Equal(6.0m, outcome.Payload.Overall);
    }

    [Fact]
    public async Task Fails_with_provider_error_after_two_invalid_outputs()
    {
        var ai = new ScriptedAi("nope", "still nope");
        var svc = new WritingEvaluationService(ai, Options.Create(new AiOptions()), new NoTags(), NullLogger<WritingEvaluationService>.Instance);
        await Assert.ThrowsAsync<AiProviderException>(() => svc.EvaluateAsync(WritingTaskType.Task2, "p", "essay", 250, new LearnerContext(EnglishLevel.Beginner, 7, "vi", []), CancellationToken.None));
    }
}
