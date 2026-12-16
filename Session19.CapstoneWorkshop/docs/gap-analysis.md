# Capstone gap analysis (slide 25)

Run `python3 scripts/capstone-check.py -v` for the machine-checkable part. The table below is the review of this project:
**complete** or **needs work**, the evidence, and what was done about it.

| Area | Verdict | Evidence | Gap and action |
|------|---------|----------|----------------|
| Architecture | complete | Four layers; `ArchitectureRulesTests` fails the build on a wrong dependency | Two documented exceptions in the API layer (error mapper, health check) |
| Database | **needs work** | `TaskDbContext`, configurations, FK `Tasks.UserId`, index `(Status, DueDate)` | **No `Migrations/` folder in the download.** Run `dotnet ef migrations add InitialCreate --project src/TaskMaster.Api.Session19` and commit it. This is the one gap the author cannot close for you (it needs the SDK and your database) |
| CRUD | complete | Five endpoints, DTOs, pagination (`pageSize` 1-50) | **Closed in this session:** the capstone field list (slide 6) had no `Description`, `UpdatedAt` or `CreatedBy`; see "The worked improvement" |
| Authentication | complete | JWT with issuer/audience/signature/lifetime validation, 15 minute lifetime | The creator is now recorded from the token (slide 14). No refresh token (future work) |
| Authorization | complete | Policy `CanDeleteTask`, ownership rule, role-permission map in configuration | Reads are not owner-scoped: any signed-in user can read every task (shared board, deliberate; `docs/code-review.md` finding 7) |
| Validation | complete | Attributes + service rules + `{id:int}` + one 400 contract | `Description` limited to 2000 characters |
| Error handling | complete | Global handler, trace id, no try/catch in controllers | None |
| Logging | complete | One line per request with `{TraceId}`; `{TaskId}` in service messages; nothing sensitive | None |
| Tests | complete (run them) | Unit: services, security, errors, configuration, architecture. Integration: endpoints, 401/403 matrix | The author has not run them; `./scripts/run-tests.sh` is yours to run. Integration tests need SQL Server |
| Angular integration | complete | Typed service, interceptors, CORS, `cors-demo/` | The sample client lists tasks; it does not edit `description` yet (extension exercise 3) |

## The worked improvement (the slide 26 exercise, done once as an example)

**Weak area chosen:** the capstone's data model. Slide 6 lists `Description`, `CreatedBy`, `CreatedAt`, `UpdatedAt`; the API had
only `CreatedAt`. The interesting part is `CreatedBy`: slide 14 says *never trust a user ID supplied by the client when it
should come from the authenticated identity*.

| Layer | Change |
|-------|--------|
| Domain | `TaskItem.Description`, `UpdatedAt`, `CreatedByUserId` |
| EF Core | `Description` `HasMaxLength(2000)`. `CreatedByUserId` is a plain column **without** a foreign key: a second FK from Tasks to Users gives SQL Server two cascade paths, and an audit column should not stop you deleting a user |
| DTOs | `Description` (max 2000) on both requests; the response adds `description`, `updatedAt`, `createdByUserId`. **No request has `CreatedByUserId`/`UpdatedAt`** |
| Service | `CreateAsync` sets the creator from `ICurrentUser`; `UpdateAsync` sets `UpdatedAt` and never touches the creator; blank descriptions become `null` |
| Tests | `CapstoneTaskFieldsTests` (13 cases, no database); the pinned OpenAPI contract test lists the three new response properties |
| Postman | Folder 5: sends `createdByUserId: 999` and asserts the API ignores it |
| Angular | `models.ts` |

**Database impact.** Three nullable columns: `Description nvarchar(2000)`, `UpdatedAt datetime2`, `CreatedByUserId int`. Add a
migration (`dotnet ef migrations add CapstoneTaskFields`); existing rows keep `NULL`.

**Explain to the trainer:** what changed, why `CreatedBy` is not in the request, why no foreign key, how you verified it
(unit test, then Swagger/Postman, then `verify-db-state.sql`).
