# Final assessment, trainer discussion and homework (slides 20-25)

Answers are written for THIS project, so each one can be shown in the code.

## Part 1: explain (slide 20)

**The request flow from Angular to SQL Server.**
Angular (`TaskApiService`) calls `https://api/...`; the `authInterceptor` adds `Authorization: Bearer <jwt>`. The browser
first sends an `OPTIONS` preflight, answered by the CORS middleware. The pipeline then runs: request context (trace id) ->
security headers -> exception handling -> status-code pages -> HTTPS -> CORS -> rate limiter -> **authentication** (validates the
JWT) -> **authorization** (policy) -> `TasksController` (binds and validates the DTO, returns 400 on invalid input) ->
`TaskService` (rules, ownership) -> `ITaskRepository` -> EF Core -> SQL Server, and back as a DTO in JSON.

**Authentication vs authorization.**
Authentication proves *who* the caller is (login, then a signed JWT checked on every request; failure = **401**).
Authorization decides *what that caller may do* (policy `CanDeleteTask`, ownership rule in `TaskService`; failure = **403**).

**Why DTOs.**
They are the API contract: what a client may send (`CreateTaskRequest` has no `Status`: the server decides) and receive
(`TaskResponse` has no password hash and no navigation properties). The database can change without silently changing the API.

**`DbContext` and migrations.**
`TaskDbContext` is the unit of work and the model: it tracks entities and turns changes into SQL (scoped per request).
Migrations are versioned C# files that describe schema changes and are recorded in `__EFMigrationsHistory`; committed to
Git, they make the schema reproducible. A bundle applies them in a controlled deployment step.

**`AsNoTracking()`.**
For read-only queries, EF Core does not create change-tracking snapshots: less memory and CPU. Not for entities you will modify (`UpdateAsync`, `DeleteAsync`).

**Why pagination.**
An endless list means big queries, big responses and a slow database. `pageSize` is capped at 50, with a stable order (`ThenBy(Id)`) so rows never repeat across pages.

**Global exception handling.**
One place turns every unexpected exception into a safe `application/problem+json` 500 with a `traceId`, logs the details
on the server, and keeps stack traces and connection strings out of responses. Controllers have no try/catch.

## Part 2: do (slide 21)

| Task | Where it is done / how to do it |
|------|--------------------------------|
| Create a protected endpoint | Add the action to a controller with `[Authorize]` (or a policy): see `DELETE` in `TasksController` |
| Add validation | DTO attributes (`[Required]`, `[MaxLength(200)]`), plus the rule in the service for callers that skip model validation |
| Write a service unit test | `Unit/TaskServiceTests.cs`: mock `ITaskRepository`, `IUserRepository`, `ICurrentUser` with Moq |
| Write an API integration test | `Integration/TasksApiTests.cs` through `WebApplicationFactory<Program>` and a test database |
| Document an endpoint in OpenAPI | `/// <summary>`, `<remarks>`, `[ProducesResponseType]`, `Name = "..."`; `scripts/api-docs-check.py` and `OpenApiDocumentTests` fail if one is missing |
| Configure CORS correctly | `Cors__AllowedOrigins__0=<exact origin>`; check with `./scripts/smoke-test.sh <url> --demo` |
| Demonstrate 401 and 403 | 401: call `GET /api/tasks` without a token. 403: log in as `meera` and `DELETE` any task |
| Explain how you would deploy | `docs/deployment.md`: build, test, publish, configure, migrate, deploy, health and logs, smoke test |

## Trainer discussion (slide 24): suggested answers

1. **Most confident design decision.** Permissions in configuration instead of role checks in code: `tasks.delete` belongs to roles via `Security:RolePermissions`; the controller never changes when the business changes its mind.
2. **Where could the code be simplified?** `Program.cs` is long (it composes everything); the next step is extension methods per concern (`AddTaskMasterSecurity`, `AddTaskMasterErrorHandling`, ...). `UpdateAsync` reads the row twice (`docs/code-review.md`, finding 9).
3. **Most important authorization rule.** `DELETE /api/tasks/{id}` (permission `tasks.delete`, enforced by a policy) and the ownership rule on update (`TaskService.UpdateAsync`): the only places where one user can destroy or change another's work.
4. **What to monitor in production.** See the end of `docs/deployment.md`: health, 5xx/401/403/429 rates, latency, database errors, JSON logs by `traceId`.
5. **What to improve with more time.** Refresh tokens and logout; make reads owner-scoped if tasks are private (finding 7); pagination for `/api/users/{id}/tasks`; a real secret store and key rotation; Testcontainers for the integration tests; `AllowedHosts`.
6. **Before 10x traffic.** Measure first. Likely: run several API instances behind a load balancer (the API is stateless, but the rate limiter is per instance: move it to the edge or a shared store), add an index only where a measured query needs it, cache read-heavy lists, move long work to a queue, scale or replicate SQL Server.

## Homework checklist (slide 25)

- [ ] Task API and Angular integration complete (`angular-client/`, `cors-demo/`)
- [ ] Full test suite run: `./scripts/run-tests.sh`
- [ ] Security review done: `docs/code-review.md` section 4, findings 7 and 10 decided
- [ ] 10-minute demo prepared: `docs/final-demo.md`
- [ ] Every architectural layer can be explained (`README.md`, "Architecture")
- [ ] Submission: source code + README + Postman collection (`postman/`)
