using System.ComponentModel.DataAnnotations;
using Ielts.Application.Analytics;
using Ielts.Application.Common;
using Ielts.Application.Learning;
using Ielts.Application.Tests;
using Ielts.Application.Users;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Tests;
using Ielts.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Application.Onboarding;

public class OnboardingProfileRequest
{
    public EnglishLevel SelfReportedLevel { get; set; } = EnglishLevel.Unknown;
    [Range(4.0, 9.0)] public decimal TargetBand { get; set; } = 7.0m;
    public DateOnly? ExamDate { get; set; }
    [Range(10, 300)] public int DailyMinutes { get; set; } = 45;
    [Range(1, 7)] public int StudyDaysPerWeek { get; set; } = 5;
    [MaxLength(10)] public List<string> Weaknesses { get; set; } = [];
    [StringLength(200)] public string? Purpose { get; set; }
    [StringLength(64)] public string? TimeZone { get; set; }
}

public record OnboardingStateDto(string Step, bool Completed, Guid PlacementTestId, Guid? PlacementAttemptId, bool PlacementSubmitted);

public record SkillAnalysisDto(Skill Skill, string Status, decimal? Percent, string Label, string Comment);

public record PlacementAnalysisDto(
    bool PlacementCompleted,
    EnglishLevel Level,
    string LevelLabel,
    string CefrApprox,
    string Summary,
    IReadOnlyList<SkillAnalysisDto> Skills,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> KnowledgeGaps,
    IReadOnlyList<Skill> PrioritySkills,
    int EstimatedHours,
    int EstimatedWeeks,
    int StartStageOrder,
    string StartStageTitle,
    IReadOnlyList<string> Notes);

public interface IOnboardingService
{
    Task<OnboardingStateDto> GetStateAsync(CancellationToken ct);
    Task<OnboardingStateDto> SaveProfileAsync(OnboardingProfileRequest req, CancellationToken ct);
    Task<AttemptDto> StartPlacementAsync(CancellationToken ct);
    Task<OnboardingStateDto> SkipPlacementAsync(CancellationToken ct);
    Task<PlacementAnalysisDto> GetAnalysisAsync(CancellationToken ct);
}

