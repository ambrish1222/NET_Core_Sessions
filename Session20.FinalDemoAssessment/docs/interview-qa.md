# Technical questions with model answers (Session 20, slides 14-17)

Each answer is short enough to say in 30 seconds and ends with where it lives in this project ("Here:").

## C# (slide 14)

**1. What is dependency injection?**
A class asks for what it needs (usually as interfaces) in its constructor instead of creating it; a container supplies it. That
makes classes replaceable and testable. Here: `TaskService` takes `ITaskRepository`, `IUserRepository`, `ICurrentUser` and
`ILogger`; `Program.cs` registers them; `TaskServiceTests` passes mocks.

**2. `IEnumerable<T>` vs `IQueryable<T>`?**
`IEnumerable<T>` runs in memory (LINQ to Objects, delegates). `IQueryable<T>` carries an expression tree that a provider (EF Core)
translates to SQL, so filtering and paging happen in the database. Calling `ToList()` too early turns the rest into in-memory work. Here:
`TaskRepository.GetPagedAsync` composes `Where`, `OrderBy`, `Skip`, `Take` on an `IQueryable`, then projects with an `Expression`.

**3. What is `async`/`await`?**
A method that awaits releases its thread while an I/O operation (SQL, HTTP) is pending, and resumes when it finishes: the server handles
more requests with the same threads. It is about waiting, not about faster code. Never block on `.Result`/`.Wait()`.
Here: every service and repository method is `async Task<...>`.

**4. Why use `CancellationToken`?**
To stop work nobody is waiting for: when the client disconnects, ASP.NET Core cancels the token, and EF Core cancels the SQL command.
Here: controller actions take it and pass it down through the service to EF Core.

**5. What is an interface?**
A contract of members without implementation. Callers depend on the contract, so the implementation can change (a real repository in
production, a mock in a test). Here: `ITaskService`, `ITaskRepository`, `ITokenService`, `IPasswordHasher`.

**6. Reference type vs value type?**
A value type (`int`, `DateTime`, `struct`, `enum`) holds its data and is copied on assignment; a reference type (`class`, `string`,
arrays, `record`) holds a reference to an object on the heap, so copies share it. Here: `TaskItem` is a class (EF Core tracks the one
instance); `DateTime?`, `int?` are value types made nullable.

**7. Why use nullable reference types?**
The compiler warns where a `null` can reach code that does not expect it, turning many `NullReferenceException`s into build-time
warnings and making "may be missing" part of the signature. Here: `TaskResponse?` means "not found" and the controller returns 404.

**8. What is exception handling?**
Handling failures you can recover from close to where they happen, and letting the rest propagate to one central place. Do not
swallow exceptions; do not use them for normal flow. Here: expected failures are domain exceptions mapped to 400/403/409; unexpected
ones reach the global handler and become a safe 500 with a trace id.

## ASP.NET Core (slide 15)

**1. What is middleware?**
A component in the request pipeline that can act before and after the next one, or short-circuit. The order is the behaviour.
Here: trace id -> security headers -> exception handling -> HTTPS -> CORS -> rate limiter -> authentication -> authorization -> endpoint.

**2. Authentication vs authorization?**
Authentication establishes who the caller is (token validated, claims read); authorization decides what they may do. Failures: 401 and 403.
Here: `AddJwtBearer`; policy `CanDeleteTask`.

**3. What is a JWT?**
A signed, base64-encoded token with three parts (header, payload claims, signature). The API verifies the signature, issuer, audience and
expiry on each request, so it needs no session store. It is signed, not encrypted: do not put secrets in it. Here: `JwtTokenService`.

**4. What is CORS?**
A browser rule: a page may call an API on another origin (scheme + host + port) only if the API says so in response headers; for non-simple
requests the browser first sends an `OPTIONS` preflight. It protects users in browsers, not the API from other clients. Here: `WithOrigins(...)` from `Cors:AllowedOrigins`.

**5. What is model validation?**
Checking the incoming data against rules (`[Required]`, `[MaxLength]`, `[Range]`, enum checks) before the action runs; `[ApiController]`
answers 400 automatically. Business rules that need data (does the user exist?) belong in the service. Here: `TaskDtos.cs`, `TaskService`.

**6. What is a DTO?**
A data transfer object: a type shaped for the API contract, separate from the entity. It prevents over-posting and leaking internals and
lets the database evolve independently. Here: `CreateTaskRequest`, `TaskResponse`.

