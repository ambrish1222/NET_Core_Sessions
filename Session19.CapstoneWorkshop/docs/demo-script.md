# The final 10-minute demo script (slide 27)

Rehearse with a timer. Start from a running API, a seeded database (`Seed:Enabled=true`) and Swagger open. Demo users: `asha`
(Admin) `Admin@123`, `meera` (User) `User@1234`.

| Min | Segment | Show | Say (the *why*) |
|-----|---------|------|-----------------|
| 1 | **Problem and architecture** | The diagram in `docs/capstone-guide.md`; the four folders | A team needs one shared task list. The API owns the rules; Angular only displays. One direction of dependencies, enforced by `ArchitectureRulesTests` |
| 2 | **Login / authentication** | Swagger `POST /api/auth/login` as `meera`; **Authorize**; `GET /api/auth/me`; paste the token into jwt.io | Authentication = who you are. The JWT is signed; the API validates issuer, audience, signature and lifetime on every call. The secret key is not in Git |
| 2 | **Task CRUD** | Create (with a `description`) -> 201; list with `?status=Pending&sortBy=DueDate&pageSize=5`; update -> 204; read back: `updatedAt` is set | DTOs in and out; the server sets status, creator and timestamps; reads use `AsNoTracking` and are paged |
| 1 | **Authorization failure** | No token -> 401. `meera` `DELETE` -> 403. `asha` `DELETE` -> 204, then `GET` -> 404 | 401 is "who are you?", 403 is "you may not". The rule is a policy on the permission `tasks.delete`, configured, not hard-coded |
| 1 | **Validation / error handling** | Create with an empty title -> 400 with the field named; a 2001-character description -> 400; `GET /debug/fail` -> safe 500 with a `traceId` | Same `problem+json` shape everywhere. The stack trace is in the log under that `traceId`, never in the response |
| 1 | **Database / EF Core** | `scripts/verify-db-state.sql` or SSMS: `Users`, `Tasks` (new columns), `__EFMigrationsHistory`; `TaskItemConfiguration.cs` | Foreign key `Tasks.UserId`, index `(Status, DueDate)`, `RowVersion` for concurrent edits. `CreatedByUserId` has no FK on purpose |
| 1 | **Automated tests** | `./scripts/run-tests.sh unit`; open one service test and one integration test; run `python3 scripts/capstone-check.py` | Arrange-Act-Assert; the repositories are mocked in unit tests; the integration tests use a real database and the real pipeline, including 401 and 403 |
| 1 | **Swagger/Postman + key decisions** | Swagger schemas, the Postman Collection Runner (folders 2, 3, 5) | Three decisions to name: permissions in configuration; creator from the token; paging capped at 50. One thing you would change: owner-scoped reads |

Total: 10 minutes. If you run late, drop the Postman run, never the 401/403 demonstration.

**Before you start:** `./scripts/smoke-test.sh http://localhost:5080 --demo` must end with "0 failed".
