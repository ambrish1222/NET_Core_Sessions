# Exercise 3: security review (slide 23)

Run: `python3 scripts/security-review.py` (exit code 0 = nothing to review, 1 = something to look at).

## What the script checks

1. Every endpoint and the authorization in front of it (unprotected endpoints are flagged).
2. Hard-coded secrets in `.cs`, `.json`, `.yml`, `.http` and `.sh` files, values masked.
3. Code that could log tokens, passwords or the Authorization header.
4. Ten configuration checks: no `AllowAnyOrigin`, explicit origins, no `AllowAnyHeader/Method`, token validation on, HTTPS + HSTS, rate limiter, security headers, middleware order, generic 500s, no `Jwt:Key` in `appsettings.json`.

## Findings on this project

| # | Finding | Verdict |
|---|---------|---------|
| 1 | Demo passwords in `DevelopmentDataSeeder.cs`, `.http`, smoke test | **Accepted.** Development only, published in the README. Listed in `scripts/security-review.allow` with a reason. |
| 2 | `Jwt:Key` in `appsettings.Development.json` | **Accepted.** Throw-away key, never used outside a developer machine. Production uses User Secrets / environment variables. |
| 3 | SQL password in `docker-compose.yml` | **Accepted.** Local container only. |
| 4 | `GET /health/db` is public | **Accepted.** Returns only up / down. |

Anything else the script prints as `REVIEW` is a real finding: fix it or add it to the allow file **with a reason a teammate can read**.

## Three improvements to make next (Exercise 3 asks for three)

1. **Refresh tokens + short access tokens.** Today a stolen token works until it expires (15 min) and role changes apply only after that. A refresh-token table lets you revoke a session.
2. **Lock-out per account, not only per IP.** The login limiter partitions by IP address. Behind a proxy every user may share one IP (configure forwarded headers), and an attacker can rotate IPs. Add a failed-attempt counter per username with a temporary lock.
3. **Audit log of security events.** Log logins (success and failure), 403 decisions and user creation with user id and trace id, never tokens or passwords. Without it, nobody can answer "who deleted this task?".

Honourable mentions: store the signing key in a vault; add `Content-Security-Policy` rules if a browser UI is ever served from the API host.

## What this script cannot find

Business-logic flaws (for example "can user A read user B's data through a different endpoint?"), wrong policy *contents*, vulnerable NuGet packages (use `dotnet list package --vulnerable`), and anything that only happens at runtime. Read the code and run the smoke test.
