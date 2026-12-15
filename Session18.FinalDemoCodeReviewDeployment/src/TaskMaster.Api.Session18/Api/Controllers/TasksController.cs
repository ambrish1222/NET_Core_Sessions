using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Documentation;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Controllers;

/// <summary>
/// Create, read, update and delete tasks.
///
/// Thin controller (Session 12): HTTP in, service call, HTTP out. No SQL, no business rules, no mapping.
/// Session 17 (slides 7-8): every action is DOCUMENTED. The /// summary becomes the operation summary in Swagger UI,
/// [ProducesResponseType] lists the status codes (and the body of each), and Name gives the operation a stable id
/// that Postman and generated Angular clients use. The 401/403 responses and the padlock are added automatically
/// by AuthorizeAndErrorsOperationFilter from the [Authorize] attributes.
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
[Tags("Tasks")]
public class TasksController : ControllerBase
{
    private readonly ITaskService _service;

    public TasksController(ITaskService service)
    {
        _service = service;
    }

    /// <summary>List tasks with filtering, sorting and paging.</summary>
    /// <remarks>
    /// Example: <c>GET /api/tasks?status=Pending&amp;sortBy=DueDate&amp;pageNumber=1&amp;pageSize=10</c>
    ///
    /// The answer is a page: <c>items</c> plus <c>totalCount</c> and <c>totalPages</c>.
    /// </remarks>
    /// <param name="query">Filter, sort and paging options (all optional).</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">A page of tasks (possibly empty).</response>
    /// <response code="400">An option is out of range, for example <c>pageSize=500</c>.</response>
    [HttpGet(Name = "ListTasks")]
    [ProducesResponseType(typeof(PagedResult<TaskResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    public async Task<IActionResult> GetAll(
        [FromQuery] TaskListQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetAllAsync(query, cancellationToken);
        return Ok(result);
    }

    /// <summary>Get one task by its id.</summary>
    /// <param name="id" example="5">Id of the task.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">The task.</response>
    /// <response code="404">No task has this id.</response>
    [HttpGet("{id:int}", Name = "GetTaskById")]
    [ProducesResponseType(typeof(TaskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await _service.GetByIdAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Create a task.</summary>
    /// <remarks>
    /// Only <c>title</c> is required. The new task always starts as <c>Pending</c>.
    /// If you leave out <c>userId</c> the task belongs to the caller; creating a task for someone else needs <c>tasks.update.any</c>.
    /// </remarks>
    /// <param name="request">The task to create.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="201">Created. The <c>Location</c> header points to the new task, and the body is the task.</response>
    /// <response code="400">Validation failed (missing or too long title, due date in the past, unknown userId, ...). A validation failure lists each field in <c>errors</c>.</response>
    /// <response code="403">The task is for another user and the caller lacks <c>tasks.update.any</c>.</response>
    [HttpPost(Name = "CreateTask")]
    [ProducesResponseType(typeof(TaskResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, ApiContentTypes.Problem)]
    public async Task<IActionResult> Create(
        CreateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _service.CreateAsync(request, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            result);
    }

    /// <summary>Replace the editable fields of a task.</summary>
    /// <remarks>
    /// PUT replaces: send every editable field. Send back the <c>rowVersion</c> you got from GET to detect that someone
    /// else changed the task in the meantime (409).
    /// You may update your own tasks; updating someone else's needs the <c>tasks.update.any</c> permission (403).
    /// </remarks>
    /// <param name="id" example="5">Id of the task.</param>
    /// <param name="request">The new values.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="204">Updated. There is no body.</response>
    /// <response code="400">Validation failed, or a business rule: a completed task cannot go back to Pending.</response>
    /// <response code="403">It is someone else's task (or a reassignment) and the caller lacks <c>tasks.update.any</c>.</response>
    /// <response code="404">No task has this id.</response>
    /// <response code="409">The <c>rowVersion</c> is stale: the task changed since you read it. GET it again and retry.</response>
    [HttpPut("{id:int}", Name = "UpdateTask")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, ApiContentTypes.Problem)]
    public async Task<IActionResult> Update(
        int id,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _service.UpdateAsync(id, request, cancellationToken);
        return updated ? NoContent() : NotFound();
    }

    /// <summary>Delete a task.</summary>
    /// <remarks>Needs the <c>tasks.delete</c> permission (Admin). Session 13 checked the role; since Session 14 the rule is a named policy.</remarks>
    /// <param name="id" example="5">Id of the task.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="204">Deleted. There is no body.</response>
    /// <response code="404">No task has this id.</response>
    [Authorize(Policy = Policies.CanDeleteTask)]
    [HttpDelete("{id:int}", Name = "DeleteTask")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _service.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
