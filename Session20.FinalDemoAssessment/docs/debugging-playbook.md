# Debugging playbook (slides 20-24)

## The workflow (slide 20)

1. **Reproduce** the problem with the smallest request: Swagger, Postman or `curl`.
2. **Identify the failing layer**: client (Angular), transport (CORS, TLS), API pipeline (authentication, authorization, validation), service (business rule), persistence (EF Core, SQL Server).
3. **Read the exception and the log.** Every response has `X-Trace-Id` and every `problem+json` body has `traceId`. Search the log for that value: the one request's whole story, in order.
4. **Check the request and the response**: URL, method, headers (`Authorization`, `Origin`, `Content-Type`), body, status code.
5. **Check the database state** if relevant: `scripts/verify-db-state.sql`.
6. **Fix the smallest correct layer.** A 403 is not fixed in Angular, a wrong rule is not fixed in the controller.
7. **Add or update a test** that fails without the fix.
8. **Re-run the complete relevant test set** (`./scripts/run-tests.sh`), not only the new test.

## Quick triage by status code

| You see | Meaning | First question |
|---------|---------|----------------|
| status `0` / "blocked by CORS" in the browser | The browser refused; the API may never have seen the call | Is the page's origin exactly in `Cors:AllowedOrigins`? |
| 400 + `errors` | Input rejected | Which field does `errors` name? |
| **401** | Not authenticated | Is there a valid, unexpired token in the `Authorization` header? |
| **403** | Authenticated, not allowed | Which role/permission does this endpoint need, which does the user have? |
| 404 | Resource or route missing | Right id? Right URL (`/api/tasks`, not `/api/task`)? |
| 409 | Stale `rowVersion` | GET the task again and resend with the new value |
| 429 | Login limit (5 per minute) | Wait a minute |
| 500 | Our bug or the database | Take the `traceId` to the log |

## Failure 1: 401 (slide 21)

| Check | How, in this project |
|-------|----------------------|
| Does the `Authorization` header exist? | Network tab or Postman console. Swagger sends it only after **Authorize** |
| Is the format `Bearer <token>`? | Swagger **Authorize** wants the token *without* the word Bearer (it adds it); Postman's Bearer type does the same; hand-written headers need `Bearer ` |
| Issuer / audience / signing key | The token's `iss` and `aud` must equal `Jwt:Issuer` and `Jwt:Audience`; the key that signed it must be the key the API now holds. A restart with a different `Jwt__SigningKey`, or a token from another environment, is 401. Paste the token into jwt.io to read `iss`, `aud`, `exp` (the payload is not secret) |
| Expiration | Lifetime is 15 minutes with no clock skew: log in again |
| Middleware configuration | Order matters: `UseAuthentication()` before `UseAuthorization()`, both before the endpoints (`Program.cs`) |

Tests that pin each case: `AuthenticationTests` (no token, garbage, expired, wrong audience, wrong key).

## Failure 2: 403 (slide 22)

Authentication succeeded; authorization failed. Check, in this order:

1. **The user's role and permissions**: `GET /api/auth/me`. `meera` is a `User`; only `Admin` holds `tasks.delete`.
2. **The policy**: `Policies.CanDeleteTask` requires the permission claim; the role-to-permission map is `Security:RolePermissions` in configuration.
3. **The endpoint's `[Authorize]`**: `TasksController` (`[Authorize]`) plus `[Authorize(Policy = Policies.CanDeleteTask)]` on DELETE.
4. **The service's ownership rule**: a normal user may change only their own tasks (`ForbiddenException` -> 403).

**Never "fix" a 403 by removing `[Authorize]` or widening a policy to get a green demo.** Either the user should have the permission (change the configuration, with the tests that go with it) or the 403 is the correct answer.

## Failure 3: CORS (slide 23)

| Check | Detail |
|-------|--------|
| The exact frontend origin | Scheme, host **and port**: `http://localhost:4200` is not `http://127.0.0.1:4200` and not `https://localhost:4200`. No trailing slash, no path |
| Required headers and methods | The API allows `Authorization`, `Content-Type`; methods GET, POST, PUT, DELETE. A browser sends an `OPTIONS` preflight first: it must answer 204 with `Access-Control-Allow-Origin` |
| Middleware order | `UseCors` after routing/HTTPS and **before** authentication, so a preflight (which carries no token) is not answered with 401 |
| Do not use unrestricted CORS as a workaround | `AllowAnyOrigin` hides the mistake and opens the API to every website. `EnvironmentConfigurationFilesTests` forbids `*` |

Reproduce outside the browser: `./scripts/smoke-test.sh http://localhost:5080 --demo` prints whether the preflight allows your origin and refuses an unknown one. Fix by setting `Cors__AllowedOrigins__0` to the exact origin.

## Failure 4: database (slide 24)

| Check | How |
|-------|-----|
| Connection string | `ConnectionStrings:Default` (user secrets, or `ConnectionStrings__Default`) |
| SQL Server available | `docker compose ps` shows `healthy`; `GET /health/ready` is 200 (503 = the API cannot reach it) |
| Database name | `Database=TaskMasterDb` exists? Tests use `TaskMasterDbTests` and refuse names without "Test" |
| Migrations | log says `Invalid object name 'Tasks'` -> `dotnet ef database update` (or `./scripts/apply-migrations.sh`); the new columns of this session need the `CapstoneTaskFields` migration |
| Permissions | The SQL login needs read/write on the tables; creating tables needs more (use the migration bundle with a deployment login) |
| Slow query | Turn on `Microsoft.EntityFrameworkCore.Database.Command: Information` in the log to see the generated SQL, then check the plan and the index `(Status, DueDate)` |

## Diagnosing a production 500 (trainer question 7)

1. The client reports the `traceId` (it is in the response body and the `X-Trace-Id` header).
2. Search the structured (JSON) log for that id: the scope `{TraceId}` is on every entry, including the logged exception with its stack trace. The response itself never contained the details.
3. Identify the layer from the stack trace and the category of the log entry (`...TaskService`, `...TaskRepository`, `Microsoft.EntityFrameworkCore`).
4. Check `/health/ready` and the database. Check what changed (deployment, configuration, migration).
5. Reproduce locally with the same payload; write the failing test; fix the smallest layer; deploy; run the smoke test.
