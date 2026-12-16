using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Documentation;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Controllers;

/// <summary>Users, a user with their tasks, the tasks of a user, and the transfer-and-delete transaction demo.</summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
[Tags("Users")]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;
    private readonly ITaskService _tasks;

    public UsersController(IUserService users, ITaskService tasks)
    {
        _users = users;
        _tasks = tasks;
    }

    /// <summary>Create a user who can log in.</summary>
    /// <remarks>Needs the <c>users.manage</c> permission (Admin). The password is stored as a hash and never returned.</remarks>
    /// <param name="request">The new user.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="201">Created. The <c>Location</c> header points to the new user.</response>
    /// <response code="400">Validation failed (short password, bad characters in the username, username already taken, ...).</response>
    [Authorize(Policy = Policies.CanManageUsers)]
    [HttpPost(Name = "CreateUser")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    /// <summary>Get a user together with their tasks.</summary>
    /// <param name="id" example="1">Id of the user.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">The user and their tasks.</response>
    /// <response code="404">No user has this id.</response>
    [HttpGet("{id:int}", Name = "GetUserById")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>List only the tasks of a user.</summary>
    /// <param name="id" example="1">Id of the user.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">The tasks (an empty list when the user has none).</response>
    /// <response code="404">No user has this id.</response>
    [HttpGet("{id:int}/tasks", Name = "ListUserTasks")]
    [ProducesResponseType(typeof(IReadOnlyList<TaskResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    public async Task<IActionResult> GetTasks(int id, CancellationToken cancellationToken)
    {
        var tasks = await _tasks.GetByUserAsync(id, cancellationToken);
        return tasks is null ? NotFound() : Ok(tasks);
    }

    /// <summary>Move all tasks of one user to another, then delete the first user, in one transaction.</summary>
    /// <remarks>
    /// Admin only. Teaching hook (Session 11): <c>simulateFailure=true</c> throws between the two steps, so you can see that the
    /// transaction rolls back and nothing changed. That failure is answered with a safe 500 (Session 16).
    /// </remarks>
    /// <param name="fromUserId" example="1">The user whose tasks move, and who is then deleted.</param>
    /// <param name="toUserId" example="2">The user who receives the tasks.</param>
    /// <param name="simulateFailure">When true, fail on purpose after moving the tasks.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">Done: how many tasks moved.</response>
    /// <response code="400">Invalid request, for example the same user twice.</response>
    /// <response code="404">One of the users does not exist.</response>
    /// <response code="500">The simulated failure, or a real one. The transaction was rolled back; the body has a traceId.</response>
    [Authorize(Policy = Policies.AdminOnly)]
    [HttpPost("{fromUserId:int}/transfer-tasks/{toUserId:int}", Name = "TransferUserTasks")]
    [ProducesResponseType(typeof(TransferTasksResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, ApiContentTypes.Problem)]
    public async Task<IActionResult> TransferTasks(
        int fromUserId,
        int toUserId,
        [FromQuery] bool simulateFailure,
        CancellationToken cancellationToken)
    {
        var result = await _users.TransferTasksAndDeleteUserAsync(
            fromUserId, toUserId, simulateFailure, cancellationToken);

        return result is null ? NotFound() : Ok(result);
    }
}
