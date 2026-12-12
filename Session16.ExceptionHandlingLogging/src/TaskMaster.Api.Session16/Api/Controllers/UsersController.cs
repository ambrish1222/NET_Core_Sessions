using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Controllers;

/// <summary>Session 11 Exercise 2: users, a user with tasks, tasks for a user. Also the transaction demo.</summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;
    private readonly ITaskService _tasks;

    public UsersController(IUserService users, ITaskService tasks)
    {
        _users = users;
        _tasks = tasks;
    }

    // POST /api/users   needs the users.manage permission (a claims-based policy, slide 10)
    [Authorize(Policy = Policies.CanManageUsers)]
    [HttpPost]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    // GET /api/users/1 : the user together with their tasks
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    // GET /api/users/1/tasks : only the tasks (404 when the user does not exist)
    [HttpGet("{id:int}/tasks")]
    [ProducesResponseType(typeof(IReadOnlyList<TaskResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTasks(int id, CancellationToken cancellationToken)
    {
        var tasks = await _tasks.GetByUserAsync(id, cancellationToken);
        return tasks is null ? NotFound() : Ok(tasks);
    }

    // POST /api/users/1/transfer-tasks/2?simulateFailure=true
    // Moves user 1's tasks to user 2, then deletes user 1, inside one transaction (Session 11, slides 18-19).
    // simulateFailure=true throws between the two steps so you can see the rollback (a teaching hook).
    [Authorize(Policy = Policies.AdminOnly)]
    [HttpPost("{fromUserId:int}/transfer-tasks/{toUserId:int}")]
    [ProducesResponseType(typeof(TransferTasksResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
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
