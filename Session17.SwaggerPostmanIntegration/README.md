# TaskMaster.Api: Session 17 Project

**Swagger/OpenAPI, Postman & API Integration** (Week 4, Session 17). The Session 16 API and tests, now with a **documented contract** (OpenAPI + Swagger UI with a working Authorize button), a **Postman collection** with positive and negative tests, and a **sample Angular client** plus a no-build **CORS demo page** that prove JWT, CORS, authorization and error handling work together.

```
code (/// comments, [ProducesResponseType], DTO attributes)  ->  OpenAPI document  ->  Swagger UI   (what the API promises)
                                                                      |
Postman collection + tests  /  Angular models + interceptors  <-------+                (what clients do with that promise)
```

> **Honest status:** the C# was written and syntax-checked, but **not compiled and no test has ever been run** (no .NET SDK or SQL Server in the authoring environment). The TypeScript was type-checked with `tsc` against Angular 20 typings (templates and the Angular build were not). The Postman collection was never run. Package versions are unverified. Expect a few first-run fixes. See "Not verified yet".

```
src/TaskMaster.Api.Session17/            the API (Api/Documentation is new; controllers and DTOs are now fully documented)
tests/TaskMaster.Api.Session17.Tests/    Session 16 tests + OpenApiDocumentTests (DB-free)
postman/                                 collection + Local and Test/UAT environments
angular-client/                          Exercise 3: models, services, interceptors, a component (copy into an Angular app)
cors-demo/index.html                     the same four-way check with plain fetch, no Angular needed
scripts/                                 api-docs-check.py, export-openapi.sh, run-postman.sh, verify-db-state.sql, run-tests.*
docs/api-integration-checklist.md        slide 21 checklist with evidence (generated)
```

## Quick start

Requirements: .NET 10 SDK; SQL Server (LocalDB or `docker compose up -d`) to run the API; Node.js only for the Angular client and Newman.

```bash
cd src/TaskMaster.Api.Session17
# Mac/Linux/Docker only (Windows can use the default connection string):
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession17;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run --launch-profile http          # http://localhost:5080 and the browser opens /swagger
```

1. In Swagger UI open **POST /api/auth/login**, *Try it out*, log in as `meera` / `User@1234` (demo users: asha Admin `Admin@123`, rohan Manager `Manager@123`, meera User `User@1234`; published on purpose, they are not secrets).
2. Copy `accessToken`, click **Authorize**, paste it (without the word *Bearer*), then try **GET /api/tasks**.
3. Try **DELETE /api/tasks/{id}** as meera: 403. Log in as asha and authorize again: 204.

Tests:

```bash
dotnet test tests/TaskMaster.Api.Session17.Tests --filter "Category=Unit"   # no database
dotnet test tests/TaskMaster.Api.Session17.Tests                            # everything (see run-tests.sh/.ps1)
```

About 108 test methods need **no database** (including 17 new ones: 16 OpenAPI-document tests and the login problem+json test) and 56 need SQL Server and are **Skipped**, not failed, when it is unreachable (setup: `TASKMASTER_TEST_DB`, see Session 15).

## What changed since Session 16

| Area | Change |
|------|--------|
| `Api/Documentation/` | `SwaggerSetup` (document info, XML comments, Bearer scheme, UI options), `AuthorizeAndErrorsOperationFilter` (padlock + 401/403 + `X-Trace-Id` per operation), `ApiContentTypes` |
| Controllers | every action: `/// <summary>`, `<remarks>`, `<response code>`, `Name = "..."` (operation id), `[ProducesResponseType]` with a ProblemDetails body for every error, tags |
| DTOs | every property has a summary and an `<example>`; new `CurrentUserResponse`/`ClaimInfo` replace the anonymous object of `GET /api/auth/me` (an anonymous type cannot be documented) |
| `Program.cs` | Swagger only when `OpenApi:Enabled` is true (Development, Testing); startup line and a warning if it is on elsewhere; operational endpoints excluded from the document |
| **Bug found by documenting** | `POST /api/auth/login` answered 401 with `{ "message": "..." }`, a second error format. It now returns ProblemDetails like everything else |
| csproj | `GenerateDocumentationFile` (the XML that feeds the summaries) |
| New folders | `postman/`, `angular-client/`, `cors-demo/` |

## Slide map

