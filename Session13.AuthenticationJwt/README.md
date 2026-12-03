# TaskMaster.Api: Session 13 Project

**Authentication & JWT** (Week 4, Session 13). The Session 12 Task API, now protected: users log in with a username and password, receive a signed **JWT access token**, and send it as `Authorization: Bearer <token>`. `[Authorize]` decides who gets in; roles decide who may delete.

```
POST /api/auth/login  { username, password }
   → AuthService checks the password hash          (slide 7, step 2)
   → JwtTokenService signs a token                 (step 3)
   ← { accessToken, expiresAtUtc, user }

GET /api/tasks   Authorization: Bearer eyJhbGciOi...        (steps 5-7)
   → UseAuthentication(): validates signature, issuer, audience, lifetime → builds HttpContext.User
   → UseAuthorization():  [Authorize] / roles / policies
   → 200, or 401 (who are you?), or 403 (you may not)
```

## Quick start

Requirements: .NET 10 SDK, SQL Server (LocalDB / Developer / `docker compose up -d`), `dotnet tool install --global dotnet-ef --version 10.0.0`.

```bash
# Mac/Linux/Docker only (Windows can use the default Windows-authentication connection string):
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession13;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"

dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run
```

On the first run in Development the app seeds three demo users and nine tasks:

| Username | Password | Role |
|----------|----------|------|
| `asha` | `Admin@123` | Admin |
| `rohan` | `Manager@123` | Manager |
| `meera` | `User@1234` | User |

These are published here, so they are demo data, **not secrets**. The seeder only runs in Development (`Seed:Enabled`).

Then open `http://localhost:5080/swagger` (use **Authorize**, paste the `accessToken`), run `TaskMaster.Api.http`, or run `./scripts/auth-smoke-test.sh`.

### The signing key (slides 9, 20 and 27)

`appsettings.json` holds Issuer, Audience and lifetime, but **no key**. In Development a throw-away key comes from `appsettings.Development.json` so the project runs. For anything else, supply your own and keep it out of Git:

```bash
dotnet user-secrets set "Jwt:Key" "<a long random value, at least 32 characters>"
# or an environment variable:  Jwt__Key=...
```

The app refuses to start without a key of at least 32 characters.

## What changed since Session 12

| Area | Change |
|------|--------|
| Packages | + `Microsoft.AspNetCore.Authentication.JwtBearer`; Swashbuckle pinned to 6.9.0 (for the Swagger Authorize button) |
| `User` | + `Username` (unique), `PasswordHash`, `Role` (`UserRole`: User / Manager / Admin) |
| New | `AuthController` (`login`, `me`), `AuthService`, `JwtTokenService`, `Pbkdf2PasswordHasher`, `CurrentUser`, `ForbiddenException`, `DevelopmentDataSeeder` |
| `Program.cs` | `AddAuthentication().AddJwtBearer(...)`, `AddAuthorization`, `UseAuthentication()` **before** `UseAuthorization()` |
| `TasksController` | `[Authorize]` on the class; `DELETE` needs the `Admin` role |
| `UsersController` | `[Authorize]`; create user and transfer tasks use the `AdminOnly` policy |
| `TaskService` | "appropriate permission" rules (below) via `ICurrentUser` |
| Middleware | `ForbiddenException` → 403 |

## Task API security design (slide 23)

| Endpoint | Who |
|----------|-----|
| `POST /api/auth/login` | public |
| `GET /api/auth/me` | any authenticated user |
| `GET /api/tasks`, `GET /api/tasks/{id}` | any authenticated user |
| `POST /api/tasks` | any authenticated user. The task is owned by the caller; only Admin/Manager may create for someone else (403) |
| `PUT /api/tasks/{id}` | Admin/Manager: any task. User: only their own, and cannot reassign it (403) |
| `DELETE /api/tasks/{id}` | **Admin** only (`[Authorize(Roles = "Admin")]`) |
| `POST /api/users`, `POST /api/users/{a}/transfer-tasks/{b}` | **Admin** only (`AdminOnly` policy) |
| `GET /api/users/{id}`, `/tasks` | any authenticated user |
| `GET /health/db` | public (so you can check the database without a token) |

As the slide says, these are example rules: real rules come from requirements.

