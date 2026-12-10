# TaskMaster.Api: Session 15 Project

**Unit & Integration Testing in ASP.NET Core** (Week 4, Session 15). The Session 14 API, plus a test project that proves its important behaviour: unit tests for `TaskService` (xUnit + Moq, no database) and integration tests that start the real application with `WebApplicationFactory` against a dedicated SQL Server test database.

```
src/TaskMaster.Api.Session15/            the Session 14 API (3 small changes, see below)
tests/TaskMaster.Api.Session15.Tests/    slide 5: Unit/  Integration/  (+ Support/ helpers)
docs/test-matrix.md                      Exercise 3: endpoint x scenario, every cell names a real test
scripts/                                 run-tests.sh/.ps1, check-test-matrix.py
```

> **Honest status:** the C# was written and syntax-checked, but **not compiled and no test has ever been run**: the authoring environment had no .NET SDK and no SQL Server. Package versions are unverified. Expect to fix a few compile errors or a failing assertion on the first run; the failure messages are the lesson (slide 24: "run `dotnet test` and review failures"). See "Not verified yet" at the end.

## Quick start

Requirements: .NET 10 SDK. For the integration tests also SQL Server (Windows: LocalDB is enough).

```bash
dotnet test tests/TaskMaster.Api.Session15.Tests --filter "Category=Unit"      # unit tests: no database, seconds
```

Integration tests need a **dedicated test database** (it is deleted and recreated on every run, so its name must contain `Test`; the code refuses to touch any other database):

```bash
# Windows: nothing to do, LocalDB (TaskDbSession15Tests) is the default.
# Mac / Linux / Docker:
docker compose up -d
export TASKMASTER_TEST_DB="Server=localhost,1433;Database=TaskDbSession15Tests;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"
dotnet test tests/TaskMaster.Api.Session15.Tests                                  # everything
```

If SQL Server cannot be reached, the integration tests are reported as **Skipped** with the reason, not Failed, so `dotnet test` still works on a laptop without a database. (A skipped test proves nothing: run them before you commit, slide 28.)

`./scripts/run-tests.sh [unit|integration|<filter>]` (or `run-tests.ps1`) wraps the same commands. The API itself still runs as in Session 14 (`dotnet run`, Development, `TaskDbSession15`).

## What changed in the API (so that it can be tested)

| File | Change | Why |
|------|--------|-----|
| `Program.cs` | `public partial class Program { }` at the end | top-level statements generate an *internal* `Program`; `WebApplicationFactory<Program>` must see it (slide 16) |
| `TaskService` | `Create` and `Update` throw `ArgumentException` for a blank title | `[Required]` on the DTO already gives 400, but the service must not rely on its caller; also gives Exercise 1 a real "invalid title" rule |
| `appsettings.Testing.json` | new: test signing key, seeding off, test CORS origin, huge rate limits | the "Testing" environment never loads Development settings, user secrets or the dev database |

Everything else is Session 14 unchanged. No production code was bent to suit a test.

## Slide map

| Slide | Topic | Where |
|-------|-------|-------|
| 3 | Why automated tests | this README, "Common mistakes" |
| 4, 15 | Unit vs integration | `Unit/` (no database) vs `Integration/` (HTTP to SQL Server) |
| 5-6 | Test project structure and creation | `tests/` folder, `.csproj` (xunit, Microsoft.NET.Test.Sdk, runner, Moq, Mvc.Testing, project reference) |
| 7-8 | Arrange-Act-Assert, `[Fact]` | every test has the three parts marked |
| 9-13 | Testing `TaskService`, mocking, what to cover | `Unit/TaskServiceTests.cs` |
| 14 | Controllers | tested through HTTP (`Integration/`), not by calling controller methods |
| 16-18 | `WebApplicationFactory`, calling the API | `Support/ApiFactory.cs`, `Integration/TasksApiTests.cs` |
| 19 | Database in integration tests | `Support/TestDatabase.cs`, `Support/ApiFixture.cs` |
| 20 | Testing authentication | `Integration/AuthenticationTests.cs`, `AuthorizationMatrixTests.cs` |
| 21 | Good test names | all tests (`Method_Outcome_WhenCondition`) |
| 22 | Common mistakes | below |
| 23 | Test pyramid | below |
| 24-26 | Exercises | below, `docs/test-matrix.md` |
| 27-29 | Quiz, homework, summary | below |

## How the pieces work

### Unit tests (slides 7-13)

`TaskServiceTests` creates `Mock<ITaskRepository>`, `Mock<IUserRepository>` and `Mock<ICurrentUser>`, and gives `TaskService` their `.Object`. Each test sets up only what it needs, calls one method, then asserts **the result** and, where it matters, **an interaction** (`Times.Once` for the repository call that must happen, `Times.Never` for the one that must not).

