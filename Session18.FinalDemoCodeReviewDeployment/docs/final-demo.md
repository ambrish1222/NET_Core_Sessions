# Final demo guide (slides 5, 6, 17, 18, 19)

A 10-minute demo (the homework asks for exactly that). Rehearse it once against the **Staging-like docker compose**
setup, then run it for real from Development or your Test/UAT server.

## Before you start: preparation (slide 5)

| # | Do | Check |
|---|----|-------|
| 1 | Start SQL Server (`docker compose up -d sqlserver` or LocalDB) | `docker compose ps` shows `healthy` |
| 2 | Apply migrations | `dotnet ef database update --project src/TaskMaster.Api.Session18` (or `./scripts/apply-migrations.sh`) |
| 3 | Start the API (`dotnet run --launch-profile http`) | The log line "Starting TaskMaster API. Environment: ..." and no "Configuration warning" you did not expect |
| 4 | Verify configuration | `GET /health/ready` = `Healthy` |
| 5 | Open Swagger UI | http://localhost:5080/swagger |
| 6 | Start Angular (`ng serve`) or open `cors-demo/index.html` via `python3 -m http.server 4200` | The page lists tasks |
| 7 | Frontend reaches the API | Browser Network tab: an `OPTIONS` preflight, then `200`, no red CORS error |
| 8 | Log in and obtain a token | Swagger **Authorize** accepts it; `GET /api/auth/me` answers |
| 9 | Protected endpoints work | `GET /api/tasks` = 200 with the token, 401 without |
| 10 | Keep a backup demo dataset | Demo users and tasks are seeded when `Seed:Enabled=true` (Development, Staging) and the Users table is empty. To reset: drop the database, apply migrations, start the API again. `./scripts/smoke-test.sh http://localhost:5080 --demo` runs steps 4-9 for you |

Demo users (published on purpose, never present in production): `asha` Admin / `Admin@123`, `rohan` Manager / `Manager@123`, `meera` User / `User@1234`.

## The 12 steps (slide 6)

| # | Step | Show | Say |
|---|------|------|-----|
| 1 | Problem and solution | Slide or README intro | A team needs one shared, secured task list; the API owns the rules, Angular only displays |
| 2 | Architecture | README diagram; `src/` folders | Angular -> HTTPS -> ASP.NET Core -> authentication/authorization -> controller -> service -> repository -> EF Core -> SQL Server |
| 3 | Database tables | `scripts/verify-db-state.sql` or SSMS: `Users`, `Tasks`, `__EFMigrationsHistory` | Foreign key `Tasks.UserId`, composite index `(Status, DueDate)`, `RowVersion` for concurrent edits |
| 4 | Login | Swagger: `POST /api/auth/login` as `meera`, **Authorize** | Authentication = who you are; the JWT carries `sub`, `role`, permissions; 15 minute lifetime |
| 5 | Create a task | `POST /api/tasks` -> 201 + `Location` | DTO in, DTO out; the server sets `Status = Pending`; title length and due date validated |
| 6 | List and filter | `GET /api/tasks?status=Pending&sortBy=DueDate&pageSize=5` | Filtering, sorting and paging happen in SQL; `pageSize` is capped at 50; `AsNoTracking` because it is read-only |
| 7 | Update | `PUT /api/tasks/{id}` -> 204; repeat with the old `rowVersion` -> 409 | Optimistic concurrency: nobody silently overwrites someone else's change |
| 8 | Delete | As `asha`: `DELETE` -> 204, `GET` -> 404 | Deleting needs the `tasks.delete` permission, which is configuration (`Security:RolePermissions`) |
| 9 | Authorization failure | No token -> **401**; `meera` deleting -> **403** (both `application/problem+json` with a `traceId`) | 401 = not authenticated, 403 = authenticated but not allowed |
| 10 | Automated tests | `./scripts/run-tests.sh unit`, then the full run | Unit tests for rules; integration tests through the real pipeline, including 401/403 and negative cases |
| 11 | Swagger / Postman | Swagger schemas and padlocks; Postman Collection Runner (folders 0-3), then folder 4 | The contract is generated from the code; the collection checks it from outside |
| 12 | Design decisions | `docs/code-review.md`, "Findings at a glance" | What you chose, what you accepted (finding 7: shared board), what you would do next |

## Final demo checklist (slide 19)

- [ ] Solution builds (`dotnet build`)
- [ ] `dotnet test` passes (`./scripts/run-tests.sh`; integration tests are *skipped*, not green, if SQL Server is unreachable: read the summary)
- [ ] Database is available (`/health/ready`)
- [ ] API starts successfully (no startup error, warnings understood)
- [ ] Authentication works (login returns a token)
- [ ] Authorization works (401 without a token, 403 for `meera` on DELETE)
- [ ] CRUD works (steps 5-8)
- [ ] Validation works (empty title -> 400 with field errors)
- [ ] Error handling works (`GET /debug/fail` in Development (needs `Diagnostics:EnableFailureEndpoints`): a safe 500 with a `traceId` and no secret in the body)
- [ ] Logs are useful (one line per request, same `traceId` as the response header)
- [ ] Angular integration works (task list loads; a 403 shows "not allowed", not a logout)
- [ ] Swagger/Postman ready (`./scripts/run-postman.sh local`)

## Common demo failures (slide 18)

| Failure | What you see | Cause | Fix / prevention |
|---------|--------------|-------|------------------|
| Wrong API URL | Network tab: `ERR_CONNECTION_REFUSED` or `404` on every call | Angular `environment.apiUrl` or Postman `baseUrl` points elsewhere | One URL per environment file (`angular-client/src/environments/`, `postman/*.json`); check it before you start |
| CORS mismatch | Console: "blocked by CORS policy", status `0` in the error handler | The page's origin is not in `Cors:AllowedOrigins` (port! `localhost:4200` is not `127.0.0.1:4200`) | `Cors__AllowedOrigins__0=http://localhost:4200`; `./scripts/smoke-test.sh <url> --demo` checks the preflight |
| Database unavailable | `/health/ready` = 503; login returns 500 with a `traceId` | SQL Server stopped, wrong connection string, firewall | `docker compose ps`; read the log line with that `traceId` |
| Missing environment variable | API exits at start with "The Production/Staging configuration is not valid: ..." listing each missing value | `Jwt__SigningKey`, `ConnectionStrings__Default` or `Cors__AllowedOrigins__0` not set | Fix what the message lists; keep a `.env` (from `.env.example`) |
| Expired or invalid JWT | 401 on calls that worked a minute ago | Tokens live 15 minutes; the signing key changed after a restart or between environments | Log in again; keep one key per environment |
| Migration not applied | Login 500; log shows "Invalid object name 'Users'" | Database exists but the schema is behind | `./scripts/apply-migrations.sh` or `dotnet ef database update` |
| Swagger not available | `/swagger` = 404 | `OpenApi:Enabled=false` (the default outside Development/Staging) | Demo from Development or Staging, or enable it deliberately and know why |
| Frontend on the wrong environment | Data differs from Swagger | Angular built with the wrong configuration | In the Network tab, read the request URL of the first call before you start |
| Demo data was deleted | Empty lists, login fails | Database recreated without seeding | Seeding runs only when the Users table is empty and `Seed:Enabled=true`; recreate the database and restart |
| Uncommitted local changes required | "Works on my machine" | A needed file is not in Git | `git status` must be clean; clone into a new folder and run the README steps once |
| Login blocked | 429 on login | More than 5 logins in a minute | Wait a minute; the smoke test uses 2, the whole Postman collection 6 |
