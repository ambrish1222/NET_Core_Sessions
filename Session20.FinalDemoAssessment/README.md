# TaskMaster API: Session 20 final demo, assessment and course wrap-up

**Final Demo, Assessment & Course Wrap-Up** (Week 4, Session 20). The finished Task Management application (Angular -> ASP.NET
Core Web API -> SQL Server) plus everything for the last session: the **12-step demo** with the "explain the why" rule, a
**one-command final checklist**, the **four practical assessment tasks** with a CORS fault scenario, a **rubric and score
calculator**, the **32 technical questions with model answers**, and the feedback and "what to learn next" material.

> **Honest status:** the C# was written and read carefully, but **never compiled and no test has been run** (no .NET SDK or SQL
> Server in the authoring environment). `scripts/final-check.py`, `scripts/score.py`, `scripts/smoke-test.sh` and
> `assessment/task4-cors/verify.sh` were run (the last two against a mock API); everything else was syntax-checked only. There is
> **no `Migrations/` folder**: create and commit it (below). Expect a few first-run fixes.

## Start here

| You want to | Open / run |
|-------------|------------|
| Check the final project checklist (slide 18) | `python3 scripts/final-check.py --run --live http://localhost:5080` |
| Rehearse the demo (12 steps, architecture, security, testing, decision log) | `docs/final-demo.md` |
| Run or sit the practical assessment | `assessment/README.md`, `assessment/tasks.md` |
| Score an assessment | `assessment/rubric.md`, `python3 scripts/score.py assessment/scoring-template.json` |
| Prepare for the technical questions | `docs/interview-qa.md` |
| Fix something that broke before the demo | `docs/debugging-playbook.md`, then `docs/deployment.md` |
| Give feedback / plan what to learn next | `docs/feedback-and-next-steps.md` |

## Final project checklist (slide 18)

| Item | How to confirm |
|------|----------------|
| Angular works | open the app: the list loads, the Network tab shows `OPTIONS` then `200` (`cors-demo/` if you have no Angular) |
| API builds | `dotnet build` |
| Database works | `GET /health/ready` is 200 |
| EF migrations work | `dotnet ef migrations add InitialCreate`, commit `Migrations/`, `dotnet ef database update` |
| Authentication works | login returns a token; no token gives 401 |
| Authorization works | `meera` gets 403 on DELETE; `asha` gets 204 |
| CRUD works | Postman folders 2 and 4, or `./scripts/smoke-test.sh <url>` |
| Validation works | empty title gives 400 with the field named |
| Global error handling works | `GET /debug/fail` (Development): safe 500 with a `traceId` |
| Logging works | one line per request; the `traceId` of the response is in the log |
| Tests pass | `./scripts/run-tests.sh` |
| Swagger/Postman ready | `/swagger`; `./scripts/run-postman.sh local` |
| README complete | this file; `ReadmeCompletenessTests` fails if a required section disappears |

`python3 scripts/final-check.py` answers the first part from the files and, with `--run` and `--live`, builds, tests and smoke-tests.

## What is new in Session 20

| Area | Change |
|------|--------|
| `scripts/final-check.py` | the 13-item checklist: PASS / FAIL / MANUAL, with optional build, test and live smoke test |
| `scripts/score.py` + `assessment/` | the four practical tasks, the CORS fault scenario (`run-broken.sh`, `verify.sh`), the rubric, the scoring calculator |
| `docs/` | final demo guide with decision log, 32 questions with answers, feedback and next steps |
| Tests | `ReadmeCompletenessTests` (database-free): the README keeps the sections the final checklist demands |

The application code is the Session 19 code (including `Description`, `UpdatedAt`, `CreatedByUserId`). The migration for those columns
is part of the one you create now.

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
src/TaskMaster.Api.Session20/
  Api/              controllers, middleware, error handling, Swagger, health checks, startup configuration validation
  Application/      DTOs, service interfaces and services (the rules), mapping
  Domain/           entities, enums, constants, exceptions
  Infrastructure/   DbContext + EF configurations, repositories, JWT, password hashing, demo data seeder
tests/              unit tests (no database), integration tests (SQL Server), deployment smoke tests (no database)
angular-client/     sample client: service, interceptors, one component, per-environment URLs
cors-demo/          the same four-way check with plain fetch, no Angular needed
postman/            collection (folders 0-3, 4 = post-deployment smoke test, 5 = capstone checks) and environments
scripts/            run-tests, smoke-test, apply-migrations, run-postman, verify-db-state, api-docs-check, export-openapi
docs/               final-demo, interview-qa, feedback-and-next-steps, debugging-playbook, code-review, deployment
assessment/         tasks, rubric, scoring template, the CORS fault scenario (Task 4)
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
cd src/TaskMaster.Api.Session20
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=TaskMasterDb;User Id=sa;Password=<SQL_SA_PASSWORD>;TrustServerCertificate=True;"
```

In Staging and Production the API **refuses to start** (with one message listing every problem) if the signing key or connection
string is missing or is a throw-away value, or the CORS list is empty, and in Production also for seeding, failure
endpoints, migrate-on-startup or non-HTTPS origins.

## Create / update the database

```bash
cd src/TaskMaster.Api.Session20
dotnet ef migrations add InitialCreate      # once; COMMIT the Migrations folder
dotnet ef database update
```

Servers: `./scripts/apply-migrations.sh` (an EF Core migration bundle, run as its own deployment step).

## Run the API

```bash
cd src/TaskMaster.Api.Session20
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

Swagger UI at `/swagger`, the OpenAPI document at `/swagger/v1/swagger.json` (Development and Staging; off in Production unless enabled on purpose). `postman/TaskMaster.postman_collection.json` is the Postman collection (with the Local and Test environments); `src/.../TaskMaster.Api.http` the same requests for your editor.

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
`TaskMasterDbTests`). They are **skipped, not failed**, when SQL Server is unreachable: read the summary. New in Sessions 18-20 and
database-free: `StartupConfigurationValidatorTests`, `EnvironmentConfigurationFilesTests`, `DeploymentSmokeTests`, `ArchitectureRulesTests`, `CapstoneTaskFieldsTests`, `ReadmeCompletenessTests`.

## Deploy and smoke test

See **docs/deployment.md**. Short version:

```bash
cp .env.example .env && ./scripts/apply-migrations.sh
docker compose --profile app up -d --build
./scripts/smoke-test.sh http://localhost:8080 --demo
```

## Demo and review

- **docs/final-demo.md**: the 12-step demo
- **docs/code-review.md**: the six review checklists with evidence, and 13 findings (what was fixed, what to do)
- **docs/interview-qa.md**: the 32 technical questions, answered

## Known limitations / future improvements

- Compiled and run by you for the first time (see the status note); no `Migrations/` folder is included: create and commit it.
- All signed-in users can read every task (shared board, `docs/code-review.md` finding 7); `AllowedHosts` is `*`.
- `CreatedByUserId` has no foreign key (deliberate: a second foreign key to Users would give SQL Server two cascade paths).
- No refresh tokens or logout; the rate limiter is per API instance; `GET /api/users/{id}/tasks` is not paginated.
- The CI deploy step is a placeholder for your hosting platform; the image is built but not pushed.
- `/api/users` write endpoints are not in the Postman collection (the transfer deletes a user).
- Paths appear in OpenAPI as `/api/Tasks` (the `[controller]` token) and are served case-insensitively.
