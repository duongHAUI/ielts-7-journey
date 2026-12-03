using Ielts.Application.Tests;
using Ielts.Domain.Common;
using Ielts.Domain.Tests;

namespace Ielts.Tests.Unit;

public class AnswerMatcherTests
{
    [Theory]
    [InlineData(QuestionType.ShortAnswer, "  Thursdays. ", "Thursdays", true)]
    [InlineData(QuestionType.ShortAnswer, "THURSDAYS", "thursdays", true)]
    [InlineData(QuestionType.ShortAnswer, "thursday", "Thursdays", false)]
    [InlineData(QuestionType.FormCompletion, "two  hundred", "two hundred", true)]
    [InlineData(QuestionType.MultipleChoice, "b", "B", true)]
    [InlineData(QuestionType.TrueFalseNotGiven, "NG", "NOT GIVEN", true)]
    [InlineData(QuestionType.TrueFalseNotGiven, "t", "TRUE", true)]
    [InlineData(QuestionType.YesNoNotGiven, "No", "NO", true)]
    [InlineData(QuestionType.YesNoNotGiven, "Not given", "NO", false)]
    [InlineData(QuestionType.ShortAnswer, "", "x", false)]
    [InlineData(QuestionType.ShortAnswer, null, "x", false)]
    public void Matches_with_normalisation(QuestionType type, string? given, string accepted, bool expected) =>
        Assert.Equal(expected, AnswerMatcher.IsCorrect(type, given, [accepted]));

    [Fact]
    public void Multiple_select_requires_exact_set_in_any_order()
    {
        Assert.True(AnswerMatcher.IsCorrect(QuestionType.MultipleSelect, "C, A", ["A,C"]));
        Assert.False(AnswerMatcher.IsCorrect(QuestionType.MultipleSelect, "A", ["A,C"]));
        Assert.False(AnswerMatcher.IsCorrect(QuestionType.MultipleSelect, "A,B,C", ["A,C"]));
    }

    [Fact]
    public void Any_accepted_alternative_counts()
    {
        Assert.True(AnswerMatcher.IsCorrect(QuestionType.ShortAnswer, "250", ["two hundred and fifty", "250"]));
    }
}

public class BandMathTests
{
    [Theory]
    [InlineData(new[] { 6.5, 6.5, 5.0, 7.0 }, 6.5)]   // 6.25 -> 6.5
    [InlineData(new[] { 4.0, 3.5, 4.0, 4.0 }, 4.0)]   // 3.875 -> 4.0
    [InlineData(new[] { 6.5, 6.5, 7.0, 7.0 }, 7.0)]   // 6.75 -> 7.0
    [InlineData(new[] { 6.0, 6.0, 6.0, 6.5 }, 6.0)]   // 6.125 -> 6.0
    [InlineData(new[] { 7.0, 7.0, 7.0, 7.0 }, 7.0)]
    public void Overall_rounds_to_nearest_half_band_ielts_style(double[] bands, double expected) =>
        Assert.Equal((decimal)expected, BandMath.RoundOverall(bands.Select(b => (decimal)b)));

    [Fact]
    public void From_raw_uses_highest_step_reached()
    {
        var table = new List<BandStep> { new(0, 0), new(10, 4.0m), new(16, 5.0m), new(23, 6.0m), new(30, 7.0m), new(39, 9.0m) };
        Assert.Equal(0m, BandMath.FromRaw(table, 3));
        Assert.Equal(5.0m, BandMath.FromRaw(table, 22));
        Assert.Equal(7.0m, BandMath.FromRaw(table, 30));
        Assert.Equal(9.0m, BandMath.FromRaw(table, 40));
        Assert.Null(BandMath.FromRaw(null, 30));
    }
}

public class TestScorerTests
{
    private static Test BuildTest(string scoringJson = "{}")
    {
        var t = new Test { ScoringConfigJson = scoringJson };
        var listening = new TestSection { Order = 1, Skill = Skill.Listening };
        var reading = new TestSection { Order = 2, Skill = Skill.Reading };
        for (var i = 1; i <= 4; i++)
        {
            listening.Questions.Add(new Question { Order = i, Number = i, Type = QuestionType.ShortAnswer, AcceptedAnswers = ["x"], Tags = ["level.a1", "listening.detail"] });
            reading.Questions.Add(new Question { Order = i, Number = 4 + i, Type = QuestionType.MultipleChoice, AcceptedAnswers = ["A"], Tags = ["level.a2"] });
        }
        reading.Questions.Add(new Question { Order = 5, Number = 9, Type = QuestionType.WritingTask });
        t.Sections.AddRange([listening, reading]);
        return t;
    }

    [Fact]
    public void Scores_counts_unanswered_and_excludes_manual_questions()
    {
        var t = BuildTest();
        var q = t.Sections.SelectMany(s => s.Questions).ToList();
        var answers = new Dictionary<Guid, string?>
        {
            [q[0].Id] = "x", [q[1].Id] = "x", [q[2].Id] = "wrong", // listening: 2/4, 1 unanswered
            [q[4].Id] = "A", [q[5].Id] = "B",                     // reading: 1/4, 2 unanswered
            [q[8].Id] = "an essay",
        };
        var r = TestScorer.Score(t, answers);
        Assert.Equal(8, r.TotalAutoScored);
        Assert.Equal(3, r.Correct);
        Assert.Equal(2, r.Incorrect);
        Assert.Equal(3, r.Unanswered);
        Assert.Null(r.OverallBand); // no band tables configured
        Assert.Equal(50m, r.Skills.Single(s => s.Skill == Skill.Listening).Percent);
        Assert.Null(r.Questions.Single(x => x.Question.Type == QuestionType.WritingTask).IsCorrect);
    }

    [Fact]
    public void Uses_scoring_configuration_for_bands()
    {
        var json = """{"bands":{"Listening":[{"min":0,"band":3},{"min":2,"band":5},{"min":4,"band":7}],"Reading":[{"min":0,"band":3},{"min":3,"band":6}]}}""";
        var t = BuildTest(json);
        var q = t.Sections.SelectMany(s => s.Questions).ToList();
        var answers = q.Where(x => x.Type != QuestionType.WritingTask)
            .ToDictionary(x => x.Id, x => (string?)(x.Type == QuestionType.ShortAnswer ? "x" : "A"));
        var r = TestScorer.Score(t, answers);
        Assert.Equal(7m, r.Skills.Single(s => s.Skill == Skill.Listening).Band);
        Assert.Equal(6m, r.Skills.Single(s => s.Skill == Skill.Reading).Band);
        Assert.Equal(6.5m, r.OverallBand);
    }

    [Theory]
    [InlineData(0, 0, EnglishLevel.Beginner)]
    [InlineData(5, 2, EnglishLevel.Elementary)]
    [InlineData(5, 6, EnglishLevel.PreIntermediate)]
    public void Placement_level_is_highest_consecutive_level_passed(int a1Correct, int a2Correct, EnglishLevel expected)
    {
        var acc = new Dictionary<string, (int, int)>
        {
            ["level.a1"] = (a1Correct, 6), ["level.a2"] = (a2Correct, 8), ["level.b1"] = (6, 8), ["level.b2"] = (5, 5),
        };
        // b1 passed but a2 failed in case 2 -> must stop at the first failure (consecutive rule)
        if (expected == EnglishLevel.PreIntermediate) acc["level.b1"] = (2, 8);
        Assert.Equal(expected, TestScorer.PlacementLevel(acc, 0.6m));
    }
}