Three Moq techniques worth knowing: `Setup(...).ReturnsAsync(x)` (control what the double returns), `Callback<...>` (capture the entity the service built, to check "the entity is built correctly"), `ThrowsAsync(...)` (simulate "repository failure").

`SecurityComponentTests` shows the opposite rule of slide 11, "do not mock everything": `ConfigPermissionCatalog`, `Pbkdf2PasswordHasher` and `JwtTokenService` have no external dependencies, so the real object *is* the simplest test double. Only `CurrentUser` needs a fake `IHttpContextAccessor`.

### Integration tests (slides 15-20)

`ApiFactory` is a `WebApplicationFactory<Program>` that runs the **real** pipeline in memory (routing, model binding, authentication, middleware, EF Core, SQL Server) without opening a port. Differences from the minimal slide 16 version, and why:

* **`Testing` environment.** The slide's default factory would run in `Development`: your user secrets, your development database, and the seeder. Here `appsettings.Testing.json` is loaded instead.
* **Dedicated database, recreated per run** (`EnsureDeleted` + `EnsureCreated`, then seeded with three users and three tasks). It is built from the EF model, not from migrations, so it is quick and does not depend on migration state.
* **One shared application for all test classes** (xUnit *collection fixture*, `ApiFixture`) instead of `IClassFixture<WebApplicationFactory<Program>>` per class. Many fixtures would all share one database at once. Tests that change data create their **own** task first, so there is no dependence on order (slide 22).
* **Tokens made by the test.** `ApiFixture.TokenFor(role)` uses the app's own `ITokenService`. `CustomToken(...)` builds a token with exactly one thing wrong (expired, other key, other audience) and a control test proves that the same builder with nothing wrong is accepted: otherwise a "401" could be caused by anything.
* **Why in-memory databases are not used** (slide 19, quiz Q7): they do not enforce foreign keys, `rowversion` concurrency tokens or SQL Server collation the way SQL Server does. The 409 concurrency test above would not even be possible with the EF in-memory provider.
* **Configuration overrides via environment variables.** `Program.cs` reads settings *before* the host is built, and values added by a test factory may arrive too late. Environment variables are read first, so `ApiFactory` sets them (and `UseSetting`) and restores them on `Dispose`. `TestDatabase.RecreateAsync` checks the database name contains `Test` before deleting anything, so a misconfigured override can never wipe a development database.

### What the rate-limit and CORS tests show

`LoginRateLimitTests` starts a *second* application with a login limit of 3, because the shared one allows 1000. CORS tests send a preflight `OPTIONS` request **without a token** (that is what a browser does) and check that the allowed origin is echoed back, others get nothing, and credentials are never allowed.

## Exercise solutions

### Exercise 1: unit tests (slide 24)

All in `Unit/TaskServiceTests.cs`:

| Requirement | Test |
|-------------|------|
| `GetById` when the task exists | `GetById_ReturnsTask_WhenTaskExists` |
| `GetById` when it does not | `GetById_ReturnsNull_WhenTaskDoesNotExist` (the controller, not the service, turns `null` into 404) |
| `Create` valid | `Create_BuildsAPendingTaskOwnedByTheCaller_WhenRequestIsValid` |
| `Create` invalid title | `Create_RejectsEmptyTitle` (a `[Theory]` with `""` and `"   "`) |
| `Delete` existing | `Delete_ReturnsTrue_AndCallsTheRepositoryOnce_WhenTaskExists` |
| Run `dotnet test` | `dotnet test --filter "Category=Unit"` |

Also covered (slide 13): not found, business rules (past due date, completed back to pending), permissions (403 cases), repository failure, optimistic-concurrency conflict.

### Exercise 2: integration tests (slide 25)

`Integration/TasksApiTests.cs` and `AuthenticationTests.cs`: GET all, GET by id, missing id gives 404 (`GetById_ReturnsNotFound_WhenTheTaskDoesNotExist`), protected endpoint without a token gives 401 (`GetTasks_ReturnsUnauthorized_WhenThereIsNoToken`). Plus POST (201 + `Location`), PUT (204, 403, 404, 409), DELETE (204, 403, 404).

### Exercise 3: test matrix (slide 26)

[`docs/test-matrix.md`](docs/test-matrix.md): endpoint x scenario, each cell naming a test, with the gaps marked **GAP**. `python3 scripts/check-test-matrix.py` fails when the document names a test that does not exist, so the matrix cannot drift from the code. `AuthorizationMatrixTests` is the same idea as data: one `[Theory]` whose rows are (method, path, caller, expected status). Adding a row adds a test.

## The test pyramid for this project (slide 23)

| Level | Count (approx.) | What it covers | Speed |
|-------|-----------------|----------------|-------|
| Unit | ~43 methods | service rules, token/permission/hash components | milliseconds, no database |
| Integration through HTTP | ~51 methods | routing, validation, auth, policies, CORS, headers, EF Core, SQL Server | seconds, needs SQL Server |
| End-to-end with a real browser/Angular | 0 | not in this course | - |

