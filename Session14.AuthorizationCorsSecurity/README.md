# TaskMaster.Api: Session 14 Project

**Authorization, Policies, CORS & API Security** (Week 4, Session 14). The Session 13 API (JWT login) is now **hardened**: roles are mapped to *permissions*, endpoints are protected by *named policies*, a browser frontend is allowed through *CORS* for one origin only, and the API gets HTTPS/HSTS, security headers, rate limiting, input validation and a request-size limit.

```
Authentication  =  who are you?            -> 401 if the token is missing or invalid     (Session 13)
Authorization   =  may you do THIS?        -> 403 if the answer is no                    (slides 3-10)

role (Admin) --config--> permissions (tasks.delete, ...) --claims in the JWT--> policy "CanDeleteTask" --> [Authorize(Policy = ...)]
```

> **Honest status:** the C# code in this project was written and syntax-checked, but **not compiled or run**, because the authoring environment had no .NET SDK. Package versions are unverified. If `dotnet build` shows an error, read it, it is probably a one-line fix. Everything in "Not verified yet" at the end has never been executed.

## Quick start

Requirements: .NET 10 SDK, SQL Server (LocalDB / Developer / `docker compose up -d`), `dotnet tool install --global dotnet-ef --version 10.0.0`.

```bash
# Mac/Linux/Docker only (Windows can use the default Windows-authentication connection string):
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession14;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"

dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run --launch-profile http          # http://localhost:5080
```

Demo users (seeded in Development only; published here, so demo data, **not secrets**):

| Username | Password | Role | Permissions in the token |
|----------|----------|------|--------------------------|
| `asha` | `Admin@123` | Admin | `tasks.delete`, `tasks.update.any`, `users.manage` |
| `rohan` | `Manager@123` | Manager | `tasks.update.any` |
| `meera` | `User@1234` | User | none |

Then: Swagger at `http://localhost:5080/swagger` (Development only), `TaskMaster.Api.http`, or `./scripts/security-smoke-test.sh`.

### HTTPS and the `https` profile (slide 14)

```bash
dotnet dev-certs https --trust
dotnet run --launch-profile https         # https://localhost:7191 (and http://localhost:5080 redirects to it)
```

With the `http` profile, `UseHttpsRedirection()` has no HTTPS port to redirect to, so it does nothing. `UseHsts()` is only active outside Development (browsers cache HSTS, which is unfriendly to `localhost`).

### Secrets (slide 15)

No secret is in `appsettings.json`. The signing key is not there at all:

```bash
dotnet user-secrets set "Jwt:Key" "<a long random value, at least 32 characters>"     # or env var Jwt__Key
```

Development has a throw-away key in `appsettings.Development.json` so the project runs on day one. The app refuses to start without a key of at least 32 characters.

## What changed since Session 13

| Area | Change |
|------|--------|
| Constants | `Roles`, **`Permissions`** (`tasks.delete`, `tasks.update.any`, `users.manage`), **`Policies`** (`AdminOnly`, `CanDeleteTask`, `CanManageUsers`), `SecurityPolicyNames` |
| Config | `Security:RolePermissions` (role -> permissions), `Security:DeletePolicyMode`, `Cors:AllowedOrigins`, `RateLimiting:*` |
| Token | `JwtTokenService` writes one `permission` claim per permission of the user's role; `/api/auth/me` shows them |
| Policies | `Program.cs`: `AddAuthorization` + `AddPolicy` (role-based *and* claim-based versions of `CanDeleteTask`) |
| Controllers | `DELETE /api/tasks/{id}` -> `Policies.CanDeleteTask`; `POST /api/users` -> `Policies.CanManageUsers`; transfer -> `Policies.AdminOnly`; login -> rate limited |
| `TaskService` | "may update any task" is now the *permission* `tasks.update.any`, not the role name |
| CORS | `Program.cs`: policy `Frontend`, exact origins from config, validated at startup |
| Hardening | HTTPS redirection + HSTS, `SecurityHeadersMiddleware`, rate limiter, 100 KB body limit, no `Server` header, Swagger only in Development, 500 responses carry only a `traceId` |
| Validation | username pattern and length; `[Range(1, int.MaxValue)]` on `userId`; 413 for oversized bodies |
| Tools | `scripts/security-review.py`, `scripts/security-smoke-test.sh`, `cors-demo/`, `docs/` |

