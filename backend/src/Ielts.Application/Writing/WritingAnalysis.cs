using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ielts.Application.Tests;
using Ielts.Domain.Writing;

namespace Ielts.Application.Writing;

/// <summary>Validated evaluation produced by AI (or the demo heuristics).</summary>
public class EvaluationPayload
{
    public decimal Task { get; set; }
    public decimal Coherence { get; set; }
    public decimal Lexical { get; set; }
    public decimal Grammar { get; set; }
    public decimal Overall => BandMath.RoundOverall([Task, Coherence, Lexical, Grammar]);
    public string Summary { get; set; } = "";
    public List<string> Strengths { get; set; } = [];
    public List<string> Weaknesses { get; set; } = [];
    public List<string> TaskIssues { get; set; } = [];
    public List<string> StructureIssues { get; set; } = [];
    public List<string> Improvements { get; set; } = [];
    public List<CorrectionPayload> Corrections { get; set; } = [];
    public JsonObject Vocabulary { get; set; } = [];
    public JsonObject Grammar_ { get; set; } = [];
    public JsonObject Structure { get; set; } = [];
    public JsonObject Plan { get; set; } = [];
}

public class CorrectionPayload
{
    public int SentenceIndex { get; set; }
    public string Original { get; set; } = "";
    public string Suggested { get; set; } = "";
    public string Category { get; set; } = "Grammar";
    public CorrectionKind Kind { get; set; }
    public Severity Severity { get; set; }
    public string Explanation { get; set; } = "";
    public string WhyBetter { get; set; } = "";
    public string? StudyTopic { get; set; }
    public string? Tag { get; set; }
}

public static partial class WritingText
{
    public static int CountWords(string? s) => string.IsNullOrWhiteSpace(s) ? 0 : Words().Matches(s).Count;

    public static List<string> Sentences(string text) =>
        SentenceSplit().Split(text.Trim()).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

    public static string Collapse(string s) => Spaces().Replace(s, " ").Trim();

    /// <summary>The correction's original text must exist in the essay (whitespace-insensitive).</summary>
    public static bool Contains(string essay, string fragment) =>
        fragment.Length >= 2 && Collapse(essay).Contains(Collapse(fragment), StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"[A-Za-zÀ-ỹ0-9]+(?:['’-][A-Za-zÀ-ỹ0-9]+)*")] private static partial Regex Words();
    [GeneratedRegex(@"(?<=[.!?])\s+")] private static partial Regex SentenceSplit();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
}

/// <summary>JSON schema for structured evaluation output (strict: all properties required, no extras).</summary>
public static class EvaluationSchema
{
    public static readonly string[] Categories = ["Grammar", "Vocabulary", "Coherence", "TaskResponse", "Punctuation", "Spelling", "Style"];

    private static JsonObject Obj(params (string Name, JsonNode Schema)[] props)
    {
        var p = new JsonObject();
        foreach (var (n, s) in props) p[n] = s;
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = p,
            ["required"] = new JsonArray(props.Select(x => (JsonNode)JsonValue.Create(x.Name)!).ToArray()),
            ["additionalProperties"] = false,
        };
    }
    private static JsonObject Str() => new() { ["type"] = "string" };
    private static JsonObject Num() => new() { ["type"] = "number" };
    private static JsonObject Int() => new() { ["type"] = "integer" };
    private static JsonObject Arr(JsonNode items) => new() { ["type"] = "array", ["items"] = items };
    private static JsonObject Enum(params string[] values) => new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()) };

    public static JsonObject Build() => Obj(
        ("criteria", Obj(("task", Num()), ("coherence", Num()), ("lexical", Num()), ("grammar", Num()))),
        ("summary", Str()),
        ("strengths", Arr(Str())),
        ("weaknesses", Arr(Str())),
        ("taskIssues", Arr(Str())),
        ("structureIssues", Arr(Str())),
        ("improvements", Arr(Str())),
        ("corrections", Arr(Obj(
            ("sentenceIndex", Int()), ("original", Str()), ("suggested", Str()),
            ("category", Enum(Categories)), ("kind", Enum("Error", "Unnatural", "Advanced", "Style")),
            ("severity", Enum("Minor", "Moderate", "Major")), ("explanation", Str()), ("whyBetter", Str()),
            ("studyTopic", Str()), ("tag", Str())))),
        ("vocabulary", Obj(
            ("repeatedWords", Arr(Obj(("word", Str()), ("count", Int()), ("alternatives", Arr(Str()))))),
            ("weakChoices", Arr(Obj(("original", Str()), ("better", Str()), ("note", Str())))),
            ("collocations", Arr(Str())),
            ("comment", Str()))),
        ("grammar", Obj(
            ("mistakeTypes", Arr(Obj(("type", Str()), ("count", Int()), ("example", Str())))),
            ("sentenceVariety", Str()),
            ("comment", Str()))),
        ("structure", Obj(("introduction", Str()), ("body", Str()), ("conclusion", Str()), ("progression", Str()))),
        ("plan", Obj(("topWeaknesses", Arr(Str())), ("exercises", Arr(Str())), ("nextTask", Str())))
    );
}

