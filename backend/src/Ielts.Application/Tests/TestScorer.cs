using Ielts.Domain.Common;
using Ielts.Domain.Tests;

namespace Ielts.Application.Tests;

public record QuestionOutcome(Question Question, Skill Skill, string? Value, bool? IsCorrect, decimal Points);

public record SkillOutcome(Skill Skill, int Correct, int Total, decimal Raw, decimal Percent, decimal? Band);

public record ScoreOutcome(
    IReadOnlyList<QuestionOutcome> Questions,
    IReadOnlyList<SkillOutcome> Skills,
    int Correct, int Incorrect, int Unanswered, int TotalAutoScored,
    decimal? OverallBand,
    /// <summary>Accuracy per CEFR level tag ("level.a1" ...), used by the placement test.</summary>
    IReadOnlyDictionary<string, (int Correct, int Total)> LevelAccuracy);

/// <summary>Pure scoring of a test attempt. No I/O, fully unit-testable.</summary>
public static class TestScorer
{
    public static readonly Skill[] IeltsSkills = [Skill.Listening, Skill.Reading, Skill.Writing, Skill.Speaking];

    public static ScoreOutcome Score(Test test, IReadOnlyDictionary<Guid, string?> answers)
    {
        var config = ScoringConfig.Parse(test.ScoringConfigJson);
        var outcomes = new List<QuestionOutcome>();

        foreach (var section in test.Sections.OrderBy(s => s.Order))
        foreach (var q in section.Questions.OrderBy(q => q.Order))
        {
            answers.TryGetValue(q.Id, out var value);
            if (!AnswerMatcher.IsAutoScored(q.Type))
            {
                outcomes.Add(new QuestionOutcome(q, section.Skill, value, null, 0));
                continue;
            }
            var ok = AnswerMatcher.IsCorrect(q.Type, value, q.AcceptedAnswers);
            outcomes.Add(new QuestionOutcome(q, section.Skill, value, ok, ok ? q.Points : 0));
        }

        var auto = outcomes.Where(o => o.IsCorrect is not null).ToList();
        var skills = auto
            .GroupBy(o => o.Skill)
            .Select(g =>
            {
                var total = g.Count();
                var correct = g.Count(o => o.IsCorrect == true);
                var raw = g.Sum(o => o.Points);
                config.Bands.TryGetValue(g.Key.ToString(), out var table);
                return new SkillOutcome(g.Key, correct, total, raw,
                    total == 0 ? 0 : Math.Round(100m * correct / total, 1),
                    BandMath.FromRaw(table, raw));
            })
            .OrderBy(s => s.Skill)
            .ToList();

        // Overall band only when every IELTS skill present in the test has a band.
        var ieltsBands = skills.Where(s => IeltsSkills.Contains(s.Skill)).ToList();
        decimal? overall = ieltsBands.Count > 0 && ieltsBands.All(s => s.Band is not null)
            ? BandMath.RoundOverall(ieltsBands.Select(s => s.Band!.Value))
            : null;

        var levels = auto
            .SelectMany(o => o.Question.Tags.Where(t => t.StartsWith("level.")).Select(t => (Tag: t, o.IsCorrect)))
            .GroupBy(x => x.Tag)
            .ToDictionary(g => g.Key, g => (g.Count(x => x.IsCorrect == true), g.Count()));

        return new ScoreOutcome(
            outcomes, skills,
            Correct: auto.Count(o => o.IsCorrect == true),
            Incorrect: auto.Count(o => o.IsCorrect == false && !string.IsNullOrWhiteSpace(o.Value)),
            Unanswered: auto.Count(o => string.IsNullOrWhiteSpace(o.Value)),
            TotalAutoScored: auto.Count,
            OverallBand: overall,
            LevelAccuracy: levels);
    }

    /// <summary>
    /// Placement: highest consecutive CEFR level (A1 → A2 → B1 → B2) passed at the configured accuracy.
    /// Returns an English level, never an IELTS band.
    /// </summary>
    public static EnglishLevel PlacementLevel(IReadOnlyDictionary<string, (int Correct, int Total)> acc, decimal threshold)
    {
        (string Tag, EnglishLevel Level)[] ladder =
        [
            ("level.a1", EnglishLevel.Elementary),
            ("level.a2", EnglishLevel.PreIntermediate),
            ("level.b1", EnglishLevel.Intermediate),
            ("level.b2", EnglishLevel.UpperIntermediate),
        ];
        var result = EnglishLevel.Beginner;
        foreach (var (tag, level) in ladder)
        {
            if (!acc.TryGetValue(tag, out var a) || a.Total == 0) break;
            if ((decimal)a.Correct / a.Total >= threshold) result = level;
            else break;
        }
        return result;
    }
}
