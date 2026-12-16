# Trainer review questions (slide 28), answered for this project

**1. Walk through one request from Angular to SQL Server** (`DELETE /api/tasks/5`).
`TaskApiService` calls the URL; the `authInterceptor` adds `Authorization: Bearer <jwt>`. The browser has already sent an
`OPTIONS` preflight, answered by the CORS middleware. The pipeline runs request-context (trace id) -> security headers ->
exception handling -> HTTPS -> CORS -> rate limiter -> **authentication** (JWT validated, claims become the user) -> **authorization**
(policy `CanDeleteTask`) -> `TasksController.Delete` -> `TaskService.DeleteAsync` -> `ITaskRepository` -> EF Core -> `DELETE` in
SQL Server -> `204`. A failure at any step becomes `problem+json` with the same `traceId`.

**2. Where is authentication performed?**
In the ASP.NET Core authentication middleware (`AddJwtBearer`, `UseAuthentication()` in `Program.cs`), before any controller
runs. The login endpoint only *issues* tokens (`AuthService`, `JwtTokenService`).

**3. Where is authorization enforced?**
Two places, both on the server: declaratively by `[Authorize]` and the policy `CanDeleteTask` (checked by the authorization
middleware), and in `TaskService` for the rules that depend on the data (a normal user may change only their own task; only
`tasks.update.any` may reassign). The Angular client may hide a button; it never decides.

**4. Where does validation happen?**
Three levels: (1) the route (`{id:int}`) and model binding; (2) DTO attributes (`[Required]`, `[MaxLength]`, `[EnumDataType]`,
`[Range]`) answered with 400 before the action runs; (3) business rules in the service (due date not in the past, completed
cannot return to Pending, the owner must exist), surfaced as 400/403/409 through the one error contract.

**5. Where is the `DbContext` used?**
Only in `Infrastructure`: the repositories and the unit of work (plus the seeder and the health check). Scoped per request. No
controller and no service touches it (`ArchitectureRulesTests`).

**6. Why are DTOs useful?**
They are the contract. A client cannot send `CreatedByUserId` or `UpdatedAt` because the request type has no such property, and a
response cannot leak a password hash or a navigation property. The table can change without silently changing the API.

**7. How would you diagnose a production 500?**
Take the `traceId` from the response, find that request in the JSON log (the exception is logged with it), identify the layer, check
`/health/ready` and recent changes, reproduce with a failing test, fix the smallest layer, deploy, smoke test.
(`docs/debugging-playbook.md`.)

**8. How would you improve this application for larger traffic?**
Measure first (latency per endpoint, SQL timings). Then, in order of usual payoff: check the queries and indexes behind the slow
endpoints; keep paging strict; cache read-heavy, rarely changing lists; run several stateless API instances behind a load balancer
(move the rate limiter to the edge or a shared store, because it is per instance today); scale or replicate SQL Server; move slow
side effects to a queue. Do not add any of it without a measurement that asks for it.