/// <summary>Parses + validates model output. Returns null with an error message when the output is unusable.</summary>
public static class EvaluationValidator
{
    public static (EvaluationPayload? Payload, string? Error) Parse(string text, string essay, IReadOnlySet<string> allowedTags)
    {
        using var doc = Ai.AiJson.TryParseObject(text);
        if (doc is null) return (null, "Output is not a JSON object.");
        JsonObject root;
        try { root = JsonNode.Parse(doc.RootElement.GetRawText())!.AsObject(); }
        catch { return (null, "Output is not valid JSON."); }

        if (root["criteria"] is not JsonObject c) return (null, "Missing 'criteria'.");
        decimal? Band(string k) => c[k] is JsonValue v && v.TryGetValue<decimal>(out var d) && d is >= 0 and <= 9 ? BandMath.ToHalf(d) : null;
        var bands = new[] { Band("task"), Band("coherence"), Band("lexical"), Band("grammar") };
        if (bands.Any(b => b is null)) return (null, "Each criterion band must be a number between 0 and 9.");
        if (root["summary"]?.GetValue<string>() is not { Length: > 0 } summary) return (null, "Missing 'summary'.");

        List<string> Strings(string k) => (root[k] as JsonArray)?.Select(n => n?.GetValue<string>() ?? "").Where(x => x.Length > 0).Take(12).ToList() ?? [];

        var corrections = new List<CorrectionPayload>();
        foreach (var n in (root["corrections"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var original = n["original"]?.GetValue<string>() ?? "";
            var suggested = n["suggested"]?.GetValue<string>() ?? "";
            // Never accept a correction for text the learner did not write.
            if (!WritingText.Contains(essay, original) || string.IsNullOrWhiteSpace(suggested)) continue;
            var tag = n["tag"]?.GetValue<string>();
            corrections.Add(new CorrectionPayload
            {
                SentenceIndex = n["sentenceIndex"] is JsonValue si && si.TryGetValue<int>(out var i) ? i : 0,
                Original = original.Trim(),
                Suggested = suggested.Trim(),
                Category = EvaluationSchema.Categories.Contains(n["category"]?.GetValue<string>()) ? n["category"]!.GetValue<string>() : "Grammar",
                Kind = Enum.TryParse<CorrectionKind>(n["kind"]?.GetValue<string>(), out var k) ? k : CorrectionKind.Error,
                Severity = Enum.TryParse<Severity>(n["severity"]?.GetValue<string>(), out var sv) ? sv : Severity.Minor,
                Explanation = n["explanation"]?.GetValue<string>() ?? "",
                WhyBetter = n["whyBetter"]?.GetValue<string>() ?? "",
                StudyTopic = n["studyTopic"]?.GetValue<string>() is { Length: > 0 } st ? st : null,
                Tag = tag is not null && allowedTags.Contains(tag) ? tag : null,
            });
            if (corrections.Count >= 40) break;
        }

        return (new EvaluationPayload
        {
            Task = bands[0]!.Value, Coherence = bands[1]!.Value, Lexical = bands[2]!.Value, Grammar = bands[3]!.Value,
            Summary = summary,
            Strengths = Strings("strengths"), Weaknesses = Strings("weaknesses"), TaskIssues = Strings("taskIssues"),
            StructureIssues = Strings("structureIssues"), Improvements = Strings("improvements"),
            Corrections = corrections,
            Vocabulary = root["vocabulary"] as JsonObject is { } v ? (JsonObject)v.DeepClone() : [],
            Grammar_ = root["grammar"] as JsonObject is { } g ? (JsonObject)g.DeepClone() : [],
            Structure = root["structure"] as JsonObject is { } s ? (JsonObject)s.DeepClone() : [],
            Plan = root["plan"] as JsonObject is { } pl ? (JsonObject)pl.DeepClone() : [],
        }, null);
    }
}

/// <summary>
/// Rule-based DEMO evaluation used only when no AI provider is configured and demo mode is allowed.
/// It detects a few common, objective errors; it is clearly labelled and never presented as AI scoring.
/// </summary>
public static partial class DemoWritingEvaluator
{
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    { "the", "a", "an", "and", "or", "but", "to", "of", "in", "on", "is", "are", "was", "were", "it", "this", "that", "i", "my", "for", "with", "be", "as", "at", "they", "we", "you", "he", "she", "their", "can", "will", "have", "has", "not", "so", "because", "do", "does" };

    public static EvaluationPayload Evaluate(WritingTaskType task, string essay, int minWords)
    {
        var sentences = WritingText.Sentences(essay);
        var words = WritingText.CountWords(essay);
        var corrections = new List<CorrectionPayload>();

        void Add(int idx, string original, string suggested, string cat, string expl, string tag, Severity sev = Severity.Moderate) =>
            corrections.Add(new CorrectionPayload { SentenceIndex = idx, Original = original, Suggested = suggested, Category = cat, Kind = CorrectionKind.Error, Severity = sev, Explanation = expl, WhyBetter = "Sửa lỗi giúp câu đúng ngữ pháp và dễ hiểu hơn.", Tag = tag, StudyTopic = tag });

        for (var i = 0; i < sentences.Count; i++)
        {
            var s = sentences[i];
            var firstTwo = string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2));
            if (char.IsLower(s[0])) Add(i, firstTwo, char.ToUpper(firstTwo[0]) + firstTwo[1..], "Punctuation", "Câu phải bắt đầu bằng chữ in hoa.", "writing.common-errors", Severity.Minor);
            else if (LowerI().Match(s) is { Success: true } m) Add(i, m.Value.Trim(), "I" + m.Value.Trim()[1..], "Grammar", "Đại từ “I” luôn viết hoa.", "grammar.pronouns", Severity.Minor);
            if (PeopleIs().Match(s) is { Success: true } pi) Add(i, pi.Value, pi.Value.Replace(" is", " are", StringComparison.OrdinalIgnoreCase), "Grammar", "“People” là danh từ số nhiều nên đi với “are”.", "grammar.subject-verb-agreement");
            if (AVowel().Match(s) is { Success: true } av) Add(i, av.Value, "an" + av.Value[1..], "Grammar", "Dùng “an” trước từ bắt đầu bằng âm nguyên âm.", "grammar.articles", Severity.Minor);
            if (Uncountable().Match(s) is { Success: true } un) Add(i, un.Value, un.Value[..^1], "Grammar", "Danh từ không đếm được không thêm -s.", "grammar.plurals");
            if (AlthoughBut().IsMatch(s)) Add(i, s, AlthoughButFix().Replace(s, ","), "Grammar", "Không dùng “although” và “but” trong cùng một câu.", "writing.common-errors");
            if (DiscussAbout().Match(s) is { Success: true } da) Add(i, da.Value, da.Value.Replace(" about", ""), "Vocabulary", "“discuss” không đi với “about”.", "vocab.collocations", Severity.Minor);
            if (WritingText.CountWords(s) > 40) Add(i, s.Length > 80 ? s[..80] : s, "(Tách thành 2 câu ngắn hơn)", "Coherence", "Câu quá dài (trên 40 từ) dễ gây lỗi và khó theo dõi.", "grammar.sentence-structure", Severity.Minor);
        }

        var tokens = Regex.Matches(essay.ToLowerInvariant(), @"[a-z']+").Select(m => m.Value).ToList();
        var repeated = tokens.Where(t => t.Length > 3 && !Stop.Contains(t)).GroupBy(t => t).Where(g => g.Count() >= 4)
            .OrderByDescending(g => g.Count()).Take(5).Select(g => new JsonObject { ["word"] = g.Key, ["count"] = g.Count(), ["alternatives"] = new JsonArray() }).ToList();
        var unique = tokens.Count == 0 ? 0 : (double)tokens.Distinct().Count() / tokens.Count;
        var linkers = LinkingWords().Matches(essay).Count;
        var paragraphs = essay.Split(["\n\n", "\r\n\r\n"], StringSplitOptions.RemoveEmptyEntries).Length;

        decimal Clamp(double v) => BandMath.ToHalf((decimal)Math.Clamp(v, 3.0, 6.5));
        var lengthRatio = minWords > 0 ? Math.Min(1.0, (double)words / minWords) : 1.0;
        var errorRate = sentences.Count == 0 ? 1 : (double)corrections.Count / sentences.Count;

        var payload = new EvaluationPayload
        {
            Task = Clamp(3.5 + 3 * lengthRatio),
            Coherence = Clamp(4 + Math.Min(1.5, linkers * 0.3) + (paragraphs >= 3 ? 0.5 : 0)),
            Lexical = Clamp(3.5 + unique * 4 - repeated.Count * 0.25),
            Grammar = Clamp(6 - errorRate * 3),
            Summary = "Đây là đánh giá DEMO bằng quy tắc đơn giản (chưa cấu hình AI). Kết quả chỉ phát hiện một số lỗi cơ bản như viết hoa, mạo từ, hòa hợp chủ–vị và độ dài bài; điểm không phản ánh band thật.",
            Strengths = words >= minWords ? ["Bài viết đạt số từ tối thiểu."] : [],
            Weaknesses = words < minWords ? [$"Bài viết mới có {words}/{minWords} từ – cần phát triển ý đầy đủ hơn."] : [],
            Improvements = ["Cấu hình AI provider để nhận nhận xét chi tiết về nội dung, mạch lạc và từ vựng."],
            Corrections = corrections,
            Vocabulary = new JsonObject { ["repeatedWords"] = new JsonArray(repeated.ToArray()), ["weakChoices"] = new JsonArray(), ["collocations"] = new JsonArray(), ["comment"] = repeated.Count > 0 ? "Một số từ lặp lại nhiều lần – hãy thử dùng từ đồng nghĩa." : "" },
            Grammar_ = new JsonObject { ["mistakeTypes"] = new JsonArray(corrections.GroupBy(c => c.Tag).Select(g => (JsonNode)new JsonObject { ["type"] = g.Key ?? "other", ["count"] = g.Count(), ["example"] = g.First().Original }).ToArray()), ["sentenceVariety"] = "", ["comment"] = "" },
            Structure = new JsonObject { ["introduction"] = "", ["body"] = "", ["conclusion"] = "", ["progression"] = paragraphs < 2 && task is WritingTaskType.Task1 or WritingTaskType.Task2 ? "Bài viết nên chia đoạn rõ ràng (mở bài – thân bài – kết bài)." : "" },
            Plan = new JsonObject { ["topWeaknesses"] = new JsonArray(corrections.Select(c => c.Explanation).Distinct().Take(3).Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()), ["exercises"] = new JsonArray(), ["nextTask"] = "" },
        };
        return payload;
    }

