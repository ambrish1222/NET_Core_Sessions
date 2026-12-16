# Final demo guide (Session 20, slides 3-9)

## What you built (slide 3)

Angular frontend | ASP.NET Core Web API | SQL Server | EF Core persistence | JWT authentication | authorization policies and roles |
task CRUD | validation | global exception handling | structured logging | unit and integration tests | Swagger/OpenAPI and Postman.

## Before you start

```bash
python3 scripts/final-check.py --run --live http://localhost:5080     # the 13-item checklist of slide 18
```

Everything must be PASS (the few MANUAL items are the ones a person confirms: the Angular app in a browser). Demo users:
`asha` Admin `Admin@123`, `rohan` Manager `Manager@123`, `meera` User `User@1234` (seeded in Development, or in Staging with `Seed__Enabled=true`).
If anything fails, `docs/debugging-playbook.md` is the first place to look, then `docs/deployment.md`.

## The 12 steps (slide 4), with the "why" (slide 5)

**The rule (slide 5):** do not only click. For each important decision say *what you implemented, why this way, what problem it
solves, what alternative you considered, what you would improve in production.* The decision log below is your cheat sheet.

| # | Step | Do | Name this decision |
|---|------|----|--------------------|
| 1 | Introduce the problem | One sentence: a team needs one shared, secured task list | Why an API at all: rules live on the server, any client can use them |
| 2 | Explain the architecture | Draw the layers (below) | Layered design, one direction of dependencies |
| 3 | Show the database | SSMS or `scripts/verify-db-state.sql`: `Users`, `Tasks`, `__EFMigrationsHistory` | FK, index `(Status, DueDate)`, `RowVersion`, migrations |
| 4 | Start the API and the frontend | `dotnet run --launch-profile http`; `ng serve` | Configuration per environment, no secret in Git |
| 5 | Log in | Swagger `POST /api/auth/login` as `meera`, **Authorize** | JWT, claims, short lifetime |
| 6 | Create a task | `POST /api/tasks` -> 201 + `Location` | DTOs, server-controlled fields (`Status`, `CreatedBy`) |
| 7 | View / filter tasks | `GET /api/tasks?status=Pending&sortBy=DueDate&pageSize=5` | `AsNoTracking`, projection, paging capped at 50 |
| 8 | Update a task | `PUT` -> 204; resend the old `rowVersion` -> 409 | Optimistic concurrency |
| 9 | Delete with authorization | As `asha`: `DELETE` -> 204 | Policy on a permission, roles configured not hard-coded |
| 10 | Unauthorized / forbidden | No token -> 401; `meera` `DELETE` -> 403 | Authentication vs authorization |
| 11 | Show tests | See "Testing demonstration" | Unit vs integration, what is mocked |
| 12 | Swagger / Postman | Swagger schemas and padlocks; Postman Collection Runner | The contract is generated from the code and checked from outside |

## Architecture presentation (slide 6)

```
Angular                 -> HTTP (JSON, Bearer token)
API: routing/controllers -> thin: bind, call a service, return a status code
Authentication          -> identity: who is calling (JWT validated by middleware)
Authorization           -> permissions: policy CanDeleteTask, ownership rule
Application/service     -> business rules (due date, state transitions, "owner exists")
Persistence             -> EF Core repositories, DbContext, migrations
Database                -> SQL Server (FK, index, rowversion)
Cross-cutting           -> logging (trace id), exception handling (problem+json), validation
```

Point at the folders `Api/`, `Application/`, `Infrastructure/`, `Domain/` and at `ArchitectureRulesTests`, which fails the build when a
layer reaches the wrong way.

## Security demonstration (slide 7)

| Show | Say |
|------|-----|
| Login, copy the `accessToken`, paste into jwt.io | A JWT is signed, not encrypted: never put secrets in it. It carries `sub`, `role`, permissions, `exp` |
| `GET /api/tasks` with the token -> 200 | Protected endpoint called with the token |
| The same without a token -> **401** (`problem+json`) | Not authenticated |
| `DELETE` as `meera` -> **403** | Authenticated, not permitted |
| **How the API validates the JWT** (`Program.cs`, `AddJwtBearer`) | Issuer, audience, signature (HS256 key), lifetime; zero clock skew; algorithm pinned |
| **Where authorization is enforced** | `[Authorize(Policy = ...)]` on the endpoint; ownership rules in `TaskService` |
| **Where secrets are stored** | Development: user secrets. Servers: environment variables from a secret store (`Jwt__SigningKey`, `ConnectionStrings__Default`). Never in Git; `EnvironmentConfigurationFilesTests` and the start-up validator enforce it |

## Testing demonstration (slide 8)

1. `./scripts/run-tests.sh unit` (seconds, no database), then the full `dotnet test`.
2. Open `TaskServiceTests.GetById_ReturnsTask_WhenTaskExists`: **Arrange** (a fake repository returns a task), **Act** (call the service), **Assert** (id, title, status).
3. Say what is mocked: `ITaskRepository`, `IUserRepository`, `ICurrentUser`, the logger: the service is tested alone, fast, with no SQL Server.
4. Open an integration test (`TasksApiTests`): the real pipeline (authentication, authorization, validation, EF Core) against a real test database through `WebApplicationFactory`.
5. Scenarios covered: success, 404, validation failure, 401 (no/expired/garbage token), 403 per role, concurrency conflict, the error contract.
6. **A negative scenario, live:** run `GetById_ReturnsNull_WhenTaskDoesNotExist` or break a rule on purpose (for example send a 201-character title) and show the 400.

## Decision log (fill the last column in your own words before the demo)

| Decision | What / why | Problem it solves | Alternative considered | Production improvement |
|----------|-----------|-------------------|------------------------|------------------------|
| Layered architecture | Controllers thin, rules in services, EF Core only in Infrastructure | Changes to storage or HTTP do not ripple through the rules; services are testable alone | Everything in controllers (fast to write, impossible to test) | Split into separate projects so the compiler enforces the direction |
| DTOs, never entities | Request/response types are the contract | Over-posting (`CreatedByUserId`), leaking navigation properties or hashes | Return the entity | Versioned contracts; mapping library only if the mapping grows |
| JWT bearer authentication | Stateless, one signed token per login, validated on every call | No server session; any API instance can validate | Cookie sessions | Refresh tokens, key rotation, asymmetric keys |
| Permissions in configuration | Policy asks for `tasks.delete`; roles map to permissions in `appsettings` | Business changes "who may delete" without a code change | `[Authorize(Roles = "Admin")]` everywhere | A database-backed permission store with an admin UI |
| EF Core read paths | `AsNoTracking`, projection to DTOs, page size capped | Memory, speed, no unbounded result sets | Load entities and map in memory | Check generated SQL on the slow endpoints; keyset paging |
| One error contract | Global handler, `problem+json`, `traceId`, safe 500 | Clients handle one shape; no stack traces leak; support can find the log line | try/catch in each action | Alerting on 5xx rate; OpenTelemetry traces |
| Optimistic concurrency | `RowVersion`, 409 on conflict | Two users editing the same task do not silently overwrite each other | Last write wins; pessimistic locks | Show the user a merge screen in Angular |
| Configuration and secrets | Environment variables, start-up validation, tests on the committed files | A wrong or missing secret fails at start with one message, not on the first request | Secrets in `appsettings.json` | A real secret store, rotation, managed identity for the database |
