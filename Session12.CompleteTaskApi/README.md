# TaskMaster.Api: Session 12 Project

**Complete Task API with EF Core** (Week 3, Session 12). The end of Week 3: one API, connected end to end, from HTTP request to SQL Server and back. It pulls together Sessions 8-11 and adds DTO validation, a transaction, optimistic concurrency, an API testing checklist and troubleshooting notes.

```
HTTP client
   ↓
TasksController / UsersController     reads the request, calls a service, picks the status code
   ↓
ITaskService → TaskService            application rules, DTO ↔ entity mapping (no HTTP, no EF Core)
   ↓
ITaskRepository → TaskRepository      EF Core queries and SaveChangesAsync (no HTTP)
   ↓
TaskDbContext
   ↓
SQL Server
```

## Quick start

Requirements: .NET 10 SDK, SQL Server (LocalDB / Developer / `docker compose up -d`), `dotnet tool install --global dotnet-ef --version 10.0.0`.

```bash
# Mac/Linux/Docker only: keep the password out of source control (see appsettings.json for the Windows default)
dotnet user-secrets set "ConnectionStrings:TaskDb" "Server=localhost,1433;Database=TaskDbSession12;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"

dotnet ef migrations add InitialCreate
dotnet ef database update
# run scripts/sample-data.sql in SSMS / Azure Data Studio, then:
dotnet run
```

Open `http://localhost:5080/swagger`, run the requests in `TaskMaster.Api.http`, or run the checklist as a script: `./scripts/smoke-test.sh`.

## Project structure (slide 4)

```
Domain/
  Entities/        TaskItem, User
  Enums/           TaskItemStatus, TaskPriority
  Exceptions/      ConcurrencyConflictException
Application/
  DTOs/            TaskDtos (Create/Update/Response/ListQuery/PagedResult), UserDtos
  Interfaces/      ITaskService, IUserService, ITaskRepository, IUserRepository, IUnitOfWork
  Services/        TaskService, UserService
  Mapping/         TaskMapping (entity → TaskResponse, used inside Select)
Infrastructure/
  Data/            TaskDbContext, Configurations/ (Fluent API)
  Repositories/    TaskRepository, UserRepository, UnitOfWork
Api/
  Controllers/     TasksController, UsersController
  Middleware/      ExceptionHandlingMiddleware
Program.cs         DI registration + pipeline
```

The folders are the layers; the namespaces start with `TaskMaster.Api.` (`Api/Controllers` uses `TaskMaster.Api.Controllers`).
The rule: **dependencies point inward.** Controllers know services; services know repository *interfaces*; only `Infrastructure` knows EF Core.

## Slide map

| Slides | Topic | Where |
|--------|-------|-------|
| 3-4 | Architecture, structure | this README, folders above |
| 5-6 | Entity and DbContext review | `Domain/Entities/TaskItem.cs`, `Infrastructure/Data/TaskDbContext.cs` |
| 7-9 | Repository: what it does, GetAll, Add | `Infrastructure/Repositories/TaskRepository.cs` |
| 10-12 | Service, create, update | `Application/Services/TaskService.cs` |
| 13-15 | Controller: results to HTTP | `Api/Controllers/TasksController.cs` |
| 16-17 | DTO validation | `Application/DTOs/TaskDtos.cs` |
| 18-19 | Transactions | `UserService.TransferTasksAndDeleteUserAsync` + `UnitOfWork` |
| 20-21 | Concurrency, `RowVersion` | `TaskItem.RowVersion`, `TaskRepository.UpdateAsync`, `.http` requests 23-26 |
| 22 | API testing checklist | `TaskMaster.Api.http`, `scripts/smoke-test.sh` |
| 23 | Troubleshooting | table below, `/health/db` |
| 24-26 | Exercises | below |
| 27-28 | Week 3 assessment and deliverable | below |

## Status codes (slide 13)

