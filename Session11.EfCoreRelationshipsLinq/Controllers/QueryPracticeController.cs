using Microsoft.AspNetCore.Mvc;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Services;

namespace TaskMaster.Api.Controllers;

/// <summary>
/// Teaching endpoints: one per exercise query. Call each, then read the SQL EF Core logged in the console.
/// (A production API would not ship these.)
/// </summary>
[ApiController]
[Route("api/query-practice")]
public class QueryPracticeController : ControllerBase
{
    private readonly ITaskQueryService _queries;

    public QueryPracticeController(ITaskQueryService queries)
    {
        _queries = queries;
    }

    // ----- Exercise 2 (slide 24) -----
    [HttpGet("pending")]
    public async Task<ActionResult<List<TaskResponse>>> Pending(CancellationToken ct) =>
        await _queries.GetPendingAsync(ct);

    [HttpGet("high-priority")]
    public async Task<ActionResult<List<TaskResponse>>> HighPriority(CancellationToken ct) =>
        await _queries.GetHighPriorityAsync(ct);

    [HttpGet("pending-high-priority")]
    public async Task<ActionResult<List<TaskResponse>>> PendingHighPriority(CancellationToken ct) =>
        await _queries.GetPendingHighPriorityAsync(ct);

    [HttpGet("sorted-by-due-date")]
    public async Task<ActionResult<List<TaskResponse>>> SortedByDueDate(CancellationToken ct) =>
        await _queries.GetSortedByDueDateAsync(ct);

    [HttpGet("brief")]
    public async Task<ActionResult<List<TaskBriefDto>>> Brief(CancellationToken ct) =>
        await _queries.GetBriefAsync(ct);

    [HttpGet("first-page")]
    public async Task<ActionResult<List<TaskBriefDto>>> FirstPage(CancellationToken ct) =>
        await _queries.GetFirstPageAsync(ct);

    [HttpGet("combined")]
    public async Task<ActionResult<List<TaskBriefDto>>> Combined([FromQuery] int pageNumber = 1, CancellationToken ct = default) =>
        await _queries.GetCombinedAsync(pageNumber, ct);

    // ----- Exercise sheet: Include (A) vs projection (B) vs paged projection -----
    [HttpGet("eager-loaded")]
    public async Task<ActionResult<List<TaskSummaryDto>>> EagerLoaded(CancellationToken ct) =>
        await _queries.GetEagerLoadedSummariesAsync(ct);

    [HttpGet("summaries")]
    public async Task<ActionResult<List<TaskSummaryDto>>> Summaries(CancellationToken ct) =>
        await _queries.GetSummariesAsync(ct);

    [HttpGet("paged-summaries")]
    public async Task<ActionResult<PagedResult<TaskSummaryDto>>> PagedSummaries(
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default) =>
        await _queries.GetPagedSummariesAsync(pageNumber, pageSize, ct);

    // ----- Slide 19: ?naive=true runs the N+1 version, ?naive=false the single-query version -----
    [HttpGet("user-task-counts")]
    public async Task<ActionResult<List<UserTaskCountDto>>> UserTaskCounts(
        [FromQuery] bool naive = false, CancellationToken ct = default) =>
        await _queries.GetUserTaskCountsAsync(naive, ct);
}