## Slide map

| Slide | Topic | Where in the project |
|-------|-------|----------------------|
| 3 | Authentication vs authorization; 403 on `DELETE` | `ForbiddenException`, `ExceptionHandlingMiddleware`, smoke test |
| 4-5 | Role-based: `[Authorize(Roles = "Admin")]` | `AdminOnly` policy uses `RequireRole(Roles.Admin)`; `DeletePolicyMode = Role` |
| 6, 8 | What a policy is; using it by name | `Domain/Constants/Roles.cs` (`Policies`), `[Authorize(Policy = ...)]` in the controllers |
| 7 | Register a policy | `Program.cs`, `AddAuthorization` |
| 9-10 | Claims-based: `RequireClaim("permission", "tasks.delete")` | `Program.cs` (default `CanDeleteTask`), `JwtTokenService`, `ConfigPermissionCatalog` |
| 11-13 | CORS: what, basic config, what to avoid | `Program.cs` CORS section, `cors-demo/` |
| 14 | HTTPS | `UseHttpsRedirection`, `UseHsts`, `https` launch profile |
| 15 | Secrets and configuration | User Secrets, `Jwt:Key`, `.gitignore` |
| 16 | Security headers | `Api/Middleware/SecurityHeadersMiddleware.cs` |
| 17 | Rate limiting | `AddRateLimiter` in `Program.cs`, `[EnableRateLimiting]` on login |
| 18 | Input validation | DTO attributes, EF Core (no string-built SQL), Kestrel body limit |
| 19 | Security matrix | `docs/security-matrix.md` |
| 20 | Common mistakes | see the checklist below |
| 21 | Exercise 1: policies | solution below |
| 22 | Exercise 2: CORS | solution below, `cors-demo/` |
| 23 | Exercise 3: security review | `scripts/security-review.py`, `docs/security-review.md` |
| 24-26 | Quiz, homework, summary | below |

## Role vs permission vs policy

* **Role** = what kind of user (`Admin`, `Manager`, `User`). One value in the `role` claim.
* **Permission** = a specific thing they may do (`tasks.delete`). Many `permission` claims.
* **Policy** = a named rule an *endpoint* requires. The controller says `CanDeleteTask`; the policy decides whether that means a role or a claim.

Because the controller only knows the policy name, you can change the rule without touching it. Two experiments:

1. **Role vs claim (slide 7 vs slide 10).** In `appsettings.json` set `"DeletePolicyMode": "Role"`, restart, and `DELETE` works for Admin only. Set it back to `"Permission"`: now *anyone whose token has `tasks.delete`* may delete.
2. **Give Manager the delete permission by configuration only.** Add `"tasks.delete"` to `Security:RolePermissions:Manager`, restart, log in as `rohan` again (old tokens keep the old permissions until they expire). Rohan's `DELETE` now returns 204. No C# changed.

## Task API security matrix (slide 19)

Full table (generated from the code, plus rules in words): [`docs/security-matrix.md`](docs/security-matrix.md).

| Endpoint | Who |
|----------|-----|
| `POST /api/auth/login` | public, 5 attempts / minute / IP (then 429) |
| `GET /api/auth/me`, `GET /api/tasks`, `GET /api/tasks/{id}` | any authenticated user |
| `POST /api/tasks` | any authenticated user; for another owner needs `tasks.update.any` |
| `PUT /api/tasks/{id}` | the owner, or a holder of `tasks.update.any` |
| `DELETE /api/tasks/{id}` | permission `tasks.delete` (Admin by default) |
| `POST /api/users` | permission `users.manage` (Admin by default) |
| `POST /api/users/{a}/transfer-tasks/{b}` | Admin (`AdminOnly`) |
| `GET /api/users/{id}`, `/tasks` | any authenticated user |
| `GET /health/db` | public (up/down only) |

