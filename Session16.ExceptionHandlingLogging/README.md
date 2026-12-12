# TaskMaster.Api: Session 16 Project

**Exception Handling, Logging & Production Readiness** (Week 4, Session 16). The Session 15 API and tests, now with one central place for errors, **ProblemDetails** as the only error format, **structured logging** with a **trace id** that ties a client's error to the server's log entry, health endpoints, database retry, and production configuration.

```
client  <-- 500 { "title": "An unexpected error occurred.", "traceId": "00-4bf9..." }       safe: no secret, no stack trace
server log: Error  Request failed with status 500 (InvalidOperationException): ... TraceId: 00-4bf9...   + the full exception
                   ^ support searches the log for the traceId the client quoted
```

> **Honest status:** the C# was written and syntax-checked, but **not compiled and no test has ever been run** (no .NET SDK or SQL Server in the authoring environment). Package versions are unverified. Expect a few compile errors or failing assertions on the first run. See "Not verified yet".

```
src/TaskMaster.Api.Session16/            the API (Api/Errors, Api/Middleware, Api/Health, Api/Diagnostics are new)
tests/TaskMaster.Api.Session16.Tests/    Session 15 tests + new error, logging and failure tests
docs/error-contract.md                   the error format and the rules behind it
docs/production-readiness.md             slide 22 checklist with evidence (generated) + manual items
scripts/                                 production-readiness-check.py, error-smoke-test.sh, run-tests.sh/.ps1
```

## Quick start

Requirements: .NET 10 SDK; SQL Server for running the API and the database tests (Windows LocalDB or `docker compose up -d`).

```bash
cd src/TaskMaster.Api.Session16
# Mac/Linux/Docker only (Windows can use the default connection string):
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession16;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run --launch-profile http          # http://localhost:5080, Development: demo users asha / rohan / meera (see Session 13)
```

Then run `TaskMaster.Api.http` (requests 1 to 12), or `./scripts/error-smoke-test.sh`. **Watch the API console while you do:** each request prints a "responded" line and every failure an Error entry with its `TraceId`.

Tests:

```bash
dotnet test tests/TaskMaster.Api.Session16.Tests --filter "Category=Unit"   # no database, seconds
dotnet test tests/TaskMaster.Api.Session16.Tests                            # everything
```

About 90 test methods need **no database** (unit tests and the failure tests, which replace the repositories with Moq doubles); about 56 need SQL Server and are **Skipped**, not failed, when it is unreachable. Database setup for the tests: `TASKMASTER_TEST_DB`, see Session 15.

## What changed since Session 15

| Area | Change |
|------|--------|
| Errors | `Api/Errors/`: `ApiErrorMapper` (exception to status), `ErrorResponder` (log + response), `ProblemResponse` (the format), `TraceIds`, `GlobalExceptionHandler`, `ErrorHandlingOptions` |
| Middleware | `ExceptionHandlingMiddleware` rewritten (uses `ErrorResponder`); new `RequestContextMiddleware` (trace id header, `{TraceId}` log scope, one line per request) |
| Program.cs | `AddProblemDetails`, `AddExceptionHandler`, `UseStatusCodePages`, health checks, DB retry, rate limiter answers in ProblemDetails, `X-Trace-Id` exposed to CORS, startup summary line |
| Services | `TaskService`, `AuthService`, `UserService` get `ILogger<T>` (constructor changed; the Session 15 unit tests were updated) |
| `UnitOfWork` | the transaction runs inside an execution strategy (required by `EnableRetryOnFailure`) |
| Config | `Logging`, `ErrorHandling`, `Database`, `Diagnostics` sections; new `appsettings.Production.json` |
| Dev only | `GET /debug/fail[?kind=business|forbidden|conflict]`: deliberate failures for Exercise 3 (Development + flag only) |
| Health | `/health/live`, `/health/ready` (database); `/health/db` kept |
| Tests | `ApiErrorMapperTests`, `ErrorResponderTests`, `MiddlewareTests`, `ServiceLoggingTests`, `ErrorHandlingTests`, `LoggingBehaviourTests`, `CapturingLogger`, `ErrorTestHost` |

## Slide map

