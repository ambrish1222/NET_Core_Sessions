# Final hands-on exercise (slide 26)

> Choose one missing or weak area. Implement the improvement. Write or update an automated test. Run the application.
> Verify through Swagger/Postman (and Angular if applicable). Explain your change to the trainer.

`docs/gap-analysis.md` shows the exercise done once (`Description`, `UpdatedAt`, `CreatedBy`). Pick **a different** one.

## Candidates, smallest first

| # | Improvement | Layer(s) | Test to write | Verify with |
|---|-------------|----------|---------------|-------------|
| 1 | **Commit the migrations**: `dotnet ef migrations add InitialCreate` and `CapstoneTaskFields` | Persistence | `python3 scripts/capstone-check.py` turns "Database" green | `dotnet ef database update`, `verify-db-state.sql` |
| 2 | **Search**: `GET /api/tasks?search=report` matches title and description | DTO query, repository (SQL `LIKE`/`Contains`), service | A repository-free unit test for the query validation; an integration test for the filter | Swagger |
| 3 | **Edit the description in Angular** (`models.ts` already has it) | Angular | none (manual): a form field, sent on create | Angular + Network tab |
| 4 | **Filter by owner**: `GET /api/tasks?userId=5` | DTO query, repository, service | `TaskServiceTests` + a `TasksApiTests` case | Swagger |
| 5 | **Owner-scoped reads** for normal users (finding 7 of the code review) | Repository, service | A unit test that `meera` cannot get `asha`'s task (404) and an integration test | Postman as two users |
| 6 | **Decide the due-date rule for updates**: `CreateAsync` rejects a past due date, `UpdateAsync` does not (completing an overdue task must stay possible). Write the rule down and test it both ways | Service | A negative and a positive test | Swagger |

## Steps (the debugging workflow of slide 20, applied to a change)

1. Write the failing test first (or the smallest reproduction).
2. Change the smallest correct layer.
3. `./scripts/run-tests.sh unit`, then the full run.
4. Start the API; verify in Swagger/Postman; if the schema changed, update the pinned OpenAPI test.
5. `python3 scripts/capstone-check.py` and `./scripts/smoke-test.sh http://localhost:5080`.
6. Explain: *what* you changed, *why* in that layer, *what test proves it*, *what you would do next*.