| Slide | Topic | Where |
|-------|-------|-------|
| 3 | Why document an API | `docs/`, Swagger UI, this README: the contract describes behaviour (status codes, errors), not only URLs |
| 4 | OpenAPI vs Swagger | OpenAPI = the JSON at `/swagger/v1/swagger.json`; Swagger = Swashbuckle (generator) + Swagger UI (page) |
| 5 | Swagger UI; production exposure | `UseTaskMasterSwagger`; `OpenApi:Enabled` (off by default); test `WhenSwaggerIsSwitchedOff_...` |
| 6 | Setup | `SwaggerSetup.AddTaskMasterSwagger` and `Program.cs` (see "OpenAPI in .NET 10" below) |
| 7-8 | Document an endpoint | `TasksController` and the other controllers; test `EveryEndpoint_DocumentsItsStatusCodes` |
| 9-10 | Contracts, DTOs | `Application/DTOs/*` (every property documented); tests `TaskResponse_IsExactlyTheContract_...`, `NoSchema_MentionsAPasswordHash` |
| 11-12 | JWT in Swagger | `AddSecurityDefinition` (http / bearer / JWT) + `AuthorizeAndErrorsOperationFilter`; test `TheBearerScheme_IsHttpBearerJwt` |
| 13-15 | Postman, variables, environments | `postman/` |
| 16-17 | Test sequence, positive/negative | collection folders 0 to 3; `.http` file; `scripts/verify-db-state.sql` |
| 18-20 | Angular, calls, CORS + JWT | `angular-client/`, `cors-demo/` |
| 21 | Integration checklist | `docs/api-integration-checklist.md` |
| 22-24 | Exercises 1-3 | below |
| 25-27 | Quiz, homework, summary | below |

## OpenAPI in .NET 10 (slide 6)

Slide 6 shows `builder.Services.AddOpenApi()`. That is the **built-in** generator (`Microsoft.AspNetCore.OpenApi`, .NET 9+). It produces the document (`app.MapOpenApi()`) but ships **no UI**; you add Swagger UI, Scalar or similar yourself. This project keeps **Swashbuckle** (document + Swagger UI in one package, which the course used since Session 10) and shows the same ideas. Do not register both generators in one app. Swapping later means replacing `SwaggerSetup`; the XML comments and `[ProducesResponseType]` attributes carry over. The slide's own caveat applies: *the exact packages depend on your .NET version*.

## Exercise solutions

### Exercise 1: document the Task API (slide 22)

| Requirement | Where |
|-------------|-------|
| Open Swagger UI, find every Task endpoint | `/swagger`, tag **Tasks**: list, get, create, update, delete |
| Summaries/descriptions | `/// <summary>` and `<remarks>` on every action (`scripts/api-docs-check.py` fails if one is missing) |
| Document 200/201/204/400/401/403/404 | `[ProducesResponseType]` per action; 401/403 and the padlock are added from `[Authorize]` by the operation filter. The expected codes of all 11 endpoints are one table in `OpenApiDocumentTests` |
| Verify request and response schemas | in Swagger UI open *Schemas*; tests pin `TaskResponse` (8 fields), the validation limits of `CreateTaskRequest` and the enum values |

### Exercise 2: create a Postman collection (slide 23)

Import `postman/TaskMaster.postman_collection.json` and `postman/TaskMaster.Local.postman_environment.json`, select the *Local* environment, run the collection (or `./scripts/run-postman.sh`).

| Requirement | Where |
|-------------|-------|
| Environment with `baseUrl` | `TaskMaster.Local...json` (and a Test/UAT template with empty credentials; **no production file on purpose**, slide 15) |
| Login request, capture the token | folder 1: the *test script* stores `accessToken` / `adminToken` in the environment |
| GET/POST/PUT/DELETE | folder 2 follows slide 16: list, create, get, update, delete as user (403), delete as admin, get again (404) |
| Negative requests | folder 3: 400 (no title, pageSize 500, missing password), 404, 401 (no token, garbage token, wrong password), 409 (stale rowVersion), unknown route |
| Run the collection | Collection Runner, or Newman. Login is limited to 5 per minute; the collection uses 4, so wait a minute between runs |

Every request asserts the status; every error also asserts `application/problem+json` and that `traceId` equals the `X-Trace-Id` header. Tokens live in the **environment** (type *secret*), never in the collection file. `scripts/verify-db-state.sql` is slide 16 step 8.

### Exercise 3: frontend integration (slide 24)

Two routes, same checks:

* **Angular** (`angular-client/`): `ng new taskmaster-ui --standalone --routing=false`, copy `src/app/*` and `src/environments/*` over the generated ones, make `main.ts` bootstrap `AppComponent` with `appConfig` (the newest Angular templates name the root component `App` in `app.ts`: adjust the import), then `ng serve` (port 4200, the origin the API allows in Development). `TaskApiService` centralizes the calls, `authInterceptor` adds the token only to requests for our API, `errorInterceptor` turns every failure into one `ApiFailure` (401 forgets the token, 403 says "not allowed" without logging out, 400 carries the field errors, 0 means "no answer: CORS?", 5xx shows the `traceId`).
* **No build** (`cors-demo/index.html`): `python3 -m http.server 4200` inside `cors-demo/`, open http://localhost:4200. Buttons for login, list, create, 400, 403, 401.

In both, open the browser's **Network** tab: a preflight `OPTIONS` precedes each JSON/Authorization call, answers carry `Access-Control-Allow-Origin`, and `X-Trace-Id` is readable because the API exposes it (Session 16). Open the page from another port or as a file: the browser blocks the call, which is CORS doing its job.