| Request | Result |
|---------|--------|
| GET list / GET existing | 200 |
| GET missing task | 404 |
| POST valid | 201 + `Location` header |
| POST invalid (`[Required]`, `[MaxLength]`, bad enum, `[Range]`) | 400 (automatic from `[ApiController]`) |
| POST/PUT with a business-rule problem or an unknown `UserId` in the body | 400 (service throws `ArgumentException`, middleware maps it) |
| PUT / DELETE existing | 204 |
| PUT / DELETE missing | 404 |
| PUT with a stale `rowVersion` | 409 |
| Unexpected failure | 500 (logged; the client sees a generic message) |

## Exercises: where the solutions are

**Exercise 1: End-to-end CRUD.** Requests 1-9 in `TaskMaster.Api.http`, or `./scripts/smoke-test.sh`. After each write run `SELECT * FROM dbo.Tasks;`.

**Exercise 2: User relationship.** Requests 10-15: create a user, assign a task, `GET /api/users/{id}` (user with tasks, `Include`), `GET /api/users/{id}/tasks`.
*Invalid `UserId`: 400 or 404?* It depends on **where** the id appears:
- `POST /api/tasks` with `"userId": 99999` in the **body** → **400**. The URL (`/api/tasks`) is valid; the *request content* refers to something that does not exist.
- `GET /api/users/99999/tasks` with the id in the **URL** → **404**. The resource you asked for does not exist.

(Some teams use 422 or 409 for the first case. What matters is being consistent and never returning 500.)

**Exercise 3: Improve the list API.** `GET /api/tasks?status=Pending&sortBy=DueDate&pageNumber=2&pageSize=5`. `TaskRepository.GetPagedAsync` filters, counts, sorts with a tie-breaker, pages with `Skip/Take`, projects to `TaskResponse` and uses `AsNoTracking`. Load more rows to see the effect, for example with Session 11's `bulk-data.sql` idea (100,000 rows).

## Concurrency in one minute (slides 20-21)

1. `GET /api/tasks/2` returns the task plus `rowVersion` (a base64 string). SQL Server changes that value on every update of the row.
2. `PUT` it back **with** `rowVersion`. EF Core sends `UPDATE ... WHERE Id = 2 AND RowVersion = <the value you read>`.
3. If someone else saved first, no row matches → EF Core throws `DbUpdateConcurrencyException` → the repository raises `ConcurrencyConflictException` → **409**. Nobody's change is silently lost.
4. After a successful `PUT` (204, no body) the old `rowVersion` is stale: `GET` again for the new one.
5. If you **omit** `rowVersion`, the last write wins. Optional on purpose, so the plain CRUD checklist still works.

## Troubleshooting (slide 23)

| Symptom | Likely cause | What to do |
|---------|--------------|------------|
| App fails at startup: `Connection string 'TaskDb' was not found` | missing setting | check `ConnectionStrings:TaskDb` or `ConnectionStrings__TaskDb` |
| `/health/db` fails, `SqlException` network/instance error | SQL Server not running or wrong server name/port | start it (`docker compose up -d`), check `Server=` |
| `Login failed for user` | wrong credentials or authentication mode | Windows auth only works on Windows; use SQL auth + User Secrets elsewhere |
| `Cannot open database "TaskDbSession12"` | database not created | `dotnet ef database update` |
| `Invalid object name 'Tasks'` | table missing | migrations not applied, or applied to another database |
| `Invalid column name 'RowVersion'` | database behind the model | add and apply a new migration |
| `Unable to resolve service for type ...` | missing DI registration | compare with `Program.cs` |
| `Unable to create a DbContext` when running `dotnet ef` | wrong project, or startup fails | run from this folder; fix the startup error first |
| Query returns unexpected rows | LINQ differs from what you meant | read the SQL logged in the console |
| Slow list | no index, no filter, no projection, no paging | check indexes and the execution plan |