public class OnboardingService(
    IAppDbContext db,
    ICurrentUser me,
    ITestService tests,
    IProfileService profiles,
    IUserClock userClock) : IOnboardingService
{
    public const string PlacementSlug = "placement-test";

    public async Task<OnboardingStateDto> GetStateAsync(CancellationToken ct)
    {
        var profile = await ProfileAsync(ct);
        var testId = await PlacementTestIdAsync(ct);
        var attempt = await db.TestAttempts.AsNoTracking()
            .Where(a => a.UserId == me.Id && a.TestId == testId && a.Status != AttemptStatus.Abandoned)
            .OrderByDescending(a => a.StartedAt)
            .Select(a => new { a.Id, a.Status })
            .FirstOrDefaultAsync(ct);
        return new OnboardingStateDto(profile.OnboardingStep, profile.OnboardingCompletedAt is not null, testId,
            attempt?.Id, attempt?.Status == AttemptStatus.Submitted);
    }

    public async Task<OnboardingStateDto> SaveProfileAsync(OnboardingProfileRequest r, CancellationToken ct)
    {
        await profiles.UpdateAsync(new UpdateProfileRequest
        {
            SelfReportedLevel = r.SelfReportedLevel,
            TargetBand = r.TargetBand,
            ExamDate = r.ExamDate,
            ClearExamDate = r.ExamDate is null,
            DailyMinutes = r.DailyMinutes,
            StudyDaysPerWeek = r.StudyDaysPerWeek,
            SelfReportedWeaknesses = r.Weaknesses,
            Purpose = r.Purpose ?? "",
        }, ct);
        if (!string.IsNullOrWhiteSpace(r.TimeZone) && TimeZoneInfo.TryFindSystemTimeZoneById(r.TimeZone, out _))
            await profiles.UpdatePreferencesAsync(new UpdatePreferencesRequest { TimeZone = r.TimeZone }, ct);

        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == me.Id, ct);
        if (profile.OnboardingCompletedAt is null && profile.OnboardingStep == "profile")
        {
            profile.OnboardingStep = "placement";
            await db.SaveChangesAsync(ct);
        }
        return await GetStateAsync(ct);
    }

    public async Task<AttemptDto> StartPlacementAsync(CancellationToken ct) =>
        await tests.StartOrResumeAsync(await PlacementTestIdAsync(ct), ct);

    public async Task<OnboardingStateDto> SkipPlacementAsync(CancellationToken ct)
    {
        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == me.Id, ct);
        if (profile.OnboardingCompletedAt is null) profile.OnboardingStep = "result";
        await db.SaveChangesAsync(ct);
        return await GetStateAsync(ct);
    }

    public async Task<PlacementAnalysisDto> GetAnalysisAsync(CancellationToken ct)
    {
        var profile = await ProfileAsync(ct);
        var placementDone = profile.AssessedLevel is not null;
        var level = profile.AssessedLevel ?? profile.SelfReportedLevel;

        var assessments = await db.SkillAssessments.AsNoTracking()
            .Where(a => a.UserId == me.Id && a.Source == AssessmentSource.Placement)
            .GroupBy(a => a.Skill)
            .Select(g => g.OrderByDescending(a => a.AssessedAt).First())
            .ToListAsync(ct);
        var percents = assessments.Where(a => a.Percent is not null).ToDictionary(a => a.Skill, a => a.Percent!.Value);

        // Writing answered in placement but not evaluated yet (needs AI provider / later evaluation).
        var testId = await PlacementTestIdAsync(ct);
        var writingSubmitted = await db.TestAnswers.AsNoTracking().AnyAsync(a =>
            a.Attempt!.UserId == me.Id && a.Attempt.TestId == testId && a.Attempt.Status == AttemptStatus.Submitted &&
            a.Question!.Type == QuestionType.WritingTask && a.Value != null && a.Value != "", ct);

        var skills = new List<SkillAnalysisDto>();
        foreach (var s in new[] { Skill.Vocabulary, Skill.Grammar, Skill.Reading, Skill.Listening })
        {
            if (percents.TryGetValue(s, out var p))
                skills.Add(new SkillAnalysisDto(s, "assessed", p, SkillLabel(p), SkillComment(s, p)));
            else
                skills.Add(new SkillAnalysisDto(s, "not-assessed", null, "Chưa đánh giá", "Bạn chưa làm phần này."));
        }
        skills.Add(writingSubmitted
            ? new SkillAnalysisDto(Skill.Writing, "pending", null, "Đã nộp – chưa chấm", "Bài viết đã được lưu. Kết quả Writing sẽ có khi bạn dùng AI Writing Coach.")
            : new SkillAnalysisDto(Skill.Writing, "not-assessed", null, "Chưa đánh giá đầy đủ", "Chưa có dữ liệu Writing. Hệ thống sẽ đánh giá khi bạn nộp bài viết đầu tiên."));
        skills.Add(new SkillAnalysisDto(Skill.Speaking, "not-assessed", null, "Chưa đánh giá đầy đủ", "Chưa có dữ liệu Speaking. Hãy thử AI Speaking Partner để hệ thống đánh giá."));

        var strengths = skills.Where(s => s.Percent >= 70).Select(s => $"{RoadmapEngine.SkillVi(s.Skill)} ({s.Percent:0}%)").ToList();
        var weakSkills = skills.Where(s => s.Percent < 50).ToList();
        var weak = weakSkills.Select(s => $"{RoadmapEngine.SkillVi(s.Skill)} ({s.Percent:0}%)").ToList();

        var gaps = await db.UserWeaknesses.AsNoTracking()
            .Where(w => w.UserId == me.Id && w.Status != WeaknessStatus.Resolved)
            .OrderByDescending(w => w.ErrorCount).Take(6)
            .Select(w => w.Label).ToListAsync(ct);

        var stages = await db.LearningStages.AsNoTracking().OrderBy(s => s.Order)
            .Select(s => new StageHours(s.Order, s.Title, s.EstimatedHours)).ToListAsync(ct);
        var plan = RoadmapEngine.Generate(new RoadmapInput(level, placementDone, percents, profile.SelfReportedWeaknesses,
            profile.DailyMinutes, profile.StudyDaysPerWeek, profile.TargetBand, profile.ExamDate,
            await userClock.TodayAsync(me.Id, ct), stages));

        var notes = new List<string>
        {
            "Đây là đánh giá trình độ tổng quan dựa trên một bài kiểm tra ngắn, không phải điểm IELTS chính thức.",
        };
        if (!placementDone) notes.Add("Bạn đã bỏ qua bài kiểm tra đầu vào – kết quả dựa trên trình độ bạn tự chọn.");
        notes.Add("Writing và Speaking cần bài làm thực tế để đánh giá. Band ước tính sẽ xuất hiện khi bạn luyện các kỹ năng này hoặc làm bài thi thử.");
        notes.AddRange(plan.Warnings.Where(w => !w.Contains("chưa làm bài kiểm tra")));

        var summary = placementDone
            ? $"Trình độ hiện tại của bạn tương đương {LevelVi(level)} ({Cefr(level)}). " +
              (weakSkills.Count > 0 ? $"Cần tập trung vào {string.Join(", ", weakSkills.Select(w => RoadmapEngine.SkillVi(w.Skill)))}. " : "") +
              $"Lộ trình bắt đầu từ giai đoạn {plan.StartStageOrder}."
            : $"Bạn tự đánh giá trình độ {LevelVi(level)}. Lộ trình bắt đầu từ giai đoạn {plan.StartStageOrder}; hãy làm bài kiểm tra để lộ trình chính xác hơn.";

        return new PlacementAnalysisDto(placementDone, level, LevelVi(level), Cefr(level), summary, skills, strengths, weak, gaps,
            plan.PrioritySkills, plan.EstimatedHours, plan.EstimatedWeeks, plan.StartStageOrder,
            stages.FirstOrDefault(s => s.Order == plan.StartStageOrder)?.Title ?? "", notes);
    }

    private async Task<UserProfile> ProfileAsync(CancellationToken ct)
    {
        await profiles.EnsureCreatedAsync(me.Id, ct);
        return await db.UserProfiles.AsNoTracking().FirstAsync(p => p.UserId == me.Id, ct);
    }

    private async Task<Guid> PlacementTestIdAsync(CancellationToken ct) =>
        await db.Tests.Where(t => t.Slug == PlacementSlug).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Chưa có bài kiểm tra đầu vào. Hãy chạy seed dữ liệu (xem README).");

    public static string LevelVi(EnglishLevel l) => l switch
    {
        EnglishLevel.Beginner => "Mới bắt đầu",
        EnglishLevel.Elementary => "Sơ cấp",
        EnglishLevel.PreIntermediate => "Tiền trung cấp",
        EnglishLevel.Intermediate => "Trung cấp",
        EnglishLevel.UpperIntermediate => "Trên trung cấp",
        EnglishLevel.Advanced => "Nâng cao",
        _ => "Chưa xác định",
    };

    public static string Cefr(EnglishLevel l) => l switch
    {
        EnglishLevel.Beginner => "Dưới A1",
        EnglishLevel.Elementary => "A1",
        EnglishLevel.PreIntermediate => "A2",
        EnglishLevel.Intermediate => "B1",
        EnglishLevel.UpperIntermediate => "B2",
        EnglishLevel.Advanced => "C1",
        _ => "—",
    };

    private static string SkillLabel(decimal p) => p switch
    {
        >= 80 => "Tốt",
        >= 60 => "Khá",
        >= 40 => "Trung bình",
        _ => "Cần cải thiện",
    };

    private static string SkillComment(Skill s, decimal p) => (s, p) switch
    {
        (_, >= 80) => "Nền tảng tốt, có thể học nhanh hơn ở phần này.",
        (Skill.Vocabulary, < 50) => "Vốn từ còn hạn chế – nên học từ vựng thông dụng mỗi ngày.",
        (Skill.Grammar, < 50) => "Cần củng cố các cấu trúc ngữ pháp cơ bản.",
        (Skill.Listening, < 50) => "Cần luyện nghe các đoạn hội thoại ngắn, chậm.",
        (Skill.Reading, < 50) => "Cần luyện đọc hiểu đoạn văn ngắn và tìm ý chính.",
        _ => "Ở mức khá, tiếp tục luyện tập đều đặn.",
    };
}

/// <summary>When the placement test is submitted: store skill percentages, assessed level and move onboarding on.</summary>
public class PlacementSubmittedHandler(IAppDbContext db, TimeProvider clock) : ITestSubmittedHandler
{
    public async Task HandleAsync(TestAttempt attempt, Test test, ScoreOutcome outcome, CancellationToken ct)
    {
        if (test.Category != TestCategory.Placement) return;
        var cfg = ScoringConfig.Parse(test.ScoringConfigJson);
        var now = clock.GetUtcNow().UtcDateTime;

        foreach (var s in outcome.Skills)
            db.SkillAssessments.Add(new SkillAssessment
            {
                UserId = attempt.UserId, Skill = s.Skill, Percent = s.Percent, Band = null,
                Source = AssessmentSource.Placement, SourceId = attempt.Id, AssessedAt = now,
            });

        var profile = await db.UserProfiles.FirstAsync(p => p.UserId == attempt.UserId, ct);
        profile.AssessedLevel = TestScorer.PlacementLevel(outcome.LevelAccuracy, cfg.LevelThreshold);
        if (profile.OnboardingCompletedAt is null) profile.OnboardingStep = "result";
        await db.SaveChangesAsync(ct);
    }
}
