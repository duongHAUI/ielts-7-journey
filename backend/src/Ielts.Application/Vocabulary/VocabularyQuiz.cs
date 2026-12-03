using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Ielts.Application.Tests;

namespace Ielts.Application.Vocabulary;

public record QuizWord(Guid Id, string Word, string PartOfSpeech, string MeaningVi, string? Example, IReadOnlyList<string> Collocations, string Topic);

public class QuizQuestion
{
    public string Id { get; set; } = "";
    /// <summary>meaning | word | fill-blank | listen | match | scramble | collocation</summary>
    public string Type { get; set; } = "";
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = [];
    /// <summary>Text read aloud by TTS for "listen" questions.</summary>
    public string? AudioText { get; set; }
    public List<string> Letters { get; set; } = [];
    public List<string> Left { get; set; } = [];
    public List<string> Right { get; set; } = [];
    public List<Guid> ItemIds { get; set; } = [];

    // ---- answer key: stripped before sending to the client ----
    [JsonPropertyName("answer")] public string Answer { get; set; } = "";
    /// <summary>For match: Left[i] → Right index answer.</summary>
    public List<int> MatchKey { get; set; } = [];
    public string Explanation { get; set; } = "";
}

public record QuizItemGrade(string QuestionId, string Type, bool Correct, string? Given, string Answer, string Explanation, IReadOnlyList<(Guid ItemId, bool Correct)> Words, int Points, int MaxPoints);

/// <summary>Builds and grades vocabulary quizzes. Pure; randomness injected for tests.</summary>
public static partial class VocabularyQuiz
{
    public static readonly string[] Modes = ["meaning", "word", "fill-blank", "listen", "match", "scramble", "collocation"];

    public static List<QuizQuestion> Build(IReadOnlyList<QuizWord> targets, IReadOnlyList<QuizWord> distractorPool, string mode, Random rng)
    {
        var questions = new List<QuizQuestion>();
        var pool = distractorPool.Concat(targets).DistinctBy(w => w.Word.ToLowerInvariant()).ToList();
        var i = 0;

        if (mode == "match")
        {
            foreach (var chunk in targets.Chunk(5).Where(c => c.Length >= 2))
                questions.Add(Match(chunk, $"q{++i}", rng));
            return questions;
        }

        foreach (var w in targets)
        {
            var m = mode == "mixed" ? PickMode(w, rng) : mode;
            var q = m switch
            {
                "meaning" => Choice(w, $"q{++i}", "meaning", $"\"{w.Word}\" ({w.PartOfSpeech}) nghĩa là gì?", w.MeaningVi, Distract(pool, w, x => x.MeaningVi, rng), rng),
                "word" => Choice(w, $"q{++i}", "word", $"Từ nào có nghĩa: \"{w.MeaningVi}\"?", w.Word, Distract(pool, w, x => x.Word, rng), rng),
                "listen" => Listen(w, $"q{++i}", pool, rng),
                "scramble" => Scramble(w, $"q{++i}", rng),
                "fill-blank" when Blank(w.Example, w.Word) is { } s => Choice(w, $"q{++i}", "fill-blank", $"Điền từ phù hợp: {s}", w.Word, Distract(pool, w, x => x.Word, rng), rng),
                "collocation" when CollocationBlank(w) is { } c => Choice(w, $"q{++i}", "collocation", $"Hoàn thành collocation: {c}", w.Word, Distract(pool, w, x => x.Word, rng), rng),
                _ => Choice(w, $"q{++i}", "meaning", $"\"{w.Word}\" ({w.PartOfSpeech}) nghĩa là gì?", w.MeaningVi, Distract(pool, w, x => x.MeaningVi, rng), rng),
            };
            questions.Add(q);
        }
        return questions;
    }

    private static string PickMode(QuizWord w, Random rng)
    {
        var options = new List<string> { "meaning", "word", "listen", "scramble" };
        if (Blank(w.Example, w.Word) is not null) options.Add("fill-blank");
        if (CollocationBlank(w) is not null) options.Add("collocation");
        return options[rng.Next(options.Count)];
    }

