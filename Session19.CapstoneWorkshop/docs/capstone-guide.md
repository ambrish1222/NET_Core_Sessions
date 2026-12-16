# Capstone guide: the complete Task API (Session 19, slides 3-12)

## 1. Capstone requirements (slide 3) and where each one lives

| Requirement | Endpoint / behaviour | Implemented in | Proven by |
|-------------|---------------------|----------------|-----------|
| Authenticate | `POST /api/auth/login` returns a JWT | `AuthController`, `AuthService`, `JwtTokenService` | `AuthenticationTests`, `SecurityComponentTests` |
| View tasks | `GET /api/tasks` (filter, sort, page), `GET /api/tasks/{id}` | `TasksController`, `TaskRepository.GetPagedAsync` | `TasksApiTests`, `TaskServiceTests` |
| Create tasks | `POST /api/tasks` -> 201 + `Location` | `TaskService.CreateAsync` | `TaskServiceTests`, `CapstoneTaskFieldsTests`, `TasksApiTests` |
| Update tasks | `PUT /api/tasks/{id}` -> 204 / 404 / 409 | `TaskService.UpdateAsync`, `RowVersion` | `TaskServiceTests`, `TasksApiTests` |
| Delete tasks when authorized | `DELETE /api/tasks/{id}` (policy `CanDeleteTask`) -> 204 / 401 / 403 / 404 | `TasksController`, `Policies` | `AuthorizationMatrixTests` |
| Predictable validation/error responses | one `application/problem+json` contract with a `traceId` | `ErrorResponder`, `ApiErrorMapper`, DTO attributes | `ErrorHandlingTests`, `ErrorResponderTests` |
| Use the API from Angular | typed service + token and error interceptors, CORS | `angular-client/`, `cors-demo/`, CORS in `Program.cs` | `DeploymentSmokeTests` (preflight), `scripts/smoke-test.sh --demo` |

## 2. Target architecture (slide 4)

```
Angular -> ASP.NET Core Web API -> Authentication / Authorization -> Controllers
        -> Application / Service layer -> EF Core / Persistence -> SQL Server
```

## 3. Solution structure (slide 5)

The slide suggests `Domain / Application / Infrastructure / API / Tests`. This project has exactly that, in one API project plus a test project:

```
src/TaskMaster.Api.Session19/
  Domain/           TaskItem, User, enums, constants, exceptions         depends on nothing
  Application/      DTOs, service interfaces and services, mapping       depends on Domain
  Infrastructure/   TaskDbContext, EF configurations, repositories, JWT  depends on Application + Domain
  Api/              controllers, middleware, error contract, health      depends on Application + Domain
tests/              Unit/, Integration/, Support/
```

"Keep dependencies flowing in one direction" and "no database code inside controllers" are enforced by
`ArchitectureRulesTests` (it reads the `using` lines of every file). Two API-layer files may know the persistence, on purpose:
`ApiErrorMapper` (turns `DbUpdateException` into 409/400) and `DatabaseHealthCheck` (the readiness probe). Adding a third is a
decision to write down in that test.

## 4. Build order: the ten steps of the workshop

Build in layers and verify each layer before the next (slide 29). "Verify" says what proves the layer works.

| Step | Slide | What | Verify |
|------|-------|------|--------|
| 1 Database and EF Core | 6-8 | Entities, relationships, `DbContext`, connection string, migration | `dotnet ef migrations add InitialCreate`, `dotnet ef database update`, then `scripts/verify-db-state.sql`: tables, the foreign key `Tasks.UserId`, the index `(Status, DueDate)` |
| 2 Repository / data access | 9 | Async EF methods, `CancellationToken`, `AsNoTracking()` for reads, projection to DTOs, pagination | `TaskRepository` |
| 3 Business logic | 10 | Rules, "does the referenced user exist", invalid state transitions, thin controllers | `TaskServiceTests` (no database) |
| 4 API endpoints | 11-12 | The five endpoints, DTOs, `CreatedAtAction` | Swagger; Postman folder 2 |
| 5 Validation | 13 | Required/length/enum attributes, `{id:int}` constraint, one 400 shape | Postman folder 3 |
| 6 Authentication | 14 | Login, JWT, claims identify the caller | Swagger **Authorize**; `GET /api/auth/me` |
| 7 Authorization | 15-16 | Policies and permissions, ownership rule | `AuthorizationMatrixTests` (allowed and denied) |
| 8 Global error handling | 17 | Central handler, safe 500 with trace id | `GET /debug/fail` in Development |
| 9 Logging | 18 | Levels, `{TaskId}`, never secrets | `ServiceLoggingTests` |
| 10 Automated tests | 19 | Unit + integration | `./scripts/run-tests.sh` |

## 5. The rules of the slides, as they appear in the code

- **Identity comes from the token (slide 14).** `TaskService.CreateAsync` sets `CreatedByUserId = _currentUser.UserId`; no request DTO has such a property. A client that sends `createdByUserId: 999` is ignored (Postman folder 5 proves it).
- **Status and priority are validated (slide 13).** `[EnumDataType]` on the DTOs rejects unknown values with 400; new tasks always start `Pending` (the server decides).
- **Invalid state transitions are prevented (slide 10).** A completed task cannot return to Pending (`TaskService.UpdateAsync`).
- **Do not solve a 403 by disabling authorization (slide 22).** Permissions are configuration (`Security:RolePermissions`), the check is a policy.
- **Do not use unrestricted CORS as a workaround (slide 23).** Exact origins, no `*` (`EnvironmentConfigurationFilesTests`).
