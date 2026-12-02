using Microsoft.AspNetCore.Mvc;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Services;

namespace TaskMaster.Api.Controllers;

/// <summary>Exercise 1 (users with their tasks, Include) and Exercise 3 (transaction).</summary>
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _service;

    public UsersController(IUserService service)
    {
        _service = service;
    }

    // GET /api/users : every user with their tasks
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllAsync(CancellationToken cancellationToken)
    {
        return Ok(await _service.GetAllWithTasksAsync(cancellationToken));
    }

    // GET /api/users/1
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var user = await _service.GetByIdWithTasksAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    // POST /api/users
    [HttpPost]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = user.Id }, user);
    }

    // POST /api/users/1/transfer-tasks/2?simulateFailure=true
    // Moves user 1's tasks to user 2, then deletes user 1, inside one transaction.
    // simulateFailure=true throws between the two steps so you can SEE the rollback (it is a teaching hook).
    [HttpPost("{fromUserId:int}/transfer-tasks/{toUserId:int}")]
    [ProducesResponseType(typeof(TransferTasksResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> TransferTasksAsync(
        int fromUserId,
        int toUserId,
        [FromQuery] bool simulateFailure,
        CancellationToken cancellationToken)
    {
        var result = await _service.TransferTasksAndDeleteUserAsync(
            fromUserId, toUserId, simulateFailure, cancellationToken);

        return result is null ? NotFound() : Ok(result);
    }
}
