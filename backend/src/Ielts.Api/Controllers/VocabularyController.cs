using Ielts.Application.Common;
using Ielts.Application.Vocabulary;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ielts.Api.Controllers;

[ApiController, Authorize, Route("api/vocabulary")]
public class VocabularyController(IVocabularyService vocab) : ControllerBase
{
    [HttpGet("summary")] public Task<VocabSummaryDto> Summary(CancellationToken ct) => vocab.SummaryAsync(ct);
    [HttpGet("facets")] public Task<VocabFacetsDto> Facets(CancellationToken ct) => vocab.FacetsAsync(ct);
    [HttpGet("stats")] public Task<VocabStatsDto> Stats(CancellationToken ct) => vocab.StatsAsync(ct);

    /// <summary>Search / filter words. status: new | learning | reviewing | mastered | due | favorite | personal.</summary>
    [HttpGet("words")] public Task<PagedResult<WordDto>> Words([FromQuery] WordQuery q, CancellationToken ct) => vocab.WordsAsync(q, ct);
    [HttpGet("words/{id:guid}")] public Task<WordDto> Get(Guid id, CancellationToken ct) => vocab.GetAsync(id, ct);

    /// <summary>Look up a word (with simple inflection handling) — used by the Reading workspace.</summary>
    [HttpGet("lookup")]
    public async Task<ActionResult<WordDto>> Lookup([FromQuery] string q, CancellationToken ct) =>
        await vocab.LookupAsync(q, ct) is { } w ? w : NoContent();

    /// <summary>Add a personal word to the learner's notebook.</summary>
    [HttpPost("words")] public Task<WordDto> Add(PersonalWordRequest req, CancellationToken ct) => vocab.AddPersonalAsync(req, ct);
    [HttpDelete("words/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await vocab.DeletePersonalAsync(id, ct); return NoContent(); }

    [HttpPost("words/{id:guid}/learn")] public Task<WordDto> Learn(Guid id, CancellationToken ct) => vocab.LearnAsync(id, ct);

    public record FavoriteRequest(bool Favorite);
    [HttpPut("words/{id:guid}/favorite")] public Task<WordDto> Favorite(Guid id, FavoriteRequest req, CancellationToken ct) => vocab.SetFavoriteAsync(id, req.Favorite, ct);

    /// <summary>Due cards first, then new cards up to the daily goal.</summary>
    [HttpGet("review/queue")]
    public Task<IReadOnlyList<ReviewCardDto>> Queue([FromQuery] string? topic, [FromQuery] string? category, [FromQuery] int limit = 20, CancellationToken ct = default) =>
        vocab.ReviewQueueAsync(topic, category, limit, ct);

    /// <summary>Rate a card: Again | Hard | Good | Easy. Returns the rescheduled card.</summary>
    [HttpPost("review")] public Task<ReviewCardDto> Review(ReviewRequest req, CancellationToken ct) => vocab.ReviewAsync(req, ct);

    [HttpPost("quiz")] public Task<QuizStartDto> StartQuiz(QuizRequest req, CancellationToken ct) => vocab.StartQuizAsync(req, ct);
    [HttpPost("quiz/{id:guid}/submit")] public Task<QuizResultDto> SubmitQuiz(Guid id, QuizSubmitRequest req, CancellationToken ct) => vocab.SubmitQuizAsync(id, req, ct);
}
