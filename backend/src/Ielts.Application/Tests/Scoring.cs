using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ielts.Domain.Tests;

namespace Ielts.Application.Tests;

/// <summary>Answer normalisation and matching rules (pure, unit-tested).</summary>
public static partial class AnswerMatcher
{
    public static bool IsAutoScored(QuestionType t) => t is not (QuestionType.WritingTask or QuestionType.SpeakingPrompt);

    public static bool IsCorrect(QuestionType type, string? value, IReadOnlyList<string> accepted)
    {
        if (string.IsNullOrWhiteSpace(value) || accepted.Count == 0) return false;

        if (type == QuestionType.MultipleSelect)
        {
            var given = SplitKeys(value);
            // Accepted entry like "A,C" -> the exact set is required.
            return accepted.Any(a => SplitKeys(a).SetEquals(given));
        }

        if (type is QuestionType.TrueFalseNotGiven or QuestionType.YesNoNotGiven)
        {
            var v = NormaliseTfng(value);
            return accepted.Any(a => NormaliseTfng(a) == v);
        }

        var n = Normalise(value);
        return accepted.Any(a => Normalise(a) == n);
    }

    /// <summary>Case/space/edge-punctuation insensitive; keeps inner characters (numbers, hyphens).</summary>
    public static string Normalise(string s)
    {
        var t = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormC);
        t = Spaces().Replace(t, " ");
        t = t.Trim('.', ',', ';', ':', '!', '?', '"', '\'', ' ');
        return t;
    }

    private static string NormaliseTfng(string s) => Normalise(s).Replace(" ", "") switch
    {
        "t" or "true" => "true",
        "f" or "false" => "false",
        "y" or "yes" => "yes",
        "n" or "no" => "no",
        "ng" or "notgiven" => "notgiven",
        var x => x,
    };

    private static HashSet<string> SplitKeys(string s) =>
        s.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
         .Select(x => x.ToUpperInvariant()).ToHashSet();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

/// <summary>Per-test scoring configuration stored as JSON on <see cref="Test.ScoringConfigJson"/>.</summary>
public class ScoringConfig
{
    /// <summary>Raw score → band tables per skill, e.g. "Listening": [{ "min": 39, "band": 9.0 }, ...].</summary>
    public Dictionary<string, List<BandStep>> Bands { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Placement mode: accuracy threshold per CEFR level tag to be considered "passed".</summary>
    public decimal LevelThreshold { get; set; } = 0.6m;

    public static ScoringConfig Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new ScoringConfig();
        try
        {
            return JsonSerializer.Deserialize<ScoringConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? new ScoringConfig();
        }
        catch (JsonException)
        {
            return new ScoringConfig();
        }
    }
}

public record BandStep(decimal Min, decimal Band);

public static class BandMath
{
    /// <summary>Raw score to band using the test's table (highest step whose Min ≤ raw). Null when no table.</summary>
    public static decimal? FromRaw(IReadOnlyList<BandStep>? table, decimal raw)
    {
        if (table is null || table.Count == 0) return null;
        var step = table.Where(s => raw >= s.Min).MaxBy(s => s.Min);
        return step?.Band ?? 0m;
    }

    /// <summary>
    /// IELTS overall: mean of the skill bands rounded to the nearest half band
    /// (.25 rounds up to .5, .75 rounds up to the next whole band).
    /// </summary>
    public static decimal RoundOverall(IEnumerable<decimal> bands)
    {
        var list = bands.ToList();
        if (list.Count == 0) return 0;
        var mean = list.Average();
        var whole = Math.Floor(mean);
        var frac = mean - whole;
        return frac switch
        {
            < 0.25m => whole,
            < 0.75m => whole + 0.5m,
            _ => whole + 1m,
        };
    }

    /// <summary>Round any estimate to the nearest 0.5 and clamp to 0..9.</summary>
    public static decimal ToHalf(decimal v) => Math.Clamp(Math.Round(v * 2, MidpointRounding.AwayFromZero) / 2, 0, 9);

    public static string Format(decimal b) => b.ToString("0.0", CultureInfo.InvariantCulture);
}