**7. What is a dependency injection lifetime?**
How long an instance lives: **transient** (new each time), **scoped** (one per request), **singleton** (one for the application). Never inject a
shorter-lived service into a longer-lived one. Here: `TaskDbContext`, repositories and services are scoped; the JWT settings and options are singletons.

**8. What is `ProblemDetails`?**
The standard (RFC 9457/7807) JSON error format: `type`, `title`, `status`, `detail`, plus extensions (`errors`, `traceId`), served as
`application/problem+json`. One shape for every error. Here: `ErrorResponder`.

## EF Core and SQL (slide 16)

**1. What is `DbContext`?**
The unit of work and the model: it holds the `DbSet`s, tracks entity changes and turns `SaveChanges` into SQL in one transaction. Short-lived (scoped per request); not thread-safe.
Here: `TaskDbContext` in `Infrastructure/Data`.

**2. What is a migration?**
A versioned C# file describing a schema change (`Up`/`Down`); applied migrations are recorded in `__EFMigrationsHistory`. Committed to Git, they make the schema reproducible.
Here: `dotnet ef migrations add`, `scripts/apply-migrations.sh`.

**3. Tracking vs `AsNoTracking`?**
Tracking keeps a snapshot of each loaded entity so `SaveChanges` can detect changes. For read-only queries it is wasted memory and CPU, so use `AsNoTracking()`.
Here: reads use it; `UpdateAsync`/`DeleteAsync` load tracked rows on purpose.

**4. Why use indexes?**
They let the database find rows without scanning the table, at the price of slower writes and more storage. Index what you filter and sort on.
Here: `(Status, DueDate)` serves "filter by status, sort by due date"; `Users.Username` is unique.

**5. What is a foreign key?**
A column that must match a key in another table, enforcing referential integrity and defining the delete behaviour. Here: `Tasks.UserId` -> `Users.Id`, `OnDelete(SetNull)`.

**6. What causes an N+1 query problem?**
One query for a list, then one more per row, usually from lazy loading or a query inside a loop. Fix: project to what you need, `Include`, or one batched query.
Here: list queries project to DTOs in SQL, so no per-row follow-up.

**7. Why is pagination important?**
It bounds memory, response size and database work, and keeps latency predictable. Always with a stable order (`ThenBy(Id)`) so pages do not repeat rows.
Here: `PageSize` 1-50.

**8. How would you investigate a slow query?**
Reproduce with real parameters; log the generated SQL (`Microsoft.EntityFrameworkCore.Database.Command`); read the execution plan; look for scans, missing indexes,
unneeded columns (use projection), row counts; change one thing; measure again. Do not guess.

## Security and testing (slide 17)

**1. 401 vs 403?**
401: the caller is not authenticated (no or invalid token). 403: authenticated, but not allowed. Here: no token vs `meera` deleting.

**2. Role vs policy?**
A role is a label on a user (`Admin`). A policy is a named rule that can check roles, claims, permissions or data. Policies keep the intent
(`CanDeleteTask`) in code and the mapping (who has it) in configuration. Here: `Security:RolePermissions`.

**3. Where should secrets be stored?**
Outside the repository: user secrets in development, environment variables from a secret store (Key Vault, platform secrets) on servers; rotate them.
Here: `Jwt__SigningKey`, `ConnectionStrings__Default`; the start-up validator refuses placeholders.

**4. Why should tokens not be logged?**
Logs are widely readable and long-lived; anyone with a valid token can act as that user until it expires. Log ids and outcomes, never tokens, passwords or full connection strings.
Here: `ServiceLoggingTests` and `ErrorResponderTests` assert that secrets do not appear.

**5. Unit vs integration test?**
A unit test checks one class with its dependencies replaced (fast, no I/O). An integration test runs several real parts together (HTTP pipeline, authentication, EF Core, a database)
and finds wiring mistakes. Here: `TaskServiceTests` vs `TasksApiTests`.

**6. What is mocking?**
Replacing a dependency with a controllable fake so the test decides what it returns and can verify how it was called. Here: Moq for `ITaskRepository`, `ICurrentUser`.

**7. What is Arrange-Act-Assert?**
Structure each test in three blocks: set up the data and fakes, perform the one action, check the result. It keeps tests readable and focused on one behaviour.

**8. How would you test authorization?**
Test both sides: the allowed caller succeeds and the denied caller gets 403, plus the unauthenticated caller gets 401, at the API level (real policies), and unit-test the rules that
live in the service (ownership). Here: `AuthorizationMatrixTests`, `AuthenticationTests`, `TaskServiceTests`.
