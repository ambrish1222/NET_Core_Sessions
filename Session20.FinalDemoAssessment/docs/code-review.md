# Code review: TaskMaster API (written in Session 18, still the checklist of Session 20 slide 9)

A structured review of this project against the six checklists of the deck. Each row says **what was checked**, the
**verdict** and the **evidence** (a file you can open during the demo). Verdicts: **OK**, **FIXED** (found in this review
and changed), **NOTE** (accepted for this course project, with the reason), **TODO** (do before real production).

> Reviewed by reading the code. The C# in this project has **not been compiled or run** by the author (no .NET SDK in the
> authoring environment): your first `dotnet build` and `dotnet test` are part of the review.

## Findings at a glance

| # | Finding | Verdict | What was done / what to do |
|---|---------|---------|----------------------------|
| 1 | `ITaskRepository.GetAllAsync` returned **every row** and nothing called it (the list endpoint uses `GetPagedAsync`). Dead code *and* an unbounded query waiting to be used by mistake | **FIXED** | Removed from the interface and `TaskRepository` |
| 2 | Configuration mistakes (missing key, placeholder key, empty CORS list, demo seeding or Swagger in production) only showed up as a failure on the first request | **FIXED** | `StartupConfigurationValidator` stops the start-up with one message listing every problem; `StartupConfigurationValidatorTests` (22 cases) |
| 3 | Nothing proved that the committed `appsettings.*.json` were safe (no key, no connection string, no password in the files that ship) | **FIXED** | `EnvironmentConfigurationFilesTests` (29 cases) reads the real files |
| 4 | The JWT key was `Jwt:Key` and the connection string `TaskDb`; the deck uses `Jwt:SigningKey` and `ConnectionStrings:Default` | **FIXED** | Renamed everywhere (code, settings, tests, docs) so the environment variables match the slides |
| 5 | Behind a TLS-terminating proxy the API sees plain http: the HTTPS redirect misfires and the login rate limiter sees the proxy's address instead of the client's | **FIXED** | `Hosting:HttpsRedirection` switch; `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` in the Dockerfile (see `docs/deployment.md`) |
| 6 | No controlled way to apply migrations; the only option was `dotnet ef database update` by hand | **FIXED** | `scripts/apply-migrations.sh` (EF migration bundle); `Database:MigrateOnStartup` for laptops only, refused in Production |
| 7 | `GET /api/tasks` and `GET /api/tasks/{id}` return **any user's tasks** to every signed-in user | **NOTE** | Deliberate in this project (a shared team board); tests rely on it. If tasks must be private, filter by owner in `TaskRepository.GetPagedAsync`/`GetByIdAsync` and add a test. Say it in the demo: it is the answer to "where could the design be questioned?" |
| 8 | `GET /api/users/{id}/tasks` (`GetByUserAsync`) is not paginated | **NOTE** | Bounded by one user's tasks; paginate before a user can own thousands |
| 9 | `UpdateAsync` reads the task twice (service `GetByIdAsync`, then the tracked load in the repository) | **NOTE** | One extra primary-key read; kept because the service must check ownership before the repository touches the row |
| 10 | `AllowedHosts` is `*` | **TODO** | The validator warns in Production. Set `AllowedHosts` to the real host name |
| 11 | No `Migrations/` folder in this download | **TODO** | Run `dotnet ef migrations add InitialCreate` once and **commit the folder** (checklist "Migrations are reproducible") |
| 12 | `ApiErrorMapper` (API layer) references EF Core to recognise `DbUpdateException` | **NOTE** | Acceptable: translating a persistence failure to HTTP is an API-layer job; no controller or service touches EF |
| 13 | `DatabaseHealthCheck` (API layer) uses the `DbContext` | **NOTE** | The second deliberate exception enforced by `ArchitectureRulesTests`; nothing else in `Api/` may reference EF Core or Infrastructure |

## 1. Architecture (slide 7)

| Question | Verdict | Evidence |
|----------|---------|----------|
| Each responsibility in the correct layer? | OK | `Api/` (HTTP), `Application/` (rules), `Infrastructure/` (EF Core, security), `Domain/` |
| Controllers thin? | OK | `TasksController`: every action is one service call plus a status code |
| Business logic in services? | OK | `TaskService`: ownership, "completed cannot go back to Pending", owner must exist |
| Persistence isolated? | OK | EF Core is referenced only under `Infrastructure/` (and by the error mapper, finding 12) |
| DTOs for API contracts? | OK | `Application/DTOs/*`; `OpenApiDocumentTests` pins `TaskResponse` and fails if a schema mentions a password hash |
| Interfaces where useful? | OK | `ITaskService`, `ITaskRepository`, `IUnitOfWork`, `ITokenService`, `IPasswordHasher`, `ICurrentUser`: each is mocked in a unit test |
| Dependencies injected? | OK | Registrations in `Program.cs`; no `new` of a service or repository in production code |

## 2. C# quality (slide 8)