## 401 vs 403 (slide 22)

| Situation | Result | Who produces it |
|-----------|--------|-----------------|
| No token | **401** | JWT middleware (`WWW-Authenticate: Bearer`) |
| Invalid, tampered or expired token | **401** (`error="invalid_token"`) | JWT middleware |
| Valid token, role is not `Admin`, calling `DELETE` | **403** | `[Authorize(Roles = ...)]` |
| Valid token, user edits someone else's task | **403** | `TaskService` throws `ForbiddenException` → middleware |
| Wrong password at login | **401** | `AuthController` (the same answer for an unknown user) |

Memory aid: 401 = "I don't know who you are" (really *unauthenticated*); 403 = "I know who you are, and no".

## Slide map

| Slides | Topic | Where |
|--------|-------|-------|
| 3-4 | Authentication vs authorization, why secure | this README |
| 5-6 | What a JWT is, its three parts | `JwtTokenService`, `scripts/decode-jwt.py` |
| 7-8 | The flow, the `Authorization` header | `AuthController.Login`, `.http` requests 1-7 |
| 9-10 | JWT configuration | `Program.cs` (`TokenValidationParameters`), `JwtSettings`, `appsettings.json` |
| 11-12 | Middleware and its order | bottom of `Program.cs` |
| 13-14 | `[Authorize]` | `TasksController` |
| 15-16 | Current user, claims | `AuthController.Me`, `CurrentUser`, `JwtTokenService` (claims) |
| 17-18 | Roles, policies | `Roles`/`Policies`, `[Authorize(Roles = ...)]`, `AdminOnly` |
| 19 | Token expiration | `Jwt:ExpiresMinutes`, `ValidateLifetime`, `ClockSkew` |
| 20-21 | Security rules, beginner mistakes | checklist below |
| 22-23 | 401 vs 403, API security design | tables above |
| 24-25 | Exercises | below |
| 27 | Homework | below |

## Look inside a token (slide 6)

Log in, copy the `accessToken`, then:

```bash
python3 scripts/decode-jwt.py "<token>"
```

You will see the header (`alg`, `typ`), the payload (`sub`, `name`, `role`, `iss`, `aud`, `iat`, `nbf`, `exp`, `jti`) and the expiry in readable time. **Anyone can do this: Base64Url is encoding, not encryption.** That is why the token holds an id, a name and a role, and never a password. The script does *not* verify the signature; only the API, which holds the key, can.

## Exercises: where the solutions are

**Exercise 1: Protect the API.** `Program.cs` (JWT Bearer, `UseAuthentication()`, `UseAuthorization()`) and `[Authorize]` on `TasksController`. Run `.http` requests 5-7: no token → 401, invalid token → 401, valid token → 200.

**Exercise 2: Claims.** `JwtTokenService` adds `sub` (user id) and `role`; `GET /api/auth/me` reads them from `User.Claims`; `DELETE` needs `Admin`. Requests 9-14: Admin → 204, normal user → **403**, no token → **401**.

## Homework checklist (slide 27)

- [ ] Login endpoint (`POST /api/auth/login`)
- [ ] Signed access token after valid credentials
- [ ] `TasksController` protected with `[Authorize]`
- [ ] Role claim added; `DELETE` protected with the Admin role
- [ ] Tested: **valid** (200), **invalid** (401), **missing** (401) and **expired** tokens (below)
- [ ] No real secret or signing key committed to Git (`git status` should show no key; the Development key is a throw-away)

### Testing an expired token

The default lifetime is 15 minutes, which is too long to wait. Restart the API with a 6-second lifetime, log in, wait 10 seconds, then call any protected endpoint:

```bash
# Mac / Linux
Jwt__ExpiresMinutes=0.1 dotnet run
# Windows PowerShell
$env:Jwt__ExpiresMinutes = "0.1"; dotnet run
```

Expected: **401** with `WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at ..."`.
This is exact only because `ClockSkew = TimeSpan.Zero`. The ASP.NET Core default allows **5 minutes** of grace, so an "expired" token would still work for 5 minutes. A good exam question.

## JWT security rules and beginner mistakes (slides 20-21)

