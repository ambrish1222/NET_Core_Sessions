# TaskMaster.Api: Session 11 Project

**EF Core Relationships, LINQ & Performance** (Week 3, Session 11). The Session 10 API gains relationships (`User → Tasks`, `Category → Tasks`), `Include()`, filtering, sorting, projection, pagination, a transaction and an N+1 demo.

It combines two sources: the **Session 11 slides** (User → Tasks, SetNull) and your **Session 11 exercise sheet** (Category → Tasks, Restrict, `Include` vs `Select`, paging).

## Quick start

Requirements: .NET 10 SDK, SQL Server (LocalDB / Developer / `docker compose up -d`), and `dotnet tool install --global dotnet-ef --version 10.0.0`.

```bash
# Mac/Linux/Docker only: keep the password out of source control
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession11;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"

dotnet ef migrations add InitialCreate
dotnet ef database update
# run scripts/sample-data.sql in SSMS / Azure Data Studio, then:
dotnet run
```

Open `http://localhost:5080/swagger` or run the requests in `TaskMaster.Api.http`. In Development every SQL statement is logged to the console: **read it after each request**, that is the lesson.

> **Continuing your own Session 10 project instead?** Copy the new files in, then run `dotnet ef migrations add AddRelationshipsAndCategories` and `dotnet ef database update`. This sample uses a fresh database (`TaskDbSession11`) and its own `InitialCreate`, so it never collides with Session 10's.

## What changed since Session 10

| Area | Change |
|------|--------|
| Entities | `TaskItem` + `Description`, `CategoryId`, `Category`; new `Category`; `User.Tasks` is `ICollection<TaskItem>` (slide 4) |
| Configuration | Fluent API moved to `Configurations/*Configuration.cs`, loaded by `ApplyConfigurationsFromAssembly` (slide 6) |
| Reads | New `TaskQueryService` (read side: filter, sort, paginate, project) |
| `GET /api/tasks` | Now takes `status`, `priority`, `sortBy`, `descending`, `pageNumber`, `pageSize` and returns a **page** (`items`, `totalCount`, `totalPages`), not a bare array |
| New endpoints | `/api/users`, `/api/categories`, `/api/query-practice/*` |
| Errors | `DbUpdateException` (a foreign key refused the change) becomes **409 Conflict** |
| Index | One composite index `(Status, DueDate)` |

## Slide map

| Slides | Topic | Where |
|--------|-------|-------|
| 3-4 | Relationships, `User` + `TaskItem` | `Models/User.cs`, `Models/TaskItem.cs` |
| 5-6 | Fluent API, annotations vs Fluent | `Configurations/TaskItemConfiguration.cs` |
| 7 | `Include()` | `UserService.GetAllWithTasksAsync` |
| 8-10 | `Where`, sorting | `TaskQueryService.GetPendingHighPriorityAsync`, `GetSortedByDueDateAsync` |
| 11-12 | Projection to a DTO | `TaskMapping.ToResponseExpression`, used by every list query |
| 13-14 | Pagination | `TaskQueryService.GetPagedAsync` |
| 15 | Tracking vs `AsNoTracking` | queries use it; `UserService` transfer loads tracked on purpose |
| 16-17 | Transactions | `UserService.TransferTasksAndDeleteUserAsync` |
| 18-22 | Performance rules, N+1, indexes, mistakes | `GetUserTaskCountsAsync`, `scripts/indexes-demo.sql` |
| 23-25 | Exercises | below |
| 27 | Homework | below |

## Exercises: where the solutions are

**Exercise 1: User + Tasks.** Entities and configuration as above; `scripts/sample-data.sql` inserts users and tasks; `GET /api/users` and `/api/users/1` query a user with tasks using `Include()`. The exercise sheet's `Category` with `DeleteBehavior.Restrict`: try `DELETE /api/categories/1` (409) and then delete an empty one (204).

**Exercise 2: Query practice.** Each requirement has an endpoint under `/api/query-practice` (`pending`, `high-priority`, `sorted-by-due-date`, `brief` = Id + Title + Status only, `first-page`, `combined`). Exercise-sheet version: `eager-loaded` (Include) vs `summaries` (projection) vs `paged-summaries`. Compare their SQL.