## Week 3 assessment (slide 27) and deliverable (slide 28)

Use this checklist to prepare the 5-minute explanation:

- [ ] What EF Core does; `DbContext` and `DbSet`
- [ ] Create a migration (`dotnet ef migrations add ...`); check it is reproducible: delete the database, run `dotnet ef database update`, and the schema comes back
- [ ] Primary key (`Id`) and foreign key (`Task.UserId → User.Id`)
- [ ] A filtering LINQ query (`GetPagedAsync`)
- [ ] `AsNoTracking()` and `Include()`; why pagination matters; when a transaction is needed
- [ ] Trace one request: `POST /api/tasks` → `TasksController.Create` → `TaskService.CreateAsync` → `TaskRepository.AddAsync` → `TaskDbContext.SaveChangesAsync` → SQL Server `INSERT` → back up as `201 Created`

## Review quiz: answers (slide 29)

1. **Thin controller:** it only translates HTTP to a service call and back. Logic in controllers cannot be reused or tested without HTTP.
2. **Service must not return `IActionResult`:** that is an HTTP concept. The service returns DTOs, `bool` or `null` so it works for any caller, and the controller chooses the status code.
3. **DTOs instead of entities:** they control what comes in and goes out (no over-posting of `Id`/`Status`, no internal columns leaked), let the database change without breaking clients, and avoid JSON loops.
4. **Where EF Core belongs:** in the infrastructure/repository layer, behind interfaces.
5. **`SaveChangesAsync()`:** sends the pending INSERT/UPDATE/DELETE commands to the database (in one transaction) and fills in generated values such as `Id`.
6. **`AsNoTracking()`:** read-only queries skip change tracking (less memory and CPU). Not for entities you will modify and save.
7. **N+1:** one query for a list, then one extra query per item. Fix with `Include`, projection or a join.
8. **Transactions:** when several changes must succeed or fail together (`TransferTasksAndDeleteUserAsync`).
9. **Optimistic concurrency:** assume conflicts are rare, do not lock rows, but detect a conflicting update at save time (a version token in the `WHERE`) and refuse it (409).

## Homework before Week 4 (slide 30)

- [ ] Finish and test the API (`smoke-test.sh` all PASS, plus the manual `.http` requests)
- [ ] Clean up names and folders
- [ ] Review all CRUD endpoints and the error responses
- [ ] Verify migrations are reproducible
- [ ] Prepare the 5-minute architecture explanation

## Notes on the slides

- **`TaskStatus`** (slides 5, 11) clashes with `System.Threading.Tasks.TaskStatus` (CS0104). This project uses `TaskItemStatus` and keeps the enum values 1/2/3 so they match the SQL tables of Session 9.
- **Slides 12 and 15** are labelled "SQL / DDL" and slide 14 "JSON Payload", but all three are C#.
- **Slide 5's entity** has no `RowVersion`; slide 21 adds it. Here both are one class.
- **Slide 17's `CreateTaskRequest`** has no `UserId`; Exercise 2 needs one, so it was added.
- **Slide 14's `nameof(GetById)`** works because the action is named `GetById`. With `GetByIdAsync` (Session 8) ASP.NET Core would need `SuppressAsyncSuffixInActionNames = false`.
- **Slide 19** shows `_db` inside a service. This project moves the transaction into `UnitOfWork` so the service keeps no EF Core dependency, which is also the answer to quiz question 4.
- **Slide 21's `= []`** is a C# 12 collection expression; it compiles on .NET 8 and later.
- **Slide 4 lists no `Interfaces` for repositories.** They are in `Application/Interfaces` here, so the service depends only on abstractions.

## Not verified yet

Written without a .NET SDK, so it has **not been compiled or run**, and `smoke-test.sh` and the `.http` file have not been executed. The `Migrations/` folder is not included; you generate it in Exercise 2 of Session 10. If something fails, treat it as a bug in this sample.