## Quiz answers (slide 25)

1. **What is OpenAPI?** A language-neutral specification for describing an HTTP API (paths, parameters, bodies, responses, security) in a machine-readable document.
2. **What is Swagger UI?** A web page, generated from that document, that lists the endpoints and lets you execute requests.
3. **Why use DTOs?** They are the contract: what the client may send and receive. Entities carry navigation properties and fields (password hash, internals) that must not leak, and changing the database must not silently change the API.
4. **How does Swagger send a JWT?** In the header `Authorization: Bearer <token>`, from the value pasted into **Authorize** (security scheme: http, bearer, JWT).
5. **What goes into a Postman environment?** Values that differ per environment: `baseUrl`, credentials, tokens, ids captured by tests. Secrets typed as *secret*.
6. **Why no production secrets in collections?** Collections get exported, synced and shared; a token or password in one ends up in chats, repositories and screenshots.
7. **Role of an Angular interceptor?** One place that touches every HTTP call: attach the token (only to our API), and handle 401/403/5xx consistently.
8. **Why both CORS and authentication?** CORS only tells the *browser* which origins may read responses; it does not identify anyone and non-browser clients ignore it. Authentication proves who is calling and authorization decides what is allowed.

## Homework checklist (slide 26)

- [ ] Swagger/OpenAPI documentation complete: run `python3 scripts/api-docs-check.py`; add any endpoint you create in later sessions with the same documentation.
- [ ] Postman collection covers the main flows: add a folder for `POST /api/users` (admin) of your own.
- [ ] Positive and negative scenarios: add 3 more negatives (e.g. a too long title, an invalid `status`, an expired token).
- [ ] Angular connected to GET and POST: `angular-client/`.
- [ ] JWT, CORS and error handling verified together (Network tab, 401/403/400 screens).
- [ ] Ready for the final demo: `docs/api-integration-checklist.md`, MANUAL rows ticked.

## Deck notes

* Slide 6 uses `AddOpenApi()`; this project uses Swashbuckle (see above).
* Slides 8 and 14 are labelled "[JSON Payload]" but slide 8 is C# and slide 14 is Postman variable text; slide 12 is labelled "[C# / Code]" but is a description; slide 19 is labelled "[C# / Code]" but is TypeScript. Slides 8, 10 and 12 end with a stray "// Complete implementation in Task API", slides 14 and 19 with "// C# Code Example", and 14 and 19 repeat the boilerplate "Directly reusable in Task API backend service methods" although they are Postman and Angular slides.
* Slide 10's `TaskResponse` has four fields; the real one has eight (`dueDate`, `createdAt`, `userId`, `rowVersion`).
* Slide 19 types the response as `TaskResponse[]`, but `GET /api/tasks` returns a page (`items`, `totalCount`, ...): `TaskApiService.getTasks` returns `PagedResult<TaskResponse>`.
* Slide 16 step 8 ("verify database state") cannot be done from Postman; `scripts/verify-db-state.sql` does it, and the collection checks "GET after DELETE is 404".
* Slide 21 is filed under "COLLECTIONS & LINQ" in its banner.

## Known limits

* `GET /health/live`, `/health/ready`, `/health/db` and `/debug/fail` are **not** in the OpenAPI document on purpose (operational, not the `/api` contract); the Postman collection covers the health endpoints.
* The `/api/users` write endpoints (create, transfer-and-delete) are not in Postman: the transfer deletes a user.
* Paths appear in the document as `/api/Tasks` (the `[controller]` token takes the controller's name); they are served case-insensitively, so `/api/tasks` works.
* Swagger UI does not persist the token (re-authorize after F5): a deliberate choice for slide 11.
* The Angular client keeps the token in memory (lost on refresh) and has no router, refresh tokens or tests; it is a teaching sample, not an app template.
* Swashbuckle 6.9.0 is pinned as in earlier sessions; newer majors use a different OpenAPI library and change some types (`Microsoft.OpenApi.Models`).

## Not verified yet

* `dotnet build` / `dotnet test`: never run. Likeliest first-run problems: an `OpenApiDocumentTests` assertion about the exact JSON Swashbuckle emits (enum schemas, `$ref` names such as `ValidationProblemDetails`, `maxLength`/`example` on properties, parameters of a `[FromQuery]` class), the generic `Problem(...)` call in `AuthController`, `ExcludeFromDescription()` on the minimal endpoints, and whether the build copies `TaskMaster.Api.Session17.xml` next to the test's dll (if not, summaries and examples are missing and those tests tell you so).
* Postman collection and Newman run, Angular `ng build`, and `cors-demo` in a browser.
* `scripts/api-docs-check.py` **was** run: 16 pass, 0 fail, 2 manual. `tsc` over `angular-client/src` (Angular 20 typings): no errors.
