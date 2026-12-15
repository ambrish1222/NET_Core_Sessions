# TaskMaster API: Session 18 final project

**Final Task API demo, code review and deployment basics** (Week 4, Session 18). The Session 17 API (JWT, roles and
permissions, validation, error handling, logging, Swagger, tests) brought together as a finished project and prepared to run in
three environments: a structured **code review**, **environment configuration** with start-up checks, a **Dockerfile and
docker compose**, a **CI/CD pipeline**, **smoke tests**, and the **final demo guide**.

> **Honest status:** the C# was written and read carefully, but **never compiled and no test has been run** (no .NET SDK or SQL
> Server in the authoring environment). The bash smoke test was run against a mock API (all steps pass); the Postman collection,
> PowerShell script, Dockerfile, compose file and CI workflow were syntax-checked only. Package versions are unverified.
> Expect a few first-run fixes. Your first `dotnet build` / `dotnet test` is part of the review.

## Project purpose

TaskMaster lets a team keep one shared task list. The API owns all rules (who may read, change, reassign and delete
tasks); the Angular client only displays and calls it.

## Technology stack

ASP.NET Core Web API on **.NET 10** (controllers) | EF Core 10 + **SQL Server** | JWT bearer authentication, role and permission policies |
Swashbuckle (Swagger UI / OpenAPI) | xUnit + Moq + `WebApplicationFactory` | Angular (sample client) | Docker, GitHub Actions | Postman / Newman

## Architecture

```
Angular  --HTTPS-->  ASP.NET Core Web API  -->  Authentication / Authorization
                                                     |
                     Controller  -->  Service  -->  Repository  -->  EF Core  -->  SQL Server
   supporting concerns: logging, exception handling, validation, testing, configuration
```

```
src/TaskMaster.Api.Session18/
  Api/              controllers, middleware, error handling, Swagger, health checks, startup configuration validation
  Application/      DTOs, service interfaces and services (the rules), mapping
  Domain/           entities, enums, constants, exceptions
  Infrastructure/   DbContext + EF configurations, repositories, JWT, password hashing, demo data seeder
tests/              unit tests (no database), integration tests (SQL Server), deployment smoke tests (no database)
angular-client/     sample client: service, interceptors, one component, per-environment URLs
cors-demo/          the same four-way check with plain fetch, no Angular needed
postman/            collection (folders 0-3 + 4 = post-deployment smoke test) and environments
scripts/            run-tests, smoke-test, apply-migrations, run-postman, verify-db-state, api-docs-check, export-openapi
docs/               code-review.md, final-demo.md, deployment.md, final-assessment.md
Dockerfile, docker-compose.yml, .env.example, .github/workflows/ci.yml
```

## Prerequisites

.NET 10 SDK, the EF tool (`dotnet tool install --global dotnet-ef`), SQL Server (LocalDB on Windows, or Docker), Node.js (Angular client, Newman),
`curl` for the smoke test (or PowerShell), Docker (optional).

## Configure the application

| Where | What |
|-------|------|
| `appsettings.json` | defaults for every environment (no secrets) |
| `appsettings.Development.json` | throw-away signing key, Swagger on, demo seeding on |
| `appsettings.Staging.json` / `.Production.json` | safe defaults (Swagger as decided, JSON logs, no exception details) |
| User secrets / environment variables | `ConnectionStrings__Default`, `Jwt__SigningKey`, `Cors__AllowedOrigins__0`: see **docs/deployment.md** |

Development works without any configuration on Windows (LocalDB). On Mac/Linux/Docker:

```bash
docker compose up -d sqlserver          # needs .env: cp .env.example .env and edit it
cd src/TaskMaster.Api.Session18
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=TaskMasterDb;User Id=sa;Password=<SQL_SA_PASSWORD>;TrustServerCertificate=True;"
```

In Staging and Production the API **refuses to start** (with one message listing every problem) if the signing key or connection
string is missing or is a throw-away value, or the CORS list is empty, and in Production also for seeding, failure
endpoints, migrate-on-startup or non-HTTPS origins.

## Create / update the database

```bash
cd src/TaskMaster.Api.Session18
dotnet ef migrations add InitialCreate      # once; COMMIT the Migrations folder
dotnet ef database update
```