**Exercise 3: Transaction.** `POST /api/users/1/transfer-tasks/2?simulateFailure=true` moves user 1's tasks to user 2, throws, and rolls back. Check with `GET /api/users`: nothing changed. Remove the flag and both steps commit.

*Discussion:* there are two `SaveChangesAsync` calls. Each is atomic by itself, but together they are not, unless wrapped in a transaction. (One `SaveChangesAsync` covering both changes would already be atomic; the transaction matters when you need several saves.)

## Homework checklist (slide 27)

- [ ] `User → Tasks` relationship working (`/api/users`)
- [ ] `GET /api/tasks` paginated (`pageNumber`, `pageSize`)
- [ ] Filter by `status`, sort by `DueDate`
- [ ] Projection to `TaskResponse` (`TaskMapping.ToResponseExpression`)
- [ ] Generated SQL reviewed in the console for each of the above
- [ ] One index identified: **`(Status, DueDate)`**. The query filters on `Status` (equality) and sorts by `DueDate`, so SQL Server can read matching rows already in order. See `scripts/indexes-demo.sql` (use `scripts/bulk-data.sql` first for 100,000 rows)

## Review quiz: answers (slide 26)

1. **Navigation property:** a property that points to related entities (`Task.User`, `User.Tasks`) so C# code can walk the relationship. It is not a database column; the foreign key (`UserId`) is.
2. **`Include()`:** tells EF Core to load the related entities in the same query (a JOIN).
3. **`Select()`:** when you only need some fields, especially list endpoints. Fewer columns travel and no entity is built.
4. **Pagination:** returning huge lists wastes memory, network and database time and can freeze clients. Skip/Take returns one slice.
5. **N+1:** one query loads a list, then one extra query runs per item (1 + N round trips). Fix with `Include`, projection or a join.
6. **`AsNoTracking()`:** for read-only queries. Not when you plan to modify the entity and save.
7. **Transaction:** several operations succeed together or none do (atomicity): after a failure the database is as it was before.
8. **Too many indexes hurt writes:** each INSERT/UPDATE/DELETE must also update every index on the table, and indexes take storage.
9. **Inspect generated SQL:** log EF Core commands (`Microsoft.EntityFrameworkCore.Database.Command` at `Information`, already in `appsettings.Development.json`), `ToQueryString()` on a query, or SQL Server Profiler / Extended Events.

## Notes on the slides and the exercise sheet

- **`TaskStatus`** (slide 9) clashes with `System.Threading.Tasks.TaskStatus` (CS0104). This project uses `TaskItemStatus`.
- **Slide 5 and slide 12** are labelled "SQL / DDL" but contain C#.
- **Slide 7** returns entities with `Include`. Serialising those to JSON loops (`User → Tasks → User`), so the API maps to `UserResponse` DTOs.
- **Slide 4's `TaskItem`** omits several properties; the full entity is in `Models/TaskItem.cs`.
- **Slide 14** has no total count and orders by `Id` only. Real pagers need `totalCount`, and ordering by a non-unique column needs a unique tie-breaker (`ThenBy(Id)`), both included.
- **Slide 12's `Status.ToString()`** inside `Select` is fine: EF Core runs it on the result in C#.
- **Exercise sheet:** it stores `Status` as a string (`HasMaxLength(20)`) and names the date `CreatedAtUtc`; this course stores the enum as an integer (1/2/3) and the date as `CreatedAt`, so those lines are adapted. Its SQL sample would read `[t].[Status] <> 3` here, not `<> N'Completed'`.
- **Exercise sheet:** "each Task belongs to exactly one Category" but the code and the `"Uncategorized"` fallback allow no category. `CategoryId` is nullable here.
- **Exercise sheet:** the claim that `AsNoTracking` "cuts memory by ~50%" is not a fixed number; it depends on the query. Measure instead.
- **Namespaces:** the sheet uses `TaskMaster.Entities` / `.Data` / `.Services`; this project keeps `TaskMaster.Api.*` like Sessions 8-10.

## Not verified yet

Written without a .NET SDK, so it has **not been compiled or run**. The `Migrations/` folder is not included; you generate it. If `dotnet build` or a query fails, treat it as a bug in this sample.