    [GeneratedRegex(@"(?<=\s)i\s+\w+")] private static partial Regex LowerI();
    [GeneratedRegex(@"\bpeople is\b", RegexOptions.IgnoreCase)] private static partial Regex PeopleIs();
    [GeneratedRegex(@"\ba (?=[aeio][a-z])\w+", RegexOptions.IgnoreCase)] private static partial Regex AVowel();
    [GeneratedRegex(@"\b(informations|advices|equipments|furnitures|knowledges|researches)\b", RegexOptions.IgnoreCase)] private static partial Regex Uncountable();
    [GeneratedRegex(@"\balthough\b[^.]*,\s*but\b", RegexOptions.IgnoreCase)] private static partial Regex AlthoughBut();
    [GeneratedRegex(@",\s*but\b", RegexOptions.IgnoreCase)] private static partial Regex AlthoughButFix();
    [GeneratedRegex(@"\bdiscuss(es|ed)? about\b", RegexOptions.IgnoreCase)] private static partial Regex DiscussAbout();
    [GeneratedRegex(@"\b(however|moreover|furthermore|therefore|for example|for instance|in addition|on the other hand|in conclusion|firstly|secondly|finally|as a result)\b", RegexOptions.IgnoreCase)] private static partial Regex LinkingWords();
}
