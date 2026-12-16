# TaskMaster API: Session 19 capstone workshop

**Capstone Workshop: Build & Review the Complete Task API** (Week 4, Session 19). The whole course in one working
application, a way to **find the gaps** before the final demo, and the tools to close them: a traceable list of requirements, an
automated gap analysis, a test that enforces the architecture, a debugging playbook, the 10-minute demo script and a worked
example of the final exercise.

> **Honest status:** the C# was written and read carefully, but **never compiled and no test has been run** (no .NET SDK or SQL
> Server in the authoring environment). `scripts/capstone-check.py` and `scripts/smoke-test.sh` were run (the smoke test against a
> mock API); everything else was syntax-checked only. Expect a few first-run fixes. Your first `dotnet build` / `dotnet test` is part
> of the workshop. **There is no `Migrations/` folder:** create and commit it (see below).

## Start here

| You want to | Open |
|-------------|------|
| Know what the capstone must do and where each requirement lives | `docs/capstone-guide.md` |
| Find the gaps (slide 25) | `python3 scripts/capstone-check.py -v`, then `docs/gap-analysis.md` |
| Do the final exercise (slide 26) | `docs/exercise.md` (worked example in `docs/gap-analysis.md`) |
| Fix a 401, 403, CORS or database problem (slides 20-24) | `docs/debugging-playbook.md` |
| Rehearse the demo (slide 27) | `docs/demo-script.md` |
| Prepare the trainer's questions (slide 28) | `docs/review-answers.md` |

## What is new in Session 19

| Area | Change |
|------|--------|
| Capstone data model (slide 6) | `TaskItem.Description`, `UpdatedAt`, `CreatedByUserId`; the creator is taken from the **token**, never the request (slide 14); new unit tests `CapstoneTaskFieldsTests`; Postman folder 5; Angular model |
| Architecture rule (slide 5) | `ArchitectureRulesTests`: layers depend in one direction; controllers never touch EF Core or the `DbContext` |
| Gap analysis (slide 25) | `scripts/capstone-check.py` (ten areas, complete / needs work, with evidence) |
| Docs | capstone guide, gap analysis, debugging playbook, demo script, review answers, exercise |

Everything from Sessions 17-18 is still here (Swagger, Postman, environment configuration with start-up validation, Dockerfile,
compose, CI workflow, smoke tests); `docs/deployment.md` and `docs/code-review.md` carry over unchanged.

**New columns need a migration:** `dotnet ef migrations add CapstoneTaskFields --project src/TaskMaster.Api.Session19` (or one `InitialCreate` that contains them if you have not created the database yet).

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
src/TaskMaster.Api.Session19/
  Api/              controllers, middleware, error handling, Swagger, health checks, startup configuration validation
  Application/      DTOs, service interfaces and services (the rules), mapping
  Domain/           entities, enums, constants, exceptions
  Infrastructure/   DbContext + EF configurations, repositories, JWT, password hashing, demo data seeder
tests/              unit tests (no database), integration tests (SQL Server), deployment smoke tests (no database)
angular-client/     sample client: service, interceptors, one component, per-environment URLs
cors-demo/          the same four-way check with plain fetch, no Angular needed
postman/            collection (folders 0-3, 4 = post-deployment smoke test, 5 = capstone checks) and environments
scripts/            run-tests, smoke-test, apply-migrations, run-postman, verify-db-state, api-docs-check, export-openapi
docs/               capstone-guide, gap-analysis, exercise, debugging-playbook, demo-script, review-answers, code-review, deployment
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
cd src/TaskMaster.Api.Session19
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=TaskMasterDb;User Id=sa;Password=<SQL_SA_PASSWORD>;TrustServerCertificate=True;"
```

In Staging and Production the API **refuses to start** (with one message listing every problem) if the signing key or connection
string is missing or is a throw-away value, or the CORS list is empty, and in Production also for seeding, failure
endpoints, migrate-on-startup or non-HTTPS origins.

## Create / update the database

```bash
cd src/TaskMaster.Api.Session19
dotnet ef migrations add InitialCreate      # once; COMMIT the Migrations folder
dotnet ef database update
```

Servers: `./scripts/apply-migrations.sh` (an EF Core migration bundle, run as its own deployment step).

## Run the API

```bash
cd src/TaskMaster.Api.Session19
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
`TaskMasterDbTests`). They are **skipped, not failed**, when SQL Server is unreachable: read the summary. New in Sessions 18-19 and
database-free: `StartupConfigurationValidatorTests`, `EnvironmentConfigurationFilesTests`, `DeploymentSmokeTests`, `ArchitectureRulesTests`, `CapstoneTaskFieldsTests`.

## Deploy and smoke test

See **docs/deployment.md**. Short version:

```bash
cp .env.example .env && ./scripts/apply-migrations.sh
docker compose --profile app up -d --build
./scripts/smoke-test.sh http://localhost:8080 --demo
```

## Demo and review

- **docs/demo-script.md**: the timed 10-minute demo
- **docs/code-review.md**: the six review checklists with evidence, and 12 findings (what was fixed, what to do)
- **docs/review-answers.md**: the eight trainer questions, answered

## Known limitations / future improvements

- Compiled and run by you for the first time (see the status note); no `Migrations/` folder is included: create and commit it.
- All signed-in users can read every task (shared board, `docs/code-review.md` finding 7); `AllowedHosts` is `*`.
- `CreatedByUserId` has no foreign key (deliberate, see `docs/gap-analysis.md`).
- No refresh tokens or logout; the rate limiter is per API instance; `GET /api/users/{id}/tasks` is not paginated.
- The CI deploy step is a placeholder for your hosting platform; the image is built but not pushed.
- `/api/users` write endpoints are not in the Postman collection (the transfer deletes a user).
- Paths appear in OpenAPI as `/api/Tasks` (the `[controller]` token) and are served case-insensitively.