| Slide | Topic | Where |
|-------|-------|-------|
| 3 | What an exception is; not control flow | services return `null`/`false` for "not found" (a business outcome) and throw only for rule violations |
| 4 | try/catch, `throw;` | `UnitOfWork` (rollback, then `throw;`); `ExceptionHandlingMiddleware` rethrows when the response started |
| 5-6 | where to handle; global handling | no `catch` in any controller (checked by the readiness script) |
| 7 | `UseExceptionHandler` | `ErrorHandling:Mode = BuiltIn`, `GlobalExceptionHandler` |
| 8-9 | ProblemDetails | `ProblemResponse`, `docs/error-contract.md` |
| 10-11 | custom middleware | `ExceptionHandlingMiddleware` (`Mode = Middleware`, default) |
| 12-13 | `ILogger<T>` | the three services |
| 14 | log levels | below |
| 15-16 | placeholders, structured logging | all log calls; JSON console in Production |
| 17-18 | trace id | `TraceIds`, `RequestContextMiddleware`, `traceId` in every problem |
| 19 | business vs system errors | `ApiErrorMapper` |
| 20 | do not leak | `ErrorResponder`, tests |
| 21-22 | production configuration, checklist | `appsettings.Production.json`, health, retry, `docs/production-readiness.md` |
| 23-25 | exercises | below |
| 26-28 | quiz, homework, summary | below |

## Log levels, as used here (slide 14)

| Level | Used for | Example |
|-------|----------|---------|
| Debug | developer detail, off in production | `Listing tasks: status {Status}, page {PageNumber}...` |
| Information | normal significant events | `Task {TaskId} created for user {UserId}`; `HTTP {Method} {Path} responded {StatusCode}` |
| Warning | unusual, someone may want to look | `Task {TaskId} was not found`; `Login failed: wrong password for user {UserId}`; every 4xx handled by `ErrorResponder` |
| Error | the operation failed, **with the exception object** | every 500, logged **once**, in `ErrorResponder` |
| Critical | the app cannot continue | none in this API (a failed startup check would qualify) |

**Log where you handle, not where you throw.** If the service caught, logged and rethrew, the same failure would appear twice. Services log business events; the central handler logs the failure. (`Create_DoesNotLogTheRepositoryFailure_ItIsLoggedOnceByTheCentralHandler` pins this down.)

**What is never logged:** passwords, hashes, tokens, `Authorization` headers, connection strings, the query string, task titles (user content), and the username typed into a failed login (people paste passwords into that box). Ids are logged instead. `EnableSensitiveDataLogging` and `UseDeveloperExceptionPage` appear nowhere.

## Exercise solutions

### Exercise 1: global error handling (slide 23)

| Requirement | Where | Test |
|-------------|-------|------|
| Centralized handling | `ExceptionHandlingMiddleware` (or `UseExceptionHandler`) | `ExceptionHandling_ConvertsAnUnhandledException_Into500` |
| Consistent 500 | `ProblemResponse`, `ApiErrorMapper` | `RepositoryFailure_ReturnsASafeProblemDetails500_WithATraceId` |
| Log the original exception | `ErrorResponder` passes the exception **object** to `ILogger` | `RepositoryFailure_IsLoggedOnce_AtErrorLevel_WithTheOriginalException` |
| Safe message + trace id | generic `detail`, `traceId`, `X-Trace-Id` | `HandleAsync_Returns500ProblemDetails_WithATraceId_...` |
| No stack trace to the client | nothing but fixed text is written | `RepositoryFailure_DoesNotLeakTheStackTraceOrTheSecret_ToTheClient` |

### Exercise 2: improve logging (slide 24)

`ILogger<TaskService>`; creation is Information, a missing task is Warning (`ServiceLoggingTests`). "Unexpected failures at Error level with the exception": done **centrally** in `ErrorResponder` (see "log where you handle"). "Search your code for passwords/tokens being logged": `python3 scripts/production-readiness-check.py` (static) and `LoggingBehaviourTests.Login_NeverWritesAPasswordOrAToken_ToTheLog` (runtime, with probe strings).

### Exercise 3: failure testing (slide 25)

* **Automated, no database:** `ErrorHandlingTests` runs the real application with the task repository replaced by a Moq double that throws an exception containing a fake connection string and password. It checks the safe 500, the Error log entry with the original exception, and finds that entry by the trace id from the response (`TheTraceIdFromTheResponse_FindsTheLogEntry`), in both error modes.
* **Manually:** run the API in Development, call `GET /debug/fail` (or `./scripts/error-smoke-test.sh`), copy the `traceId`, and search the console: `grep "<traceId>"` / `Select-String`.

## Production configuration (slide 21)

| Setting | Development | Production |
|---------|-------------|------------|
| `Logging:LogLevel:Default` / `TaskMaster` | Information / **Debug** | **Warning** / Information |
| Console format | simple, scopes on | **JSON** with scopes (`TraceId` is a field) |
| `ErrorHandling:IncludeExceptionDetails` | true (type + message, no stack trace) | false, and ignored outside Development anyway |
| `Diagnostics:EnableFailureEndpoints` | true | false (and needs Development too) |
| Swagger | on | off (Session 14) |
| DB retry (`Database:EnableRetryOnFailure`) | on | on (off in Testing so tests fail fast) |
| HSTS | off | on (Session 14) |

