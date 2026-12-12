# Production readiness checklist (slide 22, homework slide 27)

The table is **generated** by `python3 scripts/production-readiness-check.py --markdown`. PASS means "the code or configuration shows it"; it
does not mean "good enough for your system". MANUAL items need a person.

| Slide 22 checklist item | Status | Evidence |
|-------------------------|--------|----------|
| Authentication and authorization | **PASS** | JWT bearer, policies in Program.cs, [Authorize] on controllers (Sessions 13-14) |
| Input validation | **PASS** | 24 validation attributes on the request DTOs (Session 14) |
| Global exception handling | **PASS** | ExceptionHandlingMiddleware / UseExceptionHandler in Program.cs; no catch block in any controller (slide 5) |
| Consistent error responses | **PASS** | ProblemDetails for 400/401/403/404/409/429/500 with a traceId (slides 8-9) |
| Structured logging | **PASS** | 21 log calls, none with interpolation; ILogger<T> in 7 classes (slides 12-16) |
| Trace / correlation id | **PASS** | X-Trace-Id header, {TraceId} log scope, traceId in every problem response (slide 17) |
| No secrets in source control | **PASS** | no Jwt:Key and no password in appsettings.json / appsettings.Production.json (the dev and test keys are throw-away values) |
| HTTPS | **PASS** | redirection + HSTS outside Development (Session 14) |
| Correct CORS | **PASS** | explicit origins from configuration (Session 14) |
| Developer exception page is never used | **PASS** | slide 21 |
| Production does not return exception details | **PASS** | IncludeExceptionDetails is false, and it is honoured only in Development anyway |
| Failure-practice endpoints are off in production | **PASS** | /debug/fail exists only in Development with the flag on |
| Sensible production log levels | **PASS** | Logging:LogLevel:Default is 'Warning' in appsettings.Production.json (never Debug/Trace; slide 21) |
| Logs are structured (JSON) in production | **PASS** | console JSON formatter with scopes, so {TraceId} is a searchable field (slide 16) |
| Database connection resilience | **PASS** | retry on transient errors; the transaction runs inside an execution strategy (slide 21) |
| Health endpoints for monitoring | **PASS** | /health/live and /health/ready (slide 21) |
| Automated tests | **PASS** | 146 test methods in tests/ (Session 15 + 16) |
| Database migrations / deployment process | **MANUAL** | migrations folder is not committed (students generate it with dotnet ef); the deployment process itself needs a human decision |
| Monitoring and alerting | **MANUAL** | health endpoints and structured logs exist; WHO is alerted, on what, and where logs are shipped is an operations decision |

## Before the first real deployment (not checkable from source)

- [ ] **Secrets:** `Jwt__Key` and the connection string come from a vault or the host's environment, never a file in Git.
- [ ] **Environment:** `ASPNETCORE_ENVIRONMENT=Production` (the Production settings file then applies: JSON logs, `Warning` by default).
- [ ] **CORS:** `Cors__AllowedOrigins__0` is the real frontend origin. Check the startup log for the "AllowedOrigins is empty" warning.
- [ ] **HTTPS:** a valid certificate; if a reverse proxy terminates TLS, forwarded headers are configured (the rate limiter keys on the client IP).
- [ ] **Database:** migrations applied by the deployment pipeline (`dotnet ef migrations bundle`), not by the app at startup; a backup exists.
- [ ] **Logs:** the JSON console output is collected somewhere searchable, kept for a defined time, and readable only by people who need it.
- [ ] **Alerts:** someone is notified when `/health/ready` fails, when the rate of `Error` entries rises, or when 5xx responses rise.
- [ ] **Smoke test:** run `scripts/error-smoke-test.sh` against a **Development** copy. The `/debug/fail` endpoints must return 404 on the production instance.
- [ ] **Tests:** `dotnet test` is green in the pipeline, with SQL Server available, so the integration tests are not Skipped.
