using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ielts.Domain.Learning;
using Ielts.Domain.Speaking;
using Ielts.Domain.Tests;
using Ielts.Domain.Vocabulary;
using Ielts.Domain.Writing;
using Ielts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ielts.Infrastructure.Seed;

/// <summary>
/// Imports self-authored content from JSON files (content/**). Idempotent: rows are upserted by
/// stable keys (stage code, lesson slug, test slug...). All imported rows are flagged IsSeed = true.
/// Never creates user data.
/// </summary>
public class ContentSeeder(AppDbContext db, IConfiguration config, ILogger<ContentSeeder> logger)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private string Root => config["Content:Path"] is { Length: > 0 } p
        ? Path.GetFullPath(p)
        : Path.Combine(AppContext.BaseDirectory, "content");

    public async Task SeedAsync(CancellationToken ct)
    {
        if (!Directory.Exists(Root))
        {
            logger.LogWarning("Content folder not found at {Root}; skipping seed.", Root);
            return;
        }

        await SeedStagesAsync(ct);
        await SeedVocabularyAsync(ct);
        await SeedWritingPromptsAsync(ct);
        await SeedSpeakingAsync(ct);
        await SeedTestsAsync(ct);
        logger.LogInformation("Content seed finished from {Root}.", Root);
    }

    // ---------------- Roadmap ----------------
    private async Task SeedStagesAsync(CancellationToken ct)
    {
        foreach (var (file, text) in ReadFiles("roadmap"))
        {
            var sf = Deserialize<StageFile>(text, file);
            var stage = await db.LearningStages.Include(s => s.Modules)
                .FirstOrDefaultAsync(s => s.Code == sf.Code, ct);
            if (stage is null)
            {
                stage = new LearningStage { Code = sf.Code };
                db.LearningStages.Add(stage);
            }
            stage.Order = sf.Order;
            stage.Title = sf.Title;
            stage.Subtitle = sf.Subtitle;
            stage.Description = sf.Description;
            stage.BandLabel = sf.BandLabel;
            stage.EstimatedHours = sf.EstimatedHours;
            stage.Goals = sf.Goals;
            stage.IsSeed = true;

            foreach (var mf in sf.Modules)
            {
                var module = stage.Modules.FirstOrDefault(m => m.Order == mf.Order);
                if (module is null)
                {
                    module = new LearningModule { Order = mf.Order, StageId = stage.Id };
                    stage.Modules.Add(module);
                }
                module.Title = mf.Title;
                module.Description = mf.Description;
                module.Skill = mf.Skill;
                module.IsSeed = true;

                for (var i = 0; i < mf.Lessons.Count; i++)
                    await UpsertLessonAsync(module, mf.Lessons[i], i + 1, ct);
            }
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task UpsertLessonAsync(LearningModule module, LessonFile lf, int order, CancellationToken ct)
    {
        var hash = Hash(JsonSerializer.Serialize(lf, Json));
        var lesson = await db.Lessons.Include(l => l.Contents).FirstOrDefaultAsync(l => l.Slug == lf.Slug, ct)
                     ?? db.Lessons.Local.FirstOrDefault(l => l.Slug == lf.Slug);
        if (lesson is null)
        {
            lesson = new Lesson { Slug = lf.Slug };
            db.Lessons.Add(lesson);
        }
        else if (lesson.ContentHash == hash && lesson.ModuleId == module.Id && lesson.Order == order)
        {
            return;
        }

        lesson.ModuleId = module.Id;
        lesson.Order = order;
        lesson.Title = lf.Title;
        lesson.Summary = lf.Summary;
        lesson.Skill = lf.Skill;
        lesson.Type = lf.Type;
        lesson.Difficulty = lf.Difficulty;
        lesson.EstimatedMinutes = lf.EstimatedMinutes;
        lesson.Tags = lf.Tags;
        lesson.PassScore = lf.PassScore;
        lesson.IsSeed = true;
        lesson.ContentHash = hash;

        // Lesson content has no user references -> safe to replace.
        db.LessonContents.RemoveRange(lesson.Contents);
        lesson.Contents = lf.Contents.Select((c, i) => new LessonContent
        {
            Order = i + 1,
            Kind = c.Kind,
            BodyJson = c.Body.GetRawText(),
        }).ToList();
    }

    // ---------------- Vocabulary ----------------
    private async Task SeedVocabularyAsync(CancellationToken ct)
    {
        foreach (var (file, text) in ReadFiles("vocabulary"))
        {
            var items = Deserialize<List<VocabularyFile>>(text, file);
            var words = items.Select(i => i.Word).ToList();
            var existing = await db.VocabularyItems.Include(v => v.Examples)
                .Where(v => v.OwnerUserId == null && words.Contains(v.Word)).ToListAsync(ct);

            foreach (var vf in items)
            {
                var item = existing.FirstOrDefault(v => v.Word == vf.Word && v.PartOfSpeech == vf.Pos);
                if (item is null)
                {
                    item = new VocabularyItem { Word = vf.Word, PartOfSpeech = vf.Pos };
                    db.VocabularyItems.Add(item);
                    existing.Add(item);
                }
                item.Phonetic = vf.Phonetic;
                item.MeaningVi = vf.MeaningVi;
                item.MeaningEn = vf.MeaningEn;
                item.Level = vf.Level;
                item.Topic = vf.Topic;
                item.Collocations = vf.Collocations;
                item.Synonyms = vf.Synonyms;
                item.Antonyms = vf.Antonyms;
                item.IsAcademic = vf.Academic;
                item.IsSeed = true;
                db.VocabularyExamples.RemoveRange(item.Examples);
                item.Examples = vf.Examples.Select(e => new VocabularyExample { Sentence = e.Sentence, TranslationVi = e.Vi }).ToList();
            }
            await db.SaveChangesAsync(ct);
        }
    }

    // ---------------- Writing ----------------
    private async Task SeedWritingPromptsAsync(CancellationToken ct)
    {
        foreach (var (file, text) in ReadFiles("writing"))
        {
            foreach (var pf in Deserialize<List<WritingPromptFile>>(text, file))
            {
                var p = await db.WritingPrompts.FirstOrDefaultAsync(x => x.Slug == pf.Slug, ct);
                if (p is null) { p = new WritingPrompt { Slug = pf.Slug }; db.WritingPrompts.Add(p); }
                p.TaskType = pf.TaskType;
                p.Title = pf.Title;
                p.PromptText = pf.Prompt;
                p.VisualJson = pf.Visual is { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null } v ? v.GetRawText() : null;
                p.Topic = pf.Topic;
                p.Difficulty = pf.Difficulty;
                p.MinWords = pf.MinWords;
                p.SuggestedMinutes = pf.SuggestedMinutes;
                p.Level = pf.Level;
                p.Guidance = pf.Guidance;
                p.UsefulPhrases = pf.UsefulPhrases;
                p.IsSeed = true;
            }
            await db.SaveChangesAsync(ct);
        }
    }

    // ---------------- Speaking ----------------
    private async Task SeedSpeakingAsync(CancellationToken ct)
    {
        foreach (var (file, text) in ReadFiles("speaking"))
        {
            foreach (var qf in Deserialize<List<SpeakingQuestionFile>>(text, file))
            {
                var q = await db.SpeakingQuestions.FirstOrDefaultAsync(x => x.Slug == qf.Slug, ct);
                if (q is null) { q = new SpeakingQuestion { Slug = qf.Slug }; db.SpeakingQuestions.Add(q); }
                q.Mode = qf.Mode;
                q.Part = qf.Part;
                q.Topic = qf.Topic;
                q.Text = qf.Text;
                q.CuePoints = qf.CuePoints;
                q.UsefulVocabulary = qf.UsefulVocabulary;
                q.SentenceStarters = qf.SentenceStarters;
                q.Difficulty = qf.Difficulty;
                q.IsSeed = true;
            }
            await db.SaveChangesAsync(ct);
        }
    }

    // ---------------- Tests ----------------
    private async Task SeedTestsAsync(CancellationToken ct)
    {
        foreach (var (file, text) in ReadFiles("tests"))
        {
            var tf = Deserialize<TestFile>(text, file);
            Validate(tf, file);
            var hash = Hash(text);

            var test = await db.Tests
                .Include(t => t.Sections).ThenInclude(s => s.Questions).ThenInclude(q => q.Options)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Slug == tf.Slug, ct);
            if (test is not null && test.ContentHash == hash) continue;

            if (test is null)
            {
                test = new Test { Slug = tf.Slug };
                db.Tests.Add(test);
            }
            test.Title = tf.Title;
            test.Description = tf.Description;
            test.Category = tf.Category;
            test.Difficulty = tf.Difficulty;
            test.DurationMinutes = tf.DurationMinutes;
            test.Topics = tf.Topics;
            test.Level = tf.Level;
            test.Format = tf.Format;
            test.ScoringConfigJson = tf.Scoring?.GetRawText() ?? "{}";
            test.IsSeed = true;
            test.IsPublished = true;
            test.ContentHash = hash;

            // Update in place (match by section order / question number) so existing attempts keep valid FKs.
            foreach (var sf in tf.Sections)
            {
                var section = test.Sections.FirstOrDefault(s => s.Order == sf.Order);
                if (section is null) { section = new TestSection { Order = sf.Order }; test.Sections.Add(section); }
                section.Skill = sf.Skill;
                section.Title = sf.Title;
                section.Instructions = sf.Instructions;
                section.Passage = sf.Passage;
                section.AudioUrl = sf.AudioUrl;
                section.Transcript = sf.Transcript;
                section.DurationMinutes = sf.DurationMinutes;

                var order = 0;
                foreach (var qf in sf.Questions)
                {
                    var q = section.Questions.FirstOrDefault(x => x.Number == qf.Number);
                    if (q is null) { q = new Question { Number = qf.Number }; section.Questions.Add(q); }
                    q.Order = ++order;
                    q.Type = qf.Type;
                    q.GroupInstruction = qf.GroupInstruction;
                    q.Prompt = qf.Prompt;
                    q.AcceptedAnswers = qf.Answers;
                    q.Explanation = qf.Explanation;
                    q.Points = qf.Points;
                    q.Tags = qf.Tags;
                    q.Evidence = qf.Evidence;
                    q.MetaJson = qf.Meta?.GetRawText() ?? "{}";

                    db.QuestionOptions.RemoveRange(q.Options.Where(o => qf.Options.All(n => n.Key != o.Key)));
                    var oi = 0;
                    foreach (var of in qf.Options)
                    {
                        var opt = q.Options.FirstOrDefault(o => o.Key == of.Key);
                        if (opt is null) { opt = new QuestionOption { Key = of.Key }; q.Options.Add(opt); }
                        opt.Text = of.Text;
                        opt.Order = ++oi;
                    }
                }
            }
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Imported test {Slug}", tf.Slug);
        }
    }

    private static void Validate(TestFile tf, string file)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(tf.Slug)) errors.Add("slug is required");
        var numbers = tf.Sections.SelectMany(s => s.Questions).Select(q => q.Number).ToList();
        if (numbers.Count != numbers.Distinct().Count()) errors.Add("question numbers must be unique within a test");
        foreach (var q in tf.Sections.SelectMany(s => s.Questions))
        {
            var autoScored = q.Type is not (QuestionType.WritingTask or QuestionType.SpeakingPrompt);
            if (autoScored && q.Answers.Count == 0) errors.Add($"Q{q.Number}: answers required");
            if (q.Type is QuestionType.MultipleChoice or QuestionType.MultipleSelect && q.Options.Count < 2)
                errors.Add($"Q{q.Number}: at least 2 options required");
            if (q.Options.Count > 0 && autoScored)
                foreach (var a in q.Answers.SelectMany(a => a.Split(',')))
                    if (q.Options.All(o => !string.Equals(o.Key, a.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                        q.Type is QuestionType.MultipleChoice or QuestionType.MultipleSelect or QuestionType.MatchingHeadings or QuestionType.MatchingInformation or QuestionType.Matching)
                        errors.Add($"Q{q.Number}: answer '{a}' is not an option key");
        }
        if (errors.Count > 0)
            throw new InvalidDataException($"Invalid test content {file}: {string.Join("; ", errors)}");
    }

    // ---------------- helpers ----------------
    private IEnumerable<(string File, string Text)> ReadFiles(string folder)
    {
        var dir = Path.Combine(Root, folder);
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            yield return (Path.GetRelativePath(Root, f), File.ReadAllText(f, Encoding.UTF8));
    }

    private static T Deserialize<T>(string text, string file)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidDataException($"Empty content file {file}");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON in content file {file}: {ex.Message}", ex);
        }
    }

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..32];
}
