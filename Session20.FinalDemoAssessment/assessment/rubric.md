# Rubric and code-review checklist (slides 9 and 19)

## What the trainer checks in the code (slide 9) and where to look

| Check | Look at | Good looks like |
|-------|---------|-----------------|
| Separation of responsibilities | folders `Domain/`, `Application/`, `Infrastructure/`, `Api/`; `ArchitectureRulesTests` | Controllers call services; services hold rules; only Infrastructure knows EF Core |
| Readable naming | any service | Intent-revealing names, small methods, no abbreviations to decode |
| Appropriate async | `TaskService`, `TaskRepository` | `async`/`await` all the way, no `.Result`, no `Task.Run` in request code |
| `CancellationToken` where useful | service and repository signatures | Passed from the controller to EF Core calls |
| DTO-based contracts | `Application/DTOs`; `OpenApiDocumentTests` | No entity returned; request types contain only what the client may send |
| Correct EF Core usage | `TaskRepository`, `TaskItemConfiguration` | `AsNoTracking` for reads, projection, pagination, FK and index, `RowVersion` |
| Validation | DTO attributes, `TaskService` rules | Layered: route/attributes/business rules; one 400 shape |
| Security | `Program.cs` (JWT, CORS, policies), `appsettings.*.json` | No secret in Git, exact CORS origins, policies on sensitive endpoints, identity from the token |
| Exception handling | `ExceptionHandlingMiddleware`/`ErrorResponder` | One central place, safe 500, trace id, no try/catch in controllers |
| Logging | `TaskService`, `RequestContextMiddleware` | Levels used correctly, ids not secrets, `{TraceId}` on every line |
| Test coverage of important behaviour | `tests/` | Service rules, 401/403 matrix, negative cases, a repeatable test database |

## Marks per criterion (0-100, then weighted by `scripts/score.py`)

| Criterion (weight) | 100: excellent | 70: solid | 40: partial | 0-20: missing |
|--------------------|----------------|-----------|-------------|---------------|
| **Architecture & code quality (20%)** | Clear layers with the dependency rule enforced; thin controllers; the student explains each choice and the alternative | Layers present, a few leaks (logic in a controller, one entity returned) | Layers by folder name only; mixed responsibilities | One big project, DB code in controllers |
| **API & database implementation (20%)** | All endpoints, correct status codes, FK and index justified, migrations committed and reproducible, pagination | CRUD works, schema correct, minor gaps (no paging, no index reasoning) | Some endpoints wrong or missing; schema by hand | Does not run |
| **Security (15%)** | JWT fully validated, policies, identity from the token, secrets outside Git, exact CORS, can explain 401 vs 403 and the threats | Auth and authorization work; one weakness (long token lifetime, wide CORS) that the student can name | Authentication only; roles checked in the client | Open endpoints, secrets in source |
| **Testing (15%)** | Unit and integration, allowed and denied, negative cases, repeatable, explained (AAA, what is mocked) | Unit tests of the service and a few API tests | Few tests, happy path only | No tests, or tests that do not run |
| **Frontend integration (10%)** | Works end to end, token and error interceptors, CORS understood, errors shown usefully | Works; errors handled generically | Works only with CORS or auth switched off | Does not call the API |
| **Demo & explanation (10%)** | Follows the 12 steps in time, explains *why* (problem, alternative, production improvement) | Complete demo, mostly *what* | Clicks through without reasons | Cannot demo |
| **Problem-solving / Q&A (10%)** | Diagnoses by layer (reproduce, locate, read logs), answers precisely, says "I would check..." when unsure | Correct on core questions | Memorised definitions, no application | Cannot reason about a failure |

The bands in `scripts/score.py` (Distinction 85, Merit 70, Pass 50) are suggestions; the weights are the slide's.
