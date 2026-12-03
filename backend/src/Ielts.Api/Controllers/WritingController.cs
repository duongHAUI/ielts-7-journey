using Ielts.Api.Infrastructure;
using Ielts.Application.Common;
using Ielts.Application.Writing;
using Ielts.Domain.Writing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ielts.Api.Controllers;

[ApiController, Authorize, Route("api/writing")]
public class WritingController(IWritingService writing) : ControllerBase
{
    [HttpGet("prompts")]
    public Task<IReadOnlyList<PromptDto>> Prompts([FromQuery] string? level, [FromQuery] WritingTaskType? taskType, CancellationToken ct) => writing.PromptsAsync(level, taskType, ct);

    [HttpGet("dashboard")] public Task<WritingDashboardDto> Dashboard(CancellationToken ct) => writing.DashboardAsync(ct);

    [HttpGet("history")]
    public Task<PagedResult<SubmissionListItemDto>> History([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        writing.HistoryAsync(new PageQuery(page, pageSize), ct);

    /// <summary>Create a draft (resumes an unfinished draft for the same prompt).</summary>
    [HttpPost("submissions")] public Task<SubmissionDto> Create(CreateSubmissionRequest req, CancellationToken ct) => writing.CreateAsync(req, ct);

    [HttpGet("submissions/{id:guid}")] public Task<SubmissionDto> Get(Guid id, CancellationToken ct) => writing.GetAsync(id, ct);

    /// <summary>Autosave (mode=autosave) or save a named version (mode=manual). Never overwrites past revisions.</summary>
    [HttpPut("submissions/{id:guid}/text")] public Task<SubmissionDto> Save(Guid id, SaveTextRequest req, CancellationToken ct) => writing.SaveAsync(id, req, ct);

    [HttpGet("submissions/{id:guid}/revisions/{revisionId:guid}")]
    public Task<RevisionDto> Revision(Guid id, Guid revisionId, CancellationToken ct) => writing.RevisionAsync(id, revisionId, ct);

    /// <summary>Submit the current text for AI evaluation (rate limited).</summary>
    [HttpPost("submissions/{id:guid}/evaluate"), EnableRateLimiting(RateLimitPolicies.Ai)]
    public Task<SubmissionDto> Evaluate(Guid id, CancellationToken ct) => writing.EvaluateAsync(id, ct);

    /// <summary>Learner rewrites one corrected sentence; applied to the draft as a new version.</summary>
    [HttpPost("submissions/{id:guid}/corrections/{correctionId:guid}/rewrite")]
    public Task<CorrectionDto> Rewrite(Guid id, Guid correctionId, RewriteRequest req, CancellationToken ct) => writing.RewriteAsync(id, correctionId, req, ct);

    [HttpGet("submissions/{id:guid}/tutor")] public Task<IReadOnlyList<TutorMessageDto>> Tutor(Guid id, CancellationToken ct) => writing.TutorHistoryAsync(id, ct);

    /// <summary>Ask the AI tutor about this essay (rate limited).</summary>
    [HttpPost("submissions/{id:guid}/tutor"), EnableRateLimiting(RateLimitPolicies.Ai)]
    public Task<TutorMessageDto> Ask(Guid id, TutorAskRequest req, CancellationToken ct) => writing.AskTutorAsync(id, req, ct);

    [HttpDelete("submissions/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await writing.DeleteAsync(id, ct); return NoContent(); }
}
