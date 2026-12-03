using Ielts.Application.Vocabulary;
using Ielts.Domain.Vocabulary;

namespace Ielts.Tests.Unit;

public class SrsTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);
    private static readonly SrsState New = new(2.5, 0, 0, 0);

    [Fact]
    public void Again_brings_card_back_in_minutes_and_lowers_ease()
    {
        var r = Srs.Schedule(new SrsState(2.5, 10, 4, 0), VocabRating.Again, Now);
        Assert.Equal(0, r.IntervalDays);
        Assert.Equal(Now.AddMinutes(10), r.DueAt);
        Assert.Equal(2.3, r.Ease);
        Assert.Equal(1, r.Lapses);
        Assert.Equal(0, r.Repetitions);
        Assert.Equal(VocabStatus.Learning, r.Status);
    }

    [Fact]
    public void Good_follows_1_then_3_days_then_grows_by_ease()
    {
        var r1 = Srs.Schedule(New, VocabRating.Good, Now);
        Assert.Equal(1, r1.IntervalDays);
        var r2 = Srs.Schedule(new SrsState(r1.Ease, r1.IntervalDays, r1.Repetitions, 0), VocabRating.Good, Now);
        Assert.Equal(3, r2.IntervalDays);
        var r3 = Srs.Schedule(new SrsState(r2.Ease, r2.IntervalDays, r2.Repetitions, 0), VocabRating.Good, Now);
        Assert.Equal(8, r3.IntervalDays); // round(3 * 2.5)
    }

    [Fact]
    public void Ratings_order_intervals_hard_lt_good_lt_easy()
    {
        var s = new SrsState(2.5, 10, 3, 0);
        var hard = Srs.Schedule(s, VocabRating.Hard, Now).IntervalDays;
        var good = Srs.Schedule(s, VocabRating.Good, Now).IntervalDays;
        var easy = Srs.Schedule(s, VocabRating.Easy, Now).IntervalDays;
        Assert.True(hard < good && good < easy, $"{hard} {good} {easy}");
    }

    [Fact]
    public void Ease_never_drops_below_minimum_and_long_intervals_are_mastered()
    {
        var r = Srs.Schedule(new SrsState(1.3, 0, 0, 0), VocabRating.Again, Now);
        Assert.Equal(Srs.MinEase, r.Ease);
        var m = Srs.Schedule(new SrsState(2.5, 20, 5, 0), VocabRating.Good, Now);
        Assert.Equal(VocabStatus.Mastered, m.Status);
        Assert.True(Srs.Schedule(new SrsState(3, 300, 10, 0), VocabRating.Easy, Now).IntervalDays <= Srs.MaxIntervalDays);
    }
}

public class VocabularyQuizTests
{
    private static List<QuizWord> Words() =>
    [
        new(Guid.NewGuid(), "pollution", "noun", "sự ô nhiễm", "Air pollution is a big problem.", ["air pollution"], "environment"),
        new(Guid.NewGuid(), "recycle", "verb", "tái chế", "We recycle plastic bottles.", ["recycle waste"], "environment"),
        new(Guid.NewGuid(), "journey", "noun", "chuyến đi", "The journey takes six hours.", ["long journey"], "travel"),
        new(Guid.NewGuid(), "salary", "noun", "lương", "He earns a good salary.", ["high salary"], "work"),
        new(Guid.NewGuid(), "exam", "noun", "kỳ thi", "She passed the exam.", ["pass an exam"], "education"),
    ];

    [Theory]
    [InlineData("meaning")] [InlineData("word")] [InlineData("fill-blank")] [InlineData("listen")]
    [InlineData("scramble")] [InlineData("collocation")] [InlineData("mixed")]
    public void Every_mode_builds_answerable_questions(string mode)
    {
        var words = Words();
        var qs = VocabularyQuiz.Build(words, words, mode, new Random(1));
        Assert.Equal(words.Count, qs.Count);
        foreach (var q in qs)
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Answer));
            if (q.Options.Count > 0) Assert.Contains(q.Answer, q.Options);
            if (q.Type == "fill-blank") Assert.Contains("_____", q.Prompt);
        }
        // grading with the key gives full marks
        var grades = VocabularyQuiz.Grade(qs, qs.ToDictionary(q => q.Id, q => (string?)q.Answer));
        Assert.All(grades, g => Assert.True(g.Correct));
    }

    [Fact]
    public void Match_mode_grades_each_pair()
    {
        var words = Words();
        var q = VocabularyQuiz.Build(words, words, "match", new Random(2)).Single();
        var perfect = string.Join(",", q.MatchKey.Select((j, i) => $"{i}:{j}"));
        Assert.Equal(5, VocabularyQuiz.Grade([q], new Dictionary<string, string?> { [q.Id] = perfect })[0].Points);
        var oneWrong = string.Join(",", q.MatchKey.Select((j, i) => i == 0 ? $"0:{(j + 1) % 5}" : $"{i}:{j}"));
        var g = VocabularyQuiz.Grade([q], new Dictionary<string, string?> { [q.Id] = oneWrong })[0];
        Assert.False(g.Correct);
        Assert.Equal(4, g.Points);
    }

    [Fact]
    public void Blank_handles_inflections()
    {
        Assert.Equal("We _____ plastic.", VocabularyQuiz.Blank("We recycled plastic.", "recycle"));
        Assert.Null(VocabularyQuiz.Blank("Nothing here.", "recycle"));
    }
}
