using System.Text.Json;
using System.Text.Json.Nodes;
using Ielts.Application.Tests;

namespace Ielts.Application.Learning;

/// <summary>
/// Lesson quiz blocks (LessonContent.Kind == Quiz). Body JSON:
/// { "title": "...", "items": [ { "id": "q1", "type": "choice"|"text", "prompt": "...",
///   "options": ["..."], "answer": "..." | ["...", "..."], "explanation": "...", "tag": "grammar.to-be" } ] }
/// Answers and explanations are stripped before sending to the client and graded on the server.
/// </summary>
public static class LessonQuiz
{
    public record Item(string Id, string Type, string Prompt, List<string> Options, List<string> Answers, string Explanation, string? Tag);

    public record ItemResult(string Id, bool Correct, string? Given, IReadOnlyList<string> Answers, string Explanation, string? Tag);

    public static List<Item> Parse(string bodyJson)
    {
        var node = JsonNode.Parse(bodyJson);
        var items = node?["items"]?.AsArray() ?? [];
        var list = new List<Item>();
        foreach (var it in items)
        {
            if (it is null) continue;
            var answers = it["answer"] switch
            {
                JsonArray arr => arr.Select(a => a?.GetValue<string>() ?? "").ToList(),
                JsonValue v => [v.ToString()],
                _ => new List<string>(),
            };
            list.Add(new Item(
                it["id"]?.GetValue<string>() ?? Guid.NewGuid().ToString("N")[..6],
                it["type"]?.GetValue<string>() ?? "choice",
                it["prompt"]?.GetValue<string>() ?? "",
                it["options"]?.AsArray().Select(o => o?.GetValue<string>() ?? "").ToList() ?? [],
                answers,
                it["explanation"]?.GetValue<string>() ?? "",
                it["tag"]?.GetValue<string>()));
        }
        return list;
    }

    /// <summary>Removes answers/explanations so the client cannot read them before submitting.</summary>
    public static string StripAnswers(string bodyJson)
    {
        var node = JsonNode.Parse(bodyJson) as JsonObject;
        if (node?["items"] is JsonArray items)
            foreach (var it in items.OfType<JsonObject>())
            {
                it.Remove("answer");
                it.Remove("explanation");
            }
        return node?.ToJsonString() ?? "{}";
    }

    public static List<ItemResult> Grade(IEnumerable<Item> items, IReadOnlyDictionary<string, string?> given)
    {
        var results = new List<ItemResult>();
        foreach (var item in items)
        {
            given.TryGetValue(item.Id, out var value);
            var ok = !string.IsNullOrWhiteSpace(value) &&
                     item.Answers.Any(a => AnswerMatcher.Normalise(a) == AnswerMatcher.Normalise(value!));
            results.Add(new ItemResult(item.Id, ok, value, item.Answers, item.Explanation, item.Tag));
        }
        return results;
    }

    public static int Score(IReadOnlyCollection<ItemResult> results) =>
        results.Count == 0 ? 100 : (int)Math.Round(100.0 * results.Count(r => r.Correct) / results.Count);
}