    private static List<string> Distract(IReadOnlyList<QuizWord> pool, QuizWord target, Func<QuizWord, string> pick, Random rng)
    {
        var correct = pick(target);
        // Prefer distractors with the same part of speech so the question is not trivially guessable.
        return pool.Where(x => x.Id != target.Id && !string.Equals(pick(x), correct, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.PartOfSpeech == target.PartOfSpeech ? 0 : 1).ThenBy(_ => rng.Next())
            .Select(pick).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToList();
    }

    private static QuizQuestion Choice(QuizWord w, string id, string type, string prompt, string answer, List<string> distractors, Random rng)
    {
        var options = distractors.Append(answer).OrderBy(_ => rng.Next()).ToList();
        return new QuizQuestion
        {
            Id = id, Type = type, Prompt = prompt, Options = options, Answer = answer, ItemIds = [w.Id],
            Explanation = Explain(w),
        };
    }

    private static QuizQuestion Listen(QuizWord w, string id, IReadOnlyList<QuizWord> pool, Random rng)
    {
        var q = Choice(w, id, "listen", "Nghe và chọn từ bạn nghe được", w.Word, Distract(pool, w, x => x.Word, rng), rng);
        q.AudioText = w.Word;
        return q;
    }

    private static QuizQuestion Scramble(QuizWord w, string id, Random rng)
    {
        var letters = w.Word.ToLowerInvariant().Where(c => c != ' ').Select(c => c.ToString()).ToList();
        var shuffled = letters.OrderBy(_ => rng.Next()).ToList();
        if (shuffled.SequenceEqual(letters) && letters.Count > 1) shuffled.Reverse();
        return new QuizQuestion
        {
            Id = id, Type = "scramble", Prompt = $"Sắp xếp các chữ cái thành từ có nghĩa: \"{w.MeaningVi}\"",
            Letters = shuffled, Answer = w.Word, ItemIds = [w.Id], Explanation = Explain(w),
        };
    }

    private static QuizQuestion Match(IReadOnlyList<QuizWord> words, string id, Random rng)
    {
        var right = words.Select(w => w.MeaningVi).OrderBy(_ => rng.Next()).ToList();
        return new QuizQuestion
        {
            Id = id, Type = "match", Prompt = "Ghép mỗi từ với nghĩa đúng",
            Left = words.Select(w => w.Word).ToList(), Right = right,
            MatchKey = words.Select(w => right.IndexOf(w.MeaningVi)).ToList(),
            Answer = string.Join("; ", words.Select(w => $"{w.Word} = {w.MeaningVi}")),
            ItemIds = words.Select(w => w.Id).ToList(),
            Explanation = string.Join(" · ", words.Select(w => $"{w.Word}: {w.MeaningVi}")),
        };
    }

    public static string? Blank(string? sentence, string word)
    {
        if (string.IsNullOrWhiteSpace(sentence)) return null;
        // Matches the word and simple inflections (-s, -es, -ed, -d, -ing).
        var rx = new Regex($@"\b{Regex.Escape(word)}(s|es|ed|d|ing)?\b", RegexOptions.IgnoreCase);
        return rx.IsMatch(sentence) ? rx.Replace(sentence, "_____", 1) : null;
    }

    private static string? CollocationBlank(QuizWord w) =>
        w.Collocations.Select(c => Blank(c, w.Word)).FirstOrDefault(c => c is not null && c != "_____");

    private static string Explain(QuizWord w) =>
        $"{w.Word} ({w.PartOfSpeech}): {w.MeaningVi}." + (string.IsNullOrWhiteSpace(w.Example) ? "" : $" Ví dụ: {w.Example}");

    /// <summary>Grades answers. Match answers are "i:j,i:j" (left index : right index).</summary>
    public static List<QuizItemGrade> Grade(IReadOnlyList<QuizQuestion> questions, IReadOnlyDictionary<string, string?> answers)
    {
        var result = new List<QuizItemGrade>();
        foreach (var q in questions)
        {
            answers.TryGetValue(q.Id, out var given);
            if (q.Type == "match")
            {
                var map = ParseMatch(given);
                var words = q.ItemIds.Select((id, i) => (id, map.TryGetValue(i, out var j) && j == q.MatchKey[i])).ToList();
                var pts = words.Count(w => w.Item2);
                result.Add(new QuizItemGrade(q.Id, q.Type, pts == words.Count, given, q.Answer, q.Explanation, words, pts, words.Count));
                continue;
            }
            var ok = !string.IsNullOrWhiteSpace(given) && AnswerMatcher.Normalise(given) == AnswerMatcher.Normalise(q.Answer);
            result.Add(new QuizItemGrade(q.Id, q.Type, ok, given, q.Answer, q.Explanation, [(q.ItemIds[0], ok)], ok ? 1 : 0, 1));
        }
        return result;
    }

    private static Dictionary<int, int> ParseMatch(string? s)
    {
        var d = new Dictionary<int, int>();
        foreach (var part in (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            if (kv.Length == 2 && int.TryParse(kv[0], out var a) && int.TryParse(kv[1], out var b)) d[a] = b;
        }
        return d;
    }
}