Servers: `./scripts/apply-migrations.sh` (an EF Core migration bundle, run as its own deployment step).

## Run the API

```bash
cd src/TaskMaster.Api.Session18
dotnet run --launch-profile http            # http://localhost:5080 ; the browser opens /swagger
```

## Authentication details for development

Published on purpose; these users exist only when seeding is on (Development, or Staging with `Seed__Enabled=true`):

| User | Password | Role |
|------|----------|------|
| `asha` | `Admin@123` | Admin (may delete, update any task, manage users) |
| `rohan` | `Manager@123` | Manager (may update any task) |
| `meera` | `User@1234` | User (own tasks only) |

In Swagger: `POST /api/auth/login`, copy `accessToken`, **Authorize**, paste it without the word *Bearer*. Login is limited to 5 per minute per client.

## API documentation location

Swagger UI at `/swagger`, the OpenAPI document at `/swagger/v1/swagger.json` (Development and Staging; off in Production unless enabled on purpose). `postman/` holds the collection; `src/.../TaskMaster.Api.http` the same requests for your editor.

## Run Angular

```bash
ng new taskmaster-ui --standalone --routing=false
# copy angular-client/src/app/* and src/environments/* over the generated ones, then:
ng serve                                    # http://localhost:4200, the origin the API allows in Development
```

No Angular? `cd cors-demo && python3 -m http.server 4200` and open http://localhost:4200.
Per-environment API URLs: `environment.ts`, `environment.staging.ts`, `environment.prod.ts` (add the matching `fileReplacements` to `angular.json`).

## Run the tests

```bash
./scripts/run-tests.sh unit            # no database, seconds
./scripts/run-tests.sh                 # everything (Windows: .\scripts\run-tests.ps1)
```

Integration tests need a dedicated SQL Server database whose name contains `Test` (`TASKMASTER_TEST_DB`, default LocalDB
`TaskMasterDbTests`). They are **skipped, not failed**, when SQL Server is unreachable: read the summary. New in Session 18 and
database-free: `StartupConfigurationValidatorTests`, `EnvironmentConfigurationFilesTests`, `DeploymentSmokeTests`.

## Deploy and smoke test

See **docs/deployment.md**. Short version:

```bash
cp .env.example .env && ./scripts/apply-migrations.sh
docker compose --profile app up -d --build
./scripts/smoke-test.sh http://localhost:8080 --demo
```

## Final demo and review

- **docs/final-demo.md**: preparation, the 12-step flow, the final checklist, common demo failures
- **docs/code-review.md**: the six review checklists with evidence, and 12 findings (what was fixed, what to do)
- **docs/final-assessment.md**: answers to the assessment, trainer questions and homework checklist

## What changed since Session 17

| Area | Change |
|------|--------|
| Configuration | `Jwt:Key` -> `Jwt:SigningKey`, `ConnectionStrings:TaskDb` -> `Default` (as on the slides); `appsettings.Staging.json`; `Hosting:HttpsRedirection`; `Database:MigrateOnStartup`; seeding also in Staging |
| `Api/Configuration/StartupConfigurationValidator` | fail-fast configuration check per environment |
| Code review | dead, unbounded `GetAllAsync` removed from the repository |
| Deployment | `Dockerfile`, `.dockerignore`, `docker-compose.yml` (SQL Server + API), `.env.example`, `.github/workflows/ci.yml`, `scripts/apply-migrations.sh` |
| Smoke test | `scripts/smoke-test.sh` / `.ps1`, Postman folder 4, `DeploymentSmokeTests` |
| Docs | code review, final demo guide, deployment guide, assessment answers |

## Known limitations / future improvements

- Compiled and run by you for the first time (see the status note); no `Migrations/` folder is included: create and commit it.
- All signed-in users can read every task (shared board, `docs/code-review.md` finding 7); `AllowedHosts` is `*`.
- No refresh tokens or logout; the rate limiter is per API instance; `GET /api/users/{id}/tasks` is not paginated.
- The CI deploy step is a placeholder for your hosting platform; the image is built but not pushed.
- `/api/users` write endpoints are not in the Postman collection (the transfer deletes a user).
- Paths appear in OpenAPI as `/api/Tasks` (the `[controller]` token) and are served case-insensitively.
