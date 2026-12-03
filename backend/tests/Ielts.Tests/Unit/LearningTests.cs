using Ielts.Application.Analytics;
using Ielts.Application.Learning;
using Ielts.Domain.Common;

namespace Ielts.Tests.Unit;

public class RoadmapEngineTests
{
    private static readonly List<StageHours> Stages =
        [new(1, "Foundation", 60), new(2, "Elementary", 80), new(3, "Pre-IELTS", 100), new(4, "Intermediate", 140), new(5, "Advanced", 140), new(6, "Final", 100)];

    private static RoadmapInput Input(EnglishLevel level, decimal target = 7m, int minutes = 60, int days = 5,
        Dictionary<Skill, decimal>? pct = null, string[]? self = null, DateOnly? exam = null) =>
        new(level, true, pct ?? new(), self ?? [], minutes, days, target, exam, new DateOnly(2026, 12, 1), Stages);

    [Theory]
    [InlineData(EnglishLevel.Beginner, 1)]
    [InlineData(EnglishLevel.Elementary, 2)]
    [InlineData(EnglishLevel.Intermediate, 4)]
    [InlineData(EnglishLevel.Unknown, 1)]
    public void Start_stage_follows_level(EnglishLevel level, int stage) =>
        Assert.Equal(stage, RoadmapEngine.Generate(Input(level)).StartStageOrder);

    [Fact]
    public void Lower_target_stops_earlier_and_estimates_weeks_from_time_budget()
    {
        var plan = RoadmapEngine.Generate(Input(EnglishLevel.Elementary, target: 6.0m, minutes: 60, days: 5));
        Assert.Equal(4, plan.TargetStageOrder);
        Assert.Equal(80 + 100 + 140, plan.EstimatedHours);
        Assert.Equal((int)Math.Ceiling(320 * 60 / 300.0), plan.EstimatedWeeks);
    }

    [Fact]
    public void Priority_skills_are_weakest_measured_then_self_reported_max_three()
    {
        var plan = RoadmapEngine.Generate(Input(EnglishLevel.Beginner,
            pct: new() { [Skill.Reading] = 40, [Skill.Grammar] = 20, [Skill.Vocabulary] = 90 }, self: ["writing", "speaking"]));
        Assert.Equal([Skill.Grammar, Skill.Reading, Skill.Writing], plan.PrioritySkills);
    }

    [Fact]
    public void Warns_when_exam_is_too_close()
    {
        var plan = RoadmapEngine.Generate(Input(EnglishLevel.Beginner, exam: new DateOnly(2027, 3, 1)));
        Assert.Contains(plan.Warnings, w => w.Contains("tuần đến ngày thi"));
    }

    [Fact]
    public void Override_start_stage_is_clamped()
    {
        Assert.Equal(6, RoadmapEngine.Generate(Input(EnglishLevel.Beginner) with { StartStageOverride = 99 }).StartStageOrder);
    }
}

public class RoadmapProgressionTests
{
    private static readonly Guid A1 = Guid.NewGuid(), A2 = Guid.NewGuid(), B1 = Guid.NewGuid(), C1 = Guid.NewGuid();

    // Stage 1: module 1 [A1, A2], module 2 [B1]; Stage 2: [C1]
    private static readonly List<StageNode> Stages =
    [
        new(1, [new LessonNode(A1, 1, 1), new LessonNode(A2, 1, 2), new LessonNode(B1, 2, 1)]),
        new(2, [new LessonNode(C1, 1, 1)]),
    ];

    [Fact]
    public void New_learner_first_lesson_of_each_module_is_open_rest_locked()
    {
        var (stages, lessons) = RoadmapProgression.Compute(Stages, new Dictionary<Guid, ProgressStatus>(), 1);
        Assert.Equal(StageState.Current, stages[1]);
        Assert.Equal(StageState.Locked, stages[2]);
        Assert.Equal(LessonState.Available, lessons[A1]);
        Assert.Equal(LessonState.Locked, lessons[A2]);
        Assert.Equal(LessonState.Available, lessons[B1]);
        Assert.Equal(LessonState.Locked, lessons[C1]);
    }

    [Fact]
    public void Attempted_lesson_unlocks_next_even_if_it_needs_review()
    {
        var (_, lessons) = RoadmapProgression.Compute(Stages, new Dictionary<Guid, ProgressStatus> { [A1] = ProgressStatus.NeedsReview }, 1);
        Assert.Equal(LessonState.NeedsReview, lessons[A1]);
        Assert.Equal(LessonState.Available, lessons[A2]);
    }

    [Fact]
    public void Stage_completes_at_80_percent_and_unlocks_next()
    {
        var progress = new Dictionary<Guid, ProgressStatus> { [A1] = ProgressStatus.Completed, [A2] = ProgressStatus.Completed, [B1] = ProgressStatus.Completed };
        var (stages, lessons) = RoadmapProgression.Compute(Stages, progress, 1);
        Assert.Equal(StageState.Completed, stages[1]);
        Assert.Equal(StageState.Current, stages[2]);
        Assert.Equal(LessonState.Available, lessons[C1]);
    }