| Rule / mistake | In this project |
|----------------|-----------------|
| Use HTTPS in real deployments | `UseHttpsRedirection()` + `UseHsts()` outside Development. Dev uses plain HTTP on localhost only |
| Never put passwords or secrets in the payload | claims are `sub`, `name`, `role`, `jti` only |
| Protect the signing key | not in `appsettings.json`; User Secrets / `Jwt__Key`; startup fails without it |
| Weak signing secret | startup requires at least 32 characters |
| Do not log full access tokens | nothing logs the `Authorization` header |
| Sensible expiration | 15 minutes, `ValidateLifetime = true`, `ClockSkew = Zero` |
| Validate issuer, audience, lifetime, signature | all four are on; `ValidAlgorithms` is limited to HS256 |
| Authorization only in Angular | enforced in the API (`[Authorize]`, `ForbiddenException`) |
| Payload is not encrypted | `scripts/decode-jwt.py` proves it |
| Storing passwords | only a salted PBKDF2 hash (`User.PasswordHash`); responses never include it |

## Review quiz: answers (slide 26)

1. **Authentication:** proving who you are (login). Answers "who are you?".
2. **Authorization:** deciding what an identified user may do. Answers "what are you allowed to do?". It comes after authentication.
3. **JWT:** a compact, signed token (`header.payload.signature`) that carries claims. The server issues it at login; the client sends it with each request.
4. **Is a JWT encrypted?** No. It is Base64Url-encoded and signed. Anyone holding it can read the payload; the signature only prevents *changing* it unnoticed.
5. **Claims:** statements about the user inside the token: user id (`sub`), name, role, expiry (`exp`), issuer (`iss`), audience (`aud`).
6. **`[Authorize]`:** requires an authenticated user (optionally with roles or a policy). Otherwise the request is rejected before the action runs. `[AllowAnonymous]` opts an action out.
7. **401 vs 403:** 401 = missing or invalid authentication ("who are you?"); 403 = authenticated but not allowed.
8. **Why tokens expire:** a stolen token is useful only until it expires. Short lifetimes limit the damage (refresh tokens, a later topic, give longer sessions).
9. **Why protect signing keys:** whoever has the key can create tokens the API will accept, for any user and any role. Treat it like a password.

## Notes on the slides

- **Slide 10's setup is a skeleton.** As written it turns validation on but gives no `ValidIssuer`, `ValidAudience` or `IssuerSigningKey`, so every token would be rejected. The full version is in `Program.cs`.
- **Slide 15's `User.FindFirst("sub")`** only works when claim renaming is off. By default ASP.NET Core maps incoming claim names (for example `sub` becomes a long `.../nameidentifier` URI). `options.MapInboundClaims = false` and `NameClaimType`/`RoleClaimType` in `Program.cs` make the names match the token, and `[Authorize(Roles = ...)]` use the `role` claim.
- **Slides 8, 14, 15 and 18** are labelled "C# / Code", "JSON Payload" or "SQL / DDL" inconsistently: slide 8 is an HTTP header, slides 14, 15 and 18 are C#.
- **Slide 1:** the header says "Week 3" in two places, the subtitle says "Week 4".
- **Slide 22** has an empty "Example:" line.
- **Slide 23's `PUT` rule** ("authenticated users with appropriate permission") is implemented as "own tasks only unless Admin/Manager".
- **Slide 19:** the default `ClockSkew` of 5 minutes (see above) is not mentioned in the deck.

## Known limits (deliberate, for later topics)

- **Stateless means no instant revoke.** A token stays valid until it expires, even if the user is deleted or their role changes. Refresh tokens and revocation come later.
- **No account lockout or rate limiting** on login, so passwords can be guessed repeatedly. ASP.NET Core Identity and rate limiting cover this.
- **`Pbkdf2PasswordHasher` is a teaching hasher.** Real projects normally use ASP.NET Core Identity.
- **Roles live in the token.** Changing a user's role takes effect only at their next login.

## Not verified yet

Written without a .NET SDK, so it has **not been compiled or run**. A syntax-only parse of the C# found no errors, and `scripts/decode-jwt.py` was tested with a hand-made token. `auth-smoke-test.sh` and the `.http` file have not been run against a live API, and you generate `Migrations/` yourself. If something fails, treat it as a bug in this sample.