The startup writes one summary line (environment, error mode, retry): useful when "it works on my machine" turns out to be a configuration difference. It contains no secrets.

## Production readiness checklist (slide 22)

`docs/production-readiness.md`: the slide's list with **PASS / MANUAL** and evidence, generated from the code. Two items are MANUAL by nature: the deployment/migration process, and monitoring and alerting (who gets woken up, for what).

## Homework checklist (slide 27)

- [ ] Global exception handling implemented (done); switch `ErrorHandling:Mode` to `BuiltIn` and run the tests: they pass in both modes.
- [ ] One error response format (done): add a new domain exception and a row in `ApiErrorMapper`, plus a test.
- [ ] Structured logging in the Task API (done for the services): add logging to `TaskRepository`/`UnitOfWork` where it helps, with placeholders.
- [ ] Trace/reference ids on unexpected errors (done).
- [ ] Sensitive information in logs reviewed: run the readiness script and `LoggingBehaviourTests`.
- [ ] Production checklist completed: the manual items in `docs/production-readiness.md`.

## Quiz answers (slide 26)

1. **When should we catch an exception?** When this layer can do something useful: recover (a retry), translate it (domain-specific error), or release a resource, and then rethrow with `throw;`. Otherwise let it travel to the central handler.
2. **Why global exception handling?** No duplicated try/catch, one response format, one place that logs, and no accidental leaks.
3. **ProblemDetails?** The standard (RFC 9457) JSON error: `type`, `title`, `status`, `detail`, `instance` plus extensions such as `traceId`.
4. **Error vs Warning?** Error: an operation failed (and someone should investigate). Warning: unusual but handled (a 404, a refused login).
5. **Why structured logging?** Values are stored as named fields (`TaskId = 5`), so logs can be searched and filtered, not just read.
6. **What must never be logged?** Passwords, tokens and `Authorization` headers, connection strings and keys, personal data you do not need.
7. **Correlation/trace id?** One id shared by every log entry and the error response of a request, so related entries can be found together.
8. **Why no stack traces to clients?** They reveal code structure, file paths, library versions and sometimes data: free reconnaissance for an attacker. They belong in protected logs.

## Known limits

* `ArgumentException` (exact type) is treated as "our message, safe to show". A future `ArgumentException` thrown by framework code with a sensitive message would be shown; a dedicated `BusinessRuleException` would be safer (homework).
* The 409 mapping for SQL constraint violations (error numbers 547, 2601, 2627) is **not tested**: a `SqlException` cannot be constructed in a unit test.
* `/health/ready` unhealthy (database down) is not tested.
* In `BuiltIn` mode the framework also logs the failure, so you may see it twice; and it resets the response (check the CORS headers on a 500 in a browser).
* The per-request "responded" line is Information and produces one line per request; raise the level for high-traffic systems or sample.
* Logs go to the console. Shipping them to a central system (Seq, Application Insights, ELK) and alerting are deployment choices outside this project.
* The trace id is the W3C trace id when tracing is active, otherwise ASP.NET Core's request id: its exact format differs and tests do not depend on it.

## Deck notes

* Slide 1 says "Week 4 Security & Production" in the banner and "Week 4: Security, Testing & Demo" below; Sessions 14 and 15 said "Week 3" in the banner.
* Slide 9 has a stray "// Execute in project / Program.cs" under a JSON payload; slide 20 shows "Better response:" with the example missing (it is `ProblemDetails` with a generic title and the trace id, see `docs/error-contract.md`).
* Slide 13 injects only `ILogger<TaskService>` into the constructor; the real `TaskService` has more dependencies.
* Slide 22 is filed under "COLLECTIONS & LINQ" in its banner.
* Slide 7 `app.UseExceptionHandler("/error")` points at an error endpoint; this project uses the parameterless form with `AddProblemDetails()` and an `IExceptionHandler`.

## Not verified yet

* `dotnet build` and `dotnet test`: nothing has been compiled or run. Likeliest first-run problems: a missing `using`, an assertion that differs from real behaviour (exact `Content-Type` of 401/403 pages written by status-code pages, ProblemDetails field names), the `EnableRetryOnFailure` + `ExecuteAsync` overload shape, `HttpResponseFeature.HasStarted` being overridable in `MiddlewareTests`.
* Package versions (see the test project).
* `UseStatusCodePages()` producing `application/problem+json` for 401/403/404 with no body, as the tests assume.
* `scripts/error-smoke-test.sh` (syntax-checked only).
* `scripts/production-readiness-check.py` **was** run on this project: 17 pass, 0 fail, 2 manual, no findings; `docs/production-readiness.md` is its output.
