using System.Text.Json;
using Ielts.Application.Analytics;
using Ielts.Domain.Common;
using Microsoft.Extensions.Configuration;

namespace Ielts.Infrastructure.Seed;

/// <summary>Reads content/tags.json: { "grammar.past-simple": { "label": "Thì quá khứ đơn", "skill": "Grammar" } }.</summary>
public class TagCatalog : ITagCatalog, Ielts.Application.Writing.ITagCatalogKeys
{
    private readonly Dictionary<string, TagInfo> _tags = new(StringComparer.OrdinalIgnoreCase);

    public TagCatalog(IConfiguration config)
    {
        var root = config["Content:Path"] is { Length: > 0 } p ? Path.GetFullPath(p) : Path.Combine(AppContext.BaseDirectory, "content");
        var file = Path.Combine(root, "tags.json");
        if (!File.Exists(file)) return;

        var raw = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(file), ContentSeeder.Json) ?? [];
        foreach (var (tag, e) in raw)
            _tags[tag] = new TagInfo(tag, e.Label, e.Skill ?? SkillFromPrefix(tag));
    }

    public IReadOnlyCollection<string> Keys => _tags.Keys;

    public TagInfo Get(string tag) =>
        _tags.TryGetValue(tag, out var info) ? info : new TagInfo(tag, Humanise(tag), SkillFromPrefix(tag));

    public bool IsKnowledgeTag(string tag) =>
        !string.IsNullOrWhiteSpace(tag) && !tag.StartsWith("level.", StringComparison.OrdinalIgnoreCase);

    private static Skill SkillFromPrefix(string tag) => tag.Split('.')[0].ToLowerInvariant() switch
    {
        "grammar" => Skill.Grammar,
        "vocab" or "vocabulary" => Skill.Vocabulary,
        "listening" => Skill.Listening,
        "reading" => Skill.Reading,
        "writing" => Skill.Writing,
        "speaking" => Skill.Speaking,
        "pron" or "pronunciation" => Skill.Pronunciation,
        _ => Skill.Strategy,
    };

    private static string Humanise(string tag)
    {
        var parts = tag.Split('.', 2);
        var name = (parts.Length > 1 ? parts[1] : parts[0]).Replace('-', ' ');
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    private sealed class Entry
    {
        public string Label { get; set; } = "";
        public Skill? Skill { get; set; }
    }
}