    [Fact]
    public void Stages_before_start_are_skipped_but_open_for_review()
    {
        var (stages, lessons) = RoadmapProgression.Compute(Stages, new Dictionary<Guid, ProgressStatus>(), 2);
        Assert.Equal(StageState.Skipped, stages[1]);
        Assert.Equal(StageState.Current, stages[2]);
        Assert.Equal(LessonState.Available, lessons[A2]);
        Assert.Equal(LessonState.Available, lessons[C1]);
    }
}

public class DailyPlanBuilderTests
{
    private static PlanLessonCandidate Lesson(Skill skill, int order, int minutes = 10) =>
        new(Guid.NewGuid(), $"l{order}", $"Lesson {order}", skill, minutes, 1, 1, order, []);

    [Fact]
    public void Fits_daily_budget_and_prioritises_priority_skills()
    {
        var available = new List<PlanLessonCandidate>
        {
            Lesson(Skill.Grammar, 1), Lesson(Skill.Grammar, 2), Lesson(Skill.Reading, 3), Lesson(Skill.Listening, 4), Lesson(Skill.Grammar, 5),
        };
        var tasks = DailyPlanBuilder.Build(new PlanInput(30, [Skill.Listening], [], available, 0, false, false, false, 1));
        Assert.Equal("Lesson 4", tasks[0].Title);              // priority skill first
        Assert.True(tasks.Sum(t => t.Minutes) <= 30);
        Assert.True(tasks.Count(t => t.Skill == Skill.Grammar) <= 2); // variety rule
    }

    [Fact]
    public void Includes_one_review_and_vocabulary_when_available()
    {
        var review = new PlanReviewCandidate(Lesson(Skill.Grammar, 9), "review");
        var tasks = DailyPlanBuilder.Build(new PlanInput(45, [], [review, review], [Lesson(Skill.Reading, 1)], 12, true, false, false, 1));
        Assert.Equal("vocabulary-review", tasks[0].TargetType);
        Assert.Contains("12", tasks[0].Title);
        Assert.Single(tasks, t => t.Reason == "review");
    }

    [Fact]
    public void Adds_production_practice_from_pre_ielts_when_content_exists()
    {
        var tasks = DailyPlanBuilder.Build(new PlanInput(60, [Skill.Writing], [], [Lesson(Skill.Reading, 1)], 0, false, true, true, 3));
        Assert.Contains(tasks, t => t.TargetType == "writing");
        Assert.Contains(tasks, t => t.TargetType == "speaking");
    }
}

public class StreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 2); // Wednesday

    [Fact]
    public void Counts_consecutive_days_ending_today_or_yesterday()
    {
        var m = new Dictionary<DateOnly, int> { [Today.AddDays(-1)] = 20, [Today.AddDays(-2)] = 5, [Today.AddDays(-4)] = 30 };
        var s = StreakCalculator.Compute(m, Today, 7, 5);
        Assert.Equal(2, s.Current);  // today not studied yet -> still counts from yesterday
        Assert.Equal(2, s.Longest);
        Assert.Equal(7, s.Days.Count);
        Assert.Equal(2, s.StudiedThisWeek); // Mon (-2) and Tue (-1)
    }

    [Fact]
    public void Broken_streak_resets()
    {
        var m = new Dictionary<DateOnly, int> { [Today.AddDays(-2)] = 20, [Today.AddDays(-3)] = 20, [Today.AddDays(-4)] = 20 };
        var s = StreakCalculator.Compute(m, Today, 7, 5);
        Assert.Equal(0, s.Current);
        Assert.Equal(3, s.Longest);
    }
}

public class LessonQuizTests
{
    private const string Body = """
    {"title":"t","items":[
      {"id":"q1","type":"choice","prompt":"p","options":["is","are"],"answer":"is","explanation":"e1","tag":"grammar.to-be"},
      {"id":"q2","type":"text","prompt":"p","answer":["isn't","is not"],"explanation":"e2"}]}
    """;

    [Fact]
    public void Strip_removes_answers_and_explanations()
    {
        var stripped = LessonQuiz.StripAnswers(Body);
        Assert.DoesNotContain("answer", stripped);
        Assert.DoesNotContain("explanation", stripped);
        Assert.Contains("options", stripped);
    }

    [Fact]
    public void Grades_on_server_with_alternatives()
    {
        var items = LessonQuiz.Parse(Body);
        var r = LessonQuiz.Grade(items, new Dictionary<string, string?> { ["q1"] = "is", ["q2"] = "Is not" });
        Assert.All(r, x => Assert.True(x.Correct));
        Assert.Equal(100, LessonQuiz.Score(r));
        var r2 = LessonQuiz.Grade(items, new Dictionary<string, string?> { ["q1"] = "are" });
        Assert.Equal(0, LessonQuiz.Score(r2));
    }
}
