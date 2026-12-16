# Practical assessment tasks (slides 10-13)

Every task has: the requirement, an **acceptance check** you can run, and the **reference solution** in this project (open it
only after your attempt). The tasks are small on purpose: the trainer cares about *why* as much as *what* (slide 5).

---

## Task 1: `GET /api/tasks/{id}` (slide 10)

**Requirements:** validate the id; 200 when found; 404 when missing; async code; a response DTO.

**Acceptance check**

| Request | Expected |
|---------|----------|
| `GET /api/tasks/1` (valid token, task exists) | `200` and a `TaskResponse` JSON (no entity, no navigation properties) |
| `GET /api/tasks/99999` | `404`, `application/problem+json`, with a `traceId` |
| `GET /api/tasks/abc` | `404` (the route constraint `{id:int}` means the route does not match; a malformed id never reaches the code) |
| `GET /api/tasks/0` or `-5` | no task: `404` |

**Reference solution:** `src/TaskMaster.Api.Session20/Api/Controllers/TasksController.cs`, action `GetById`:

```csharp
[HttpGet("{id:int}", Name = "GetTaskById")]
public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
{
    var result = await _service.GetByIdAsync(id, cancellationToken);
    return result is null ? NotFound() : Ok(result);
}
```

`TaskService.GetByIdAsync` asks the repository (`AsNoTracking`, projected) and maps to `TaskResponse`; a missing task logs a warning
with `{TaskId}`. **Points to explain:** why the controller holds no logic; why `NotFound()` is returned instead of throwing; what
`CancellationToken` does when the client disconnects; why the DTO and not the entity.

---

## Task 2: protect `DELETE /api/tasks/{id}` (slide 11)

**Requirements:** require authentication; require an appropriate role/policy; 401 unauthenticated; 403 unauthorized; 204 on success.

**Acceptance check**

| Caller | Expected |
|--------|----------|
| no token | `401` |
| `meera` (User) | `403` |
| `asha` (Admin) on an existing task | `204`, and a following `GET` gives `404` |
| `asha` on a missing task | `404` |

**Reference solution:** same controller, action `Delete`:

```csharp
[Authorize(Policy = Policies.CanDeleteTask)]
[HttpDelete("{id:int}", Name = "DeleteTask")]
public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
{
    var deleted = await _service.DeleteAsync(id, cancellationToken);
    return deleted ? NoContent() : NotFound();
}
```

The policy `CanDeleteTask` requires the permission `tasks.delete`; which roles hold it is configuration (`Security:RolePermissions`).
`AuthorizationMatrixTests` has the allowed and denied cases. **Points to explain:** 401 versus 403; why a policy and not
`[Authorize(Roles = "Admin")]`; why the check is on the server and the Angular button is only a convenience.

---

## Task 3: a unit test for `TaskService.GetById` (slide 12)

**Requirement:** "GetById should return a task when the repository contains the requested task." Arrange, Act, Assert.

**Acceptance check:** the test passes, and fails if you break `GetByIdAsync` (for example, return `null` always). Run
`dotnet test --filter "FullyQualifiedName~GetById_ReturnsTask_WhenTaskExists"`.

**Reference solution:** `tests/TaskMaster.Api.Session20.Tests/Unit/TaskServiceTests.cs`:

```csharp
[Fact]
public async Task GetById_ReturnsTask_WhenTaskExists()
{
    // Arrange
    var task = ExistingTask(id: 10);
    _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
    var service = CreateService();

    // Act
    var result = await service.GetByIdAsync(10, CancellationToken.None);

    // Assert
    Assert.NotNull(result);
    Assert.Equal(10, result!.Id);
    Assert.Equal("Write the report", result.Title);
    Assert.Equal("Pending", result.Status);
}
```

**Points to explain:** what is mocked (`ITaskRepository`, `IUserRepository`, `ICurrentUser`) and why (a unit test must not need a
database); the negative twin `GetById_ReturnsNull_WhenTaskDoesNotExist` (slide 8: demonstrate at least one negative scenario);
the difference from the integration test `TasksApiTests`, which runs the real pipeline against a real database.

---

## Task 4: fix a CORS configuration problem (slide 13)

**Scenario:** "The Angular application cannot call the API because its origin is not allowed by CORS."

**Setup (trainer):** `./assessment/task4-cors/run-broken.sh`, then serve the client on port 4200 (`ng serve`, or
`cd cors-demo && python3 -m http.server 4200`). Every call fails in the browser.

**Student steps**

1. **Reproduce:** open the browser's Network tab. A failed `OPTIONS` preflight, or a console error "blocked by CORS policy".
2. **Identify the cause:** the response has no `Access-Control-Allow-Origin` for `http://localhost:4200`. The API's allowed list holds a different origin (the log line at start-up and `Cors:AllowedOrigins` show it). Scheme, host **and port** must match exactly.
3. **Configure the intended origin safely:** the exact origin `http://localhost:4200` in `Cors:AllowedOrigins` (for example `Cors__AllowedOrigins__0=http://localhost:4200`, or `appsettings.Development.json` for the dev server). **Not** `*`, **not** `AllowAnyOrigin()`: that hides the mistake and opens the API to every website (the start-up check refuses `*`).
4. Restart and prove it: `./assessment/task4-cors/verify.sh http://localhost:5080 http://localhost:4200` (all four checks PASS).

**Reference solution:** `Program.cs`, the CORS block (`AddCors` with `WithOrigins(allowedOrigins)`), configuration `Cors:AllowedOrigins`.
`DeploymentSmokeTests` pins the behaviour (allowed origin gets the header, any other origin does not).

**Points to explain:** why the browser sends a preflight; why CORS is enforced by the browser (Postman never shows this error); why
the order of middleware matters (`UseCors` before authentication); how the allowed list differs per environment.
