using Ielts.Application.Common;
using Ielts.Application.Tests;
using Ielts.Domain.Tests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ielts.Api.Controllers;

[ApiController, Authorize, Route("api/tests")]
public class TestsController(ITestService tests) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TestSummaryDto>> List([FromQuery] TestCategory? category, [FromQuery] string? level, CancellationToken ct) => tests.ListAsync(category, ct, level);

    /// <summary>Test content without answers.</summary>
    [HttpGet("{id:guid}")]
    public Task<TestDetailDto> Get(Guid id, CancellationToken ct) => tests.GetAsync(id, ct);

    /// <summary>Start a new attempt, or resume the one in progress.</summary>
    [HttpPost("{id:guid}/attempts")]
    public Task<AttemptDto> Start(Guid id, [FromQuery] AttemptMode mode = AttemptMode.Exam, CancellationToken ct = default) => tests.StartOrResumeAsync(id, ct, mode);

    [HttpGet("attempts/{attemptId:guid}")]
    public Task<AttemptDto> Attempt(Guid attemptId, CancellationToken ct) => tests.GetAttemptAsync(attemptId, ct);

    /// <summary>Autosave answers / flags (batched).</summary>
    [HttpPut("attempts/{attemptId:guid}/answers")]
    public Task<AttemptDto> Save(Guid attemptId, SaveAnswersRequest req, CancellationToken ct) => tests.SaveAnswersAsync(attemptId, req, ct);

    [HttpPost("attempts/{attemptId:guid}/submit")]
    public Task<TestResultDto> Submit(Guid attemptId, CancellationToken ct) => tests.SubmitAsync(attemptId, ct);

    [HttpPost("attempts/{attemptId:guid}/abandon")]
    public async Task<IActionResult> Abandon(Guid attemptId, CancellationToken ct)
    {
        await tests.AbandonAsync(attemptId, ct);
        return NoContent();
    }

    [HttpGet("attempts/{attemptId:guid}/result")]
    public Task<TestResultDto> Result(Guid attemptId, CancellationToken ct) => tests.GetResultAsync(attemptId, ct);

    /// <summary>Listening / Reading practice dashboard.</summary>
    [HttpGet("practice/{skill}/summary")]
    public Task<PracticeSummaryDto> Practice(Ielts.Domain.Common.Skill skill, [FromServices] IPracticeService practice, CancellationToken ct) => practice.SummaryAsync(skill, ct);

    [HttpGet("attempts")]
    public Task<PagedResult<AttemptHistoryItemDto>> History([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        tests.HistoryAsync(new PageQuery(page, pageSize), ct);
}