As slide 19 says, these are teaching examples: real rules come from requirements.

## Exercise solutions

### Exercise 1: policies (slide 21)

`Program.cs` creates `AdminOnly` and `CanDeleteTask` (and `CanManageUsers`); `TasksController.Delete` has `[Authorize(Policy = Policies.CanDeleteTask)]`. Test:

| Caller | `DELETE /api/tasks/{id}` |
|--------|--------------------------|
| no token | **401** |
| `meera` (User) | **403** |
| `rohan` (Manager) | **403** (he may edit any task, but not delete) |
| `asha` (Admin) | **204** (404 if the task is gone) |

401 = "I don't know who you are"; 403 = "I know you, and no".

### Exercise 2: CORS (slide 22)

* Angular development origin: `http://localhost:4200` (scheme + host + port, **no trailing slash, no path**). It is in `appsettings.Development.json`, not in code. Production origins go in `appsettings.Production.json` or the environment (`Cors__AllowedOrigins__0=https://app.example.com`).
* Only that origin is allowed; `*` or an origin with a path stops the app at startup with a clear message.
* Methods and headers are **named**, not "any": `GET, POST, PUT, DELETE` and `Authorization, Content-Type`. (Slide 12 shows `AllowAnyHeader()/AllowAnyMethod()`, which is fine as a first step, but Exercise 2 asks for "required methods and headers", so this project lists them.)
* No `AllowCredentials()`: bearer tokens are sent in a header by your own code, not as cookies.
* `UseCors` runs **before** `UseAuthentication`, because a preflight `OPTIONS` request carries no token.

Try it: `cors-demo/index.html`.

```bash
python3 -m http.server 4200 --directory cors-demo    # allowed origin: works
python3 -m http.server 4300 --directory cors-demo    # unapproved origin: the browser blocks the answer
```

On port 4300 open DevTools > Network: you see the preflight and no `Access-Control-Allow-Origin` header. The API *did* receive the request; CORS decides whether the **browser** lets the page read the response. `curl` ignores CORS completely, which is why it is not authentication.

**Angular snippet (not tested, no Angular project was available):**

```ts
// environment.development.ts
export const environment = { apiUrl: 'https://localhost:7191' };

// auth.interceptor.ts
import { HttpInterceptorFn } from '@angular/common/http';
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = sessionStorage.getItem('access_token');   // see the trade-off note below
  return next(token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req);
};
// app.config.ts:  provideHttpClient(withInterceptors([authInterceptor]))
```

Token storage in a browser is a trade-off (an XSS bug can read `sessionStorage`; cookies bring CSRF concerns). Today's demo page keeps the token in memory only.

### Exercise 3: security review (slide 23)

```bash
python3 scripts/security-review.py            # exit 0 = nothing to review
python3 scripts/security-review.py --markdown # just the endpoint table
```

It lists every endpoint with its authorization, scans for hard-coded secrets and token logging, and runs ten configuration checks. Findings and three suggested improvements: [`docs/security-review.md`](docs/security-review.md). The script is regex-based: it helps you look, it does not replace looking.

## Homework checklist (slide 25)

- [ ] At least two policies: `AdminOnly`, `CanDeleteTask`, `CanManageUsers` are in `Program.cs`. Add a fourth, for example `CanViewReports`.
- [ ] CORS configured for the Angular app (`Cors:AllowedOrigins`).
- [ ] No hard-coded secrets: run the review script; the only findings are the accepted, documented demo values.
- [ ] Every endpoint reviewed for missing authorization: see the matrix.
- [ ] Input validation added where needed (usernames, ids, lengths).
- [ ] Security rules documented per endpoint: `docs/security-matrix.md`.

