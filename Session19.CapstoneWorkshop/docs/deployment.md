# Deployment basics (slides 11-16)

## Environments and configuration (slides 13-14)

ASP.NET Core reads configuration in layers; a later layer overrides an earlier one:
`appsettings.json` -> `appsettings.{Environment}.json` -> user secrets (Development only) -> **environment variables** -> command line.
The environment is the value of `ASPNETCORE_ENVIRONMENT`. In an environment variable the colon becomes a double underscore.

| Environment | `ASPNETCORE_ENVIRONMENT` | Database / API / frontend | Where values come from |
|-------------|--------------------------|---------------------------|------------------------|
| Development | `Development` | LocalDB or docker; `http://localhost:5080`; `http://localhost:4200` | `appsettings.Development.json` (throw-away key, demo users, Swagger on) + user secrets |
| Test / UAT | `Staging` | a test database and URL | `appsettings.Staging.json` (Swagger on, JSON logs, no exception details) + **environment variables** |
| Production | `Production` | the production database and URL | `appsettings.Production.json` (safe defaults) + **environment variables from the platform's secret store** |

Values from the slide, and every other setting that differs per environment:

| Environment variable | Meaning | Secret? |
|----------------------|---------|---------|
| `ConnectionStrings__Default` | SQL Server connection string | **yes** (contains the password) |
| `Jwt__SigningKey` | HS256 signing key, at least 32 bytes (`openssl rand -base64 48`) | **yes** |
| `Jwt__Issuer`, `Jwt__Audience` | token issuer/audience (defaults in `appsettings.json`) | no |
| `Cors__AllowedOrigins__0` (`__1`, ...) | exact origins of the frontend, `https://...` in Production | no |
| `AllowedHosts` | host names the API answers to | no |
| `OpenApi__Enabled` | publish Swagger | no (but a security decision) |
| `Seed__Enabled` | seed demo users/tasks (Development and Staging only) | no |
| `Hosting__HttpsRedirection` | `false` behind a proxy that terminates TLS | no |

**No source change for a new environment.** To target another server you change environment variables, not code.
**Secrets stay out of Git.** Development: `dotnet user-secrets set "Jwt:SigningKey" "..."`. Servers: the platform's secret
store (GitHub environment secrets, Azure Key Vault references, Kubernetes secrets, ...). `.env` is git-ignored;
`.env.example` holds placeholders only. A test (`EnvironmentConfigurationFilesTests`) fails if a key, connection string or
password is committed in a file that ships, and the API refuses to start in Staging/Production with a throw-away key, a
missing secret, an empty or non-HTTPS CORS list (Production), seeding, failure endpoints or migrate-on-startup.

## The deployment steps (slide 15)

1. **Build** `dotnet build -c Release`
2. **Test** `./scripts/run-tests.sh` (unit tests first, then integration tests with SQL Server)
3. **Publish** `dotnet publish src/TaskMaster.Api.Session19 -c Release -o artifacts/api`, or `docker build -t taskmaster-api .`
4. **Prepare configuration and secrets** in the target environment (table above)
5. **Apply database migrations** as a separate controlled step, before the new version starts: `./scripts/apply-migrations.sh` (an EF Core migration bundle). The API's SQL login then needs no permission to change the schema
6. **Deploy** the published folder or image to the host (App Service, IIS, a VM with systemd, a container platform)
7. **Verify health and logs**: `/health/live`, `/health/ready`; the start-up log line shows the environment and settings (never secrets)
8. **Run the smoke tests** (below)

### Behind a reverse proxy or load balancer

TLS usually ends at the proxy; the API sees plain http. The Dockerfile therefore sets
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (the API reads `X-Forwarded-For/Proto`, so the login rate limiter sees the real
client and not the proxy) and `Hosting__HttpsRedirection=false` (the proxy does the redirect). Only enable forwarded
headers when a proxy you control sits in front of the API: otherwise a client can forge them.
For a quick local stack: `cp .env.example .env`, edit it, `./scripts/apply-migrations.sh`, `docker compose --profile app up -d --build`.

## CI/CD (slide 16): `.github/workflows/ci.yml`

```
push -> build -> unit tests -> integration/API tests -> publish -> docker image -> [approval] deploy to Staging -> smoke test -> monitor
```

The first five stages run on every push and pull request; deployment runs only for `main` and waits for approval of the
`staging` environment. The deploy step is a **placeholder** because it depends on where you host; the comments say what to add.
If you use Azure DevOps or GitLab CI, the stages are the same and the commands are the same scripts.

## Smoke testing after deployment (slide 17)

`./scripts/smoke-test.sh https://your-api` (or `.\scripts\smoke-test.ps1 -BaseUrl https://your-api`), or the Postman folder
**4. Post-deployment smoke test** (`./scripts/run-postman.sh test smoke`).

| Slide item | Covered by |
|------------|------------|
| API is reachable | `/health/live` |
| Database connection works | `/health/ready` |
| Authentication works | login returns a token; `GET /api/tasks` without a token is 401 |
| GET tasks works | `GET /api/tasks` |
| Create / update / delete work | create, update, delete (the smoke task is removed again) |
| Authorization works | delete as a normal user is 403 |
| No unexpected 5xx | the script counts them |
| Expected logs appear | **manual**: one request line per call, same `traceId` |
| Angular can reach the deployed API | **manual**, or `--demo` for the CORS preflight |

In production there are no demo users. Create two **dedicated smoke-test accounts** (a normal user and one with the
`tasks.delete` permission) and pass them as `SMOKE_USER`, `SMOKE_PASSWORD`, `SMOKE_ADMIN_USER`, `SMOKE_ADMIN_PASSWORD`.

## What to monitor in production (trainer question 4)

Health endpoints (`/health/ready` failing = page someone), the rate of 5xx and of 401/403/429 (a spike of 401s or 429s on
login is an attack or a broken client), response time per endpoint, database latency and connection errors, and the JSON
log stream searched by `traceId`.
