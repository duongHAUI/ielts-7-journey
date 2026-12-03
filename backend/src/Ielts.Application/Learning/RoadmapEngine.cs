using Ielts.Domain.Common;

namespace Ielts.Application.Learning;

public record StageHours(int Order, string Title, int Hours);

public record RoadmapInput(
    EnglishLevel Level,
    bool PlacementCompleted,
    IReadOnlyDictionary<Skill, decimal> SkillPercents,
    IReadOnlyCollection<string> SelfReportedWeaknesses,
    int DailyMinutes,
    int StudyDaysPerWeek,
    decimal TargetBand,
    DateOnly? ExamDate,
    DateOnly Today,
    IReadOnlyList<StageHours> Stages,
    int? StartStageOverride = null);

public record RoadmapPlan(
    int StartStageOrder,
    int TargetStageOrder,
    IReadOnlyList<Skill> PrioritySkills,
    int EstimatedHours,
    int EstimatedWeeks,
    string Rationale,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Deterministic, explainable roadmap generation. AI is not used for the plan itself so that
/// unlocking and pacing stay predictable and testable; AI only adds explanations elsewhere.
/// </summary>
public static class RoadmapEngine
{
    public static int StartStageFor(EnglishLevel level) => level switch
    {
        EnglishLevel.Beginner or EnglishLevel.Unknown => 1,
        EnglishLevel.Elementary => 2,
        EnglishLevel.PreIntermediate => 3,
        EnglishLevel.Intermediate => 4,
        EnglishLevel.UpperIntermediate => 5,
        EnglishLevel.Advanced => 6,
        _ => 1,
    };

    /// <summary>The last stage needed for a target band (stages are orientation, not guarantees).</summary>
    public static int TargetStageFor(decimal targetBand) => targetBand switch
    {
        <= 5.0m => 3,
        <= 6.0m => 4,
        <= 6.5m => 5,
        _ => 6,
    };

    public static RoadmapPlan Generate(RoadmapInput input)
    {
        var maxOrder = input.Stages.Count == 0 ? 1 : input.Stages.Max(s => s.Order);
        var start = Math.Clamp(input.StartStageOverride ?? StartStageFor(input.Level), 1, maxOrder);
        var target = Math.Clamp(Math.Max(TargetStageFor(input.TargetBand), start), 1, maxOrder);

        var hours = input.Stages.Where(s => s.Order >= start && s.Order <= target).Sum(s => s.Hours);
        var minutesPerWeek = Math.Max(10, input.DailyMinutes) * Math.Clamp(input.StudyDaysPerWeek, 1, 7);
        var weeks = (int)Math.Ceiling(hours * 60.0 / minutesPerWeek);

        var priority = PrioritySkills(input);
        var warnings = new List<string>();

        if (input.ExamDate is { } exam)
        {
            var weeksToExam = Math.Max(0, (exam.DayNumber - input.Today.DayNumber) / 7);
            if (weeksToExam < weeks)
            {
                var neededMinutes = weeksToExam == 0 ? 0 : (int)Math.Ceiling(hours * 60.0 / weeksToExam / Math.Clamp(input.StudyDaysPerWeek, 1, 7));
                warnings.Add(weeksToExam == 0
                    ? "Ngày thi quá gần so với lộ trình đầy đủ. Hệ thống sẽ ưu tiên chiến lược làm bài và luyện đề."
                    : $"Với {input.DailyMinutes} phút/ngày, lộ trình cần khoảng {weeks} tuần nhưng chỉ còn {weeksToExam} tuần đến ngày thi. " +
                      $"Bạn cần khoảng {neededMinutes} phút/ngày hoặc cân nhắc dời ngày thi.");
            }
        }
        if (!input.PlacementCompleted)
            warnings.Add("Bạn chưa làm bài kiểm tra đầu vào, lộ trình dựa trên trình độ bạn tự đánh giá. Có thể làm bài kiểm tra bất cứ lúc nào để điều chỉnh.");

        var startTitle = input.Stages.FirstOrDefault(s => s.Order == start)?.Title ?? $"Giai đoạn {start}";
        var targetTitle = input.Stages.FirstOrDefault(s => s.Order == target)?.Title ?? $"Giai đoạn {target}";
        var rationale =
            $"Bắt đầu từ giai đoạn {start} – {startTitle}" +
            (input.PlacementCompleted ? " dựa trên kết quả bài kiểm tra đầu vào" : " dựa trên trình độ bạn tự đánh giá") +
            $". Mục tiêu band {input.TargetBand:0.0} cần đi đến giai đoạn {target} – {targetTitle} (khoảng {hours} giờ học). " +
            (priority.Count > 0 ? $"Ưu tiên: {string.Join(", ", priority.Select(SkillVi))}. " : "") +
            "Lộ trình sẽ tự điều chỉnh theo kết quả bài tập, bài viết, bài nói và bài thi thử của bạn.";

        return new RoadmapPlan(start, target, priority, hours, weeks, rationale, warnings);
    }

    /// <summary>Lowest measured skills (below 60%) plus self-reported weak skills; at most three.</summary>
    public static IReadOnlyList<Skill> PrioritySkills(RoadmapInput input)
    {
        var result = new List<Skill>();
        foreach (var (skill, pct) in input.SkillPercents.Where(kv => kv.Value < 60).OrderBy(kv => kv.Value))
            if (!result.Contains(skill)) result.Add(skill);

        foreach (var w in input.SelfReportedWeaknesses)
            if (Enum.TryParse<Skill>(w, ignoreCase: true, out var s) && !result.Contains(s))
                result.Add(s);

        return result.Take(3).ToList();
    }

    public static string SkillVi(Skill s) => s switch
    {
        Skill.Vocabulary => "Từ vựng",
        Skill.Grammar => "Ngữ pháp",
        Skill.Listening => "Listening",
        Skill.Reading => "Reading",
        Skill.Writing => "Writing",
        Skill.Speaking => "Speaking",
        Skill.Pronunciation => "Phát âm",
        _ => "Chiến lược",
    };
}

public enum StageState { Skipped, Completed, Current, Locked }

public enum LessonState { Locked, Available, InProgress, Completed, NeedsReview }

public record LessonNode(Guid Id, int ModuleOrder, int Order);

public record StageNode(int Order, IReadOnlyList<LessonNode> Lessons);

/// <summary>Pure unlock logic for the roadmap (unit-tested).</summary>
public static class RoadmapProgression
{
    /// <summary>Share of lessons that must be completed for a stage to count as completed.</summary>
    public const decimal StageCompletionRatio = 0.8m;

    public static (Dictionary<int, StageState> Stages, Dictionary<Guid, LessonState> Lessons) Compute(
        IReadOnlyList<StageNode> stages,
        IReadOnlyDictionary<Guid, Domain.Common.ProgressStatus> progress,
        int startStageOrder)
    {
        var stageStates = new Dictionary<int, StageState>();
        var lessonStates = new Dictionary<Guid, LessonState>();
        var currentAssigned = false;

        foreach (var stage in stages.OrderBy(s => s.Order))
        {
            var total = stage.Lessons.Count;
            var done = stage.Lessons.Count(l => progress.GetValueOrDefault(l.Id) == Domain.Common.ProgressStatus.Completed);
            var completed = total > 0 && done >= Math.Ceiling(total * StageCompletionRatio);

            StageState state;
            if (completed) state = StageState.Completed;
            else if (stage.Order < startStageOrder) state = StageState.Skipped;
            else if (!currentAssigned) { state = StageState.Current; currentAssigned = true; }
            else state = StageState.Locked;
            stageStates[stage.Order] = state;

            foreach (var module in stage.Lessons.GroupBy(l => l.ModuleOrder))
            {
                var previousAttempted = true;
                foreach (var lesson in module.OrderBy(l => l.Order))
                {
                    var p = progress.GetValueOrDefault(lesson.Id, Domain.Common.ProgressStatus.NotStarted);
                    lessonStates[lesson.Id] = p switch
                    {
                        Domain.Common.ProgressStatus.Completed => LessonState.Completed,
                        Domain.Common.ProgressStatus.NeedsReview => LessonState.NeedsReview,
                        Domain.Common.ProgressStatus.InProgress when state != StageState.Locked => LessonState.InProgress,
                        _ => state switch
                        {
                            StageState.Locked => LessonState.Locked,
                            StageState.Current => previousAttempted ? LessonState.Available : LessonState.Locked,
                            _ => LessonState.Available, // skipped/completed stages stay open for review
                        },
                    };
                    // A lesson attempted (passed or not) unlocks the next one; failed ones return as review tasks.
                    previousAttempted = p is Domain.Common.ProgressStatus.Completed or Domain.Common.ProgressStatus.NeedsReview;
                }
            }
        }
        return (stageStates, lessonStates);
    }
}