## Quiz answers (slide 24)

1. **Role vs policy?** A role is a label on the user (Admin). A policy is a named rule on an endpoint; it can require a role, a claim, or custom logic.
2. **What is a claim?** A statement about the user inside the token (`sub`, `role`, `permission = tasks.delete`).
3. **What is CORS?** A browser mechanism: JavaScript from one origin may read responses from another origin only if the server says so in response headers.
4. **Is CORS authentication?** No. It never identifies anyone, and non-browser clients ignore it.
5. **Why HTTPS?** Tokens and passwords travel in every request; without TLS anyone on the network can read or change them.
6. **Where do secrets go?** User Secrets locally, environment variables or a vault (Key Vault etc.) in production, never in Git.
7. **Why avoid unrestricted CORS?** Any website a logged-in user visits could then make the browser call your API and read the answers. Allow only trusted origins.
8. **What does rate limiting protect against?** Brute-force password guessing, scraping and overload of expensive endpoints. It does not replace authentication.
9. **Why must the API enforce authorization?** Anyone can call the API without Angular (curl, Postman). Hiding a button is a convenience, not a control.

## Common mistakes (slide 20), and where this project avoids them

| Mistake | In this project |
|---------|-----------------|
| Trusting Angular to enforce authorization | every rule is enforced in the API |
| `AllowAnyOrigin()` | exact origins from config, `*` rejected at startup |
| Hard-coded secrets | no key in `appsettings.json`; review script |
| Logging access tokens | nothing logs `Authorization`; review script checks |
| Sensitive exception details to clients | 500 returns `{message, traceId}` only |
| Missing input validation | DTO attributes + 400, 413 |
| HTTP for protected traffic | HTTPS redirection + HSTS outside Development |
| Everyone is an administrator | three roles, least privilege, per-permission policies |

## Known limits

* **Permissions live in the token** until it expires (15 minutes). Changing configuration or a user's role does not affect tokens already issued. Revocation needs refresh tokens or a token-version check (see the review document).
* **Rate limiting is by IP address.** Behind a reverse proxy or load balancer every user may look like one IP. Configure forwarded headers before relying on it. State is in memory: it is per server instance.
* **Login limit during testing:** 5 attempts per minute per IP. Repeated logins give 429; wait 60 seconds or raise `RateLimiting:LoginPermitLimit` in Development.
* **`UseHttpsRedirection` needs the https profile** (or a configured HTTPS port).
* `Content-Security-Policy: default-src 'none'` is applied to API responses only (not `/swagger`). It protects JSON responses if opened in a browser; it is not a UI policy.
* Swagger is Development only. Remove or protect it before deployment.

## Deck notes

* Slides 5, 7, 8 and 10 label C# code as "[SQL / DDL]", and slide 3 has an empty "Example:" line.
* The title slide says "Week 3 SQL Server & EF Core" while the subtitle says "Week 4: Security, Testing & Demo".
* Slide 12 uses `AllowAnyHeader()/AllowAnyMethod()`, Exercise 2 asks for the required methods and headers.
* Slide 5 uses `[Authorize(Roles = "Admin")]` and slide 7 the policy `RequireRole("Admin")` for the same rule; slide 10 redefines the same policy name with a claim. Use only one definition at a time (this project switches with `DeletePolicyMode`).

## Not verified yet

* `dotnet build`, migrations and every run-time behaviour (policies, CORS headers, rate limit, 413 handling, security headers).
* Package versions (`Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.0, EF Core 10.0.0, Swashbuckle 6.9.0 for the Swagger Authorize button).
* `scripts/security-smoke-test.sh` (syntax-checked only) and `cors-demo/index.html` (never opened in a browser).
* `scripts/security-review.py` **was** run against this project and its output is what `docs/security-matrix.md` is based on.
* The Angular snippet.
