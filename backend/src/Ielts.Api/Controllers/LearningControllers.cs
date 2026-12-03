using Ielts.Application.Analytics;
using Ielts.Application.Learning;
using Ielts.Application.Onboarding;
using Ielts.Application.Tests;
using Ielts.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ielts.Api.Controllers;

[ApiController, Authorize, Route("api/onboarding")]
public class OnboardingController(IOnboardingService onboarding) : ControllerBase
{
    [HttpGet]
    public Task<OnboardingStateDto> State(CancellationToken ct) => onboarding.GetStateAsync(ct);

    /// <summary>Step 1: learner information.</summary>
    [HttpPut("profile")]
    public Task<OnboardingStateDto> Profile(OnboardingProfileRequest req, CancellationToken ct) => onboarding.SaveProfileAsync(req, ct);

    /// <summary>Step 2: start (or resume) the placement test. Answer it via /api/tests/attempts/{id}.</summary>
    [HttpPost("placement/start")]
    public Task<AttemptDto> StartPlacement(CancellationToken ct) => onboarding.StartPlacementAsync(ct);

    [HttpPost("placement/skip")]
    public Task<OnboardingStateDto> SkipPlacement(CancellationToken ct) => onboarding.SkipPlacementAsync(ct);

    /// <summary>Step 3: analysis of the placement result.</summary>
    [HttpGet("analysis")]
    public Task<PlacementAnalysisDto> Analysis(CancellationToken ct) => onboarding.GetAnalysisAsync(ct);
}

[ApiController, Authorize, Route("api/roadmap")]
public class RoadmapController(IRoadmapService roadmaps) : ControllerBase
{
    [HttpGet]
    public Task<RoadmapDto> Get(CancellationToken ct) => roadmaps.GetAsync(ct);

    [HttpGet("stages")]
    public async Task<IReadOnlyList<RoadmapStageDto>> Stages(CancellationToken ct) => (await roadmaps.GetAsync(ct)).Stages;

    /// <summary>Generate (or regenerate) the personalised roadmap. Keeps previous versions as history.</summary>
    [HttpPost("generate")]
    public Task<RoadmapInfoDto> Generate(GenerateRoadmapRequest req, CancellationToken ct) => roadmaps.GenerateAsync(req, ct);

    /// <summary>Step 4: confirm the roadmap and finish onboarding.</summary>
    [HttpPost("confirm")]
    public Task<RoadmapInfoDto> Confirm(CancellationToken ct) => roadmaps.ConfirmAsync(ct);
}

[ApiController, Authorize, Route("api/lessons")]
public class LessonsController(ILessonService lessons) : ControllerBase
{
    /// <summary>Lesson by id or slug. Quiz answers are never included.</summary>
    [HttpGet("{idOrSlug}")]
    public Task<LessonDetailDto> Get(string idOrSlug, CancellationToken ct) => lessons.GetAsync(idOrSlug, ct);

    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        await lessons.StartAsync(id, ct);
        return NoContent();
    }
}

[ApiController, Authorize, Route("api/progress")]
public class ProgressController(ILessonService lessons, IDashboardService dashboard, Ielts.Application.Common.ICurrentUser me) : ControllerBase
{
    /// <summary>Submit a lesson: quiz answers are graded on the server.</summary>
    [HttpPost("complete-lesson")]
    public Task<CompleteLessonResultDto> CompleteLesson(CompleteLessonRequest req, CancellationToken ct) => lessons.CompleteAsync(req, ct);

    [HttpGet("streak")]
    public Task<StreakDto> Streak([FromQuery] int days = 28, CancellationToken ct = default) =>
        dashboard.StreakAsync(me.Id, Math.Clamp(days, 7, 120), ct);
}

[ApiController, Authorize, Route("api/plan")]
public class PlanController(IDailyPlanService plans) : ControllerBase
{
    [HttpGet("today")]
    public Task<DailyPlanDto> Today(CancellationToken ct) => plans.GetTodayAsync(ct);

    [HttpPost("today/regenerate")]
    public Task<DailyPlanDto> Regenerate(CancellationToken ct) => plans.RegenerateTodayAsync(ct);

    public record UpdateTaskRequest(ProgressStatus Status);

    [HttpPatch("tasks/{taskId:guid}")]
    public Task<DailyPlanDto> UpdateTask(Guid taskId, UpdateTaskRequest req, CancellationToken ct) => plans.UpdateTaskStatusAsync(taskId, req.Status, ct);
}

[ApiController, Authorize, Route("api/dashboard")]
public class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}