Counts are methods; `[Theory]` rows multiply them at run time.

## Homework checklist (slide 28)

- [ ] Unit tests for `TaskService`: success **and** failure paths (done: extend them, for example `UserService`, `AuthService`).
- [ ] Integration tests for the main task endpoints (done: close the **GAP** rows in the matrix).
- [ ] Authentication and authorization tests (done: `AuthenticationTests`, `AuthorizationMatrixTests`).
- [ ] `dotnet test` passes **before every commit**.
- [ ] No flaky tests: run the suite 3 times in a row and in a different order; fix any test that fails once.
- [ ] Test data is isolated: no test reads a row that another test created.

## Quiz answers (slide 27)

1. **Unit vs integration?** A unit test checks one piece of behaviour with its dependencies replaced; an integration test runs several real components together (here HTTP to SQL Server).
2. **Arrange-Act-Assert?** Prepare inputs and doubles; call the one thing under test; check the result.
3. **Why mock a repository?** So the test is fast, needs no SQL Server, is deterministic, can force failures, and can verify the call that must (or must not) happen.
4. **Why not test every implementation detail?** Tests tied to *how* the code works break on every refactoring without finding bugs. Test behaviour: results, status codes, important side effects.
5. **What does `WebApplicationFactory` help with?** It starts the real application in memory so tests send real HTTP requests through the whole pipeline, with configuration and services you can override.
6. **How would you test `[Authorize]`?** Call the endpoint without a token (401), with an invalid or expired token (401), with a valid token but without the permission (403), and with the right permission (success). It is middleware, so only an integration test sees it.
7. **Why can an in-memory database differ from SQL Server?** It is a different engine: no real SQL translation, constraints, `rowversion`, transactions or collations, so tests can pass while production fails (or the reverse).

## Common mistakes (slide 22), and where this project avoids them

| Mistake | Here |
|---------|------|
| Testing implementation details | assertions on results and status codes; `Verify` only for calls that are part of the behaviour |
| One huge test | one behaviour per test; long scenarios are split |
| Order-dependent tests | mutating tests create their own data |
| Real production data | dedicated, recreated test database; name guard |
| "Works only on my machine" | no hard-coded machine names: `TASKMASTER_TEST_DB`, `Testing` environment |
| Mocking everything | `SecurityComponentTests` use real objects |
| Skipping integration tests for critical flows | login, 401/403, CRUD and CORS are covered |

## Known limits

* `EnsureCreated` builds the schema from the model. A migration that is wrong would **not** be noticed. A stricter variant: run `MigrateAsync()` in the fixture.
* Integration tests share one database and one application; they are written not to interfere, but do not add tests that count *all* rows or delete seeded rows.
* The Kestrel body-size limit (100 KB) is not testable with the in-memory test server.
* `LocalDB` exists on Windows only; elsewhere use Docker and `TASKMASTER_TEST_DB`.
* xUnit v2 (2.9.x) is used because Moq and the course material are written for it; xUnit v3 changes the package names and the runner.
* Moq 4.20.0 to 4.20.1 shipped a controversial analyzer; 4.20.2+ removed it (the version used here is later). NSubstitute is an alternative with the same ideas.

## Deck notes

* The title slide says "Week 3 SQL Server & EF Core" and also "Week 4: Security, Testing & Demo".
* Slides 8, 10 and 18 label C# code "[JSON Payload]"; slide 6 is a terminal slide labelled "[CLI / Terminal]" but ends with "// Execute in project / Program.cs".
* Slide 17 ("Integration Test Example") has no content; slide 18 holds the example.
* Slide 12 constructs `new TaskService(repository.Object)` with one argument; in this project `TaskService` has three dependencies (`ITaskRepository`, `IUserRepository`, `ICurrentUser`).
* Slide 16's `IClassFixture<WebApplicationFactory<Program>>` runs in the Development environment by default; see "Integration tests" above for why this project does not.
* Slide 6 references `TaskApi.csproj`; here the project is `TaskMaster.Api.Session15.csproj`.

## Not verified yet

* `dotnet build` and `dotnet test`: no test has been executed. Most likely first-run problems: a missing `using`, or an assertion that disagrees with actual behaviour (for example the exact `Location` header casing, or `Cache-Control` formatting).
* Package versions: `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.0, `Moq` 4.20.72, `Microsoft.AspNetCore.Mvc.Testing` 10.0.0, `coverlet.collector` 6.0.4.
* That configuration overrides reach `Program.cs` in time (the environment-variable approach should guarantee it; if tests start against the wrong database the name guard throws instead of deleting).
* The 409 test depends on the Session 12 repository setting the original `RowVersion`, which the code does.
* `scripts/check-test-matrix.py` **was** run: it found 94 test methods and every name in the matrix exists.