| Question | Verdict | Evidence |
|----------|---------|----------|
| Clear naming, small methods | OK | Longest method: `TaskService.UpdateAsync` (about 40 lines, one rule per `if`) |
| `Async` suffix | OK | All service/repository methods; controller actions keep MVC names (`GetAll`, `Create`) |
| `CancellationToken` passed through | OK | Every async service/repository signature takes it; a search for async methods without one finds only middleware (`InvokeAsync`) and `ErrorResponder.HandleAsync`, whose shape is dictated by the framework (the request's own `HttpContext.RequestAborted` token is available there) |
| Nullable reference types | OK | `<Nullable>enable</Nullable>`; "not found" is `TaskResponse?`, never a throw |
| No duplication / no dead code | FIXED | Finding 1 |
| No magic strings | OK / NOTE | Roles, permissions, policies and CORS policy name are constants (`Domain/Constants/Roles.cs`). Configuration keys are literals in `Program.cs`, which is the one place that reads them |

## 3. EF Core (slide 9)

| Question | Verdict | Evidence |
|----------|---------|----------|
| `DbContext` registered correctly | OK | `AddDbContext<TaskDbContext>` (scoped) with SQL Server retry on transient failures |
| Migrations reproducible | TODO | Finding 11; `scripts/apply-migrations.sh` builds a bundle from the committed migrations |
| Relationships and foreign keys | OK | `TaskItemConfiguration`: `Task.UserId` to `Users`, `OnDelete(SetNull)`; unique index on `Users.Username` |
| `AsNoTracking()` for reads | OK | `GetByIdAsync`, `GetPagedAsync`, `GetByUserAsync`. The two write paths load tracked rows on purpose (comments say so) |
| Filtered and projected efficiently | OK | `GetPagedAsync` filters, counts, orders, then `Select(ToResponseExpression)` in SQL |
| Pagination prevents huge result sets | OK / NOTE | `PageSize` limited to 1-50 (400 above; clamped again in the repository). Finding 8 |
| No accidental N+1 | OK | No navigation property is read in a loop; list queries project to DTOs |
| Indexes for the important queries | OK | Composite index `(Status, DueDate)` matches "filter by status, sort by due date"; EF adds the foreign-key index on `UserId` |

## 4. Security (slide 10)

| Question | Verdict | Evidence |
|----------|---------|----------|
| Protected endpoints require authentication | OK | `[Authorize]` on `TasksController` and `UsersController`; only `POST /api/auth/login` and the health checks are anonymous. `AuthorizationMatrixTests` |
| Authorization enforced server-side | OK | Policies `CanDeleteTask`, `CanManageUsers`, `AdminOnly`; ownership rules in `TaskService` (403) |
| JWT validation configured correctly | OK | Issuer, audience, signature, lifetime, `ClockSkew = 0`, algorithm pinned to HS256; `AuthenticationTests` break each one |
| Secrets not committed | FIXED | Finding 3; the Development/Testing keys are labelled `DEV-ONLY`/`TEST-ONLY` and the validator rejects them in Staging/Production |
| HTTPS in production | OK | HSTS outside Development; redirect switch for proxies (finding 5) |
| CORS only the intended origins | OK | Exact origins, no `*`, only the methods and headers the API uses; `DeploymentSmokeTests` |
| Sensitive values not logged | OK | `ErrorResponderTests` feed a fake connection string into an exception and assert it is absent from the response and the log |
| Input validated | OK | DTO attributes (400), service rules, 100 KB body limit, rate limiting (login 5/min) |
| Host filtering | TODO | Finding 10 |

## 5. Error handling (slide 11)

| Question | Verdict | Evidence |
|----------|---------|----------|
| Global exception handling configured | OK | `ExceptionHandlingMiddleware` (or the built-in handler, `ErrorHandling:Mode`), both through `ErrorResponder` |
| Unexpected errors return safe responses | OK | 500 with a generic title and a `traceId`; details only in Development |
| One error contract | OK | `application/problem+json` everywhere, including 401/403/404/429 (`ErrorHandlingTests`) |
| 404 / 400 / 401 / 403 used correctly | OK | Missing resource 404; invalid input 400; no or bad token 401; valid token, no permission 403; stale row version 409 |
| Logs have enough context | OK | One line per request, `{TraceId}` scope on every entry, ids and never titles or passwords (`LoggingBehaviourTests`) |

## 6. Testing (slide 12)

| Question | Verdict | Evidence |
|----------|---------|----------|
| Unit tests for important service behaviour | OK | `TaskServiceTests` (rules, ownership, logging) |
| Integration tests for important flows | OK | `TasksApiTests`, `AuthenticationTests`, `AuthorizationMatrixTests` through `WebApplicationFactory` |
| Authentication/authorization scenarios | OK | 401 (no/garbage/expired/wrong-audience token), 403 per role |
| Negative cases | OK | Empty title, 201-character title, past due date, unknown owner, stale row version |
| Repeatable, no production data | OK | A dedicated database whose name must contain `Test` is dropped and recreated; the tests refuse any other name |
| `dotnet test` passes before the demo | **You run it** | `./scripts/run-tests.sh` (unit tests need no database) |

Session 18 added DB-free tests: `StartupConfigurationValidatorTests`, `EnvironmentConfigurationFilesTests`, `DeploymentSmokeTests`.
