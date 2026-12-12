# The error contract (slides 8, 9, 19, 20)

Every error of this API is `application/problem+json` (RFC 9457 ProblemDetails) with the same fields, so a client needs **one** error parser.

```json
{
  "type": "https://taskmaster.example/errors/internal",
  "title": "An unexpected error occurred.",
  "status": 500,
  "detail": "Something went wrong on our side. Please quote the trace ID if you contact support.",
  "instance": "/api/tasks/5",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

`traceId` is also sent as the `X-Trace-Id` response header (on successful responses too) and is a field of every log entry written while that request ran. Give it to support; support searches the logs for it.

| Situation | Status | Who writes the `detail`? | Logged as | Exception in log? |
|-----------|--------|--------------------------|-----------|-------------------|
| Validation error (model binding) | 400 + `errors` | ASP.NET Core | not logged by us | no |
| Business rule (`ArgumentException`) | 400 | **our** code, written for the client | Warning | no |
| Malformed request, body too large | 400 / 413 | fixed text | Warning | no |
| No or invalid token | 401 | fixed text (status-code pages) | by the auth middleware | no |
| Authenticated but not allowed | 403 | our message, or fixed text for a policy | Warning | no |
| Task / user not found | 404 | fixed text; the service logs a Warning with `{TaskId}` | Warning | no |
| Stale `rowVersion`, constraint violation | 409 | our message / fixed text | Warning | no |
| Too many requests | 429 + `Retry-After` | fixed text | by the rate limiter | no |
| **Anything unexpected** | **500** | **never the exception: a generic text** | **Error** | **yes, with stack trace** |
| Client hung up | 499, no body | - | Information | no |

## Rules enforced in code (`ApiErrorMapper`, `ErrorResponder`)

1. Only text **we wrote for the client** may appear in a 4xx `detail`. `ArgumentException` qualifies, but **only the exact type**: `ArgumentNullException` and friends come from framework code and become a 500.
2. A 500 never contains the exception message, type, stack trace, file path or connection string.
3. The `instance` is the request **path** only. The query string may contain tokens and is never written to a response or a log line.
4. `ErrorHandling:IncludeExceptionDetails` adds the exception **type and message** (never the stack trace) to 5xx responses, and only when the environment is Development.
5. A database timeout or deadlock is a system error (500), not a "conflict": only SQL Server error numbers 547, 2601 and 2627 (foreign key / unique violations) map to 409.
6. If the response has already started, nothing can be changed: the error is logged and the connection aborted.

## Two ways to do the same thing

| `ErrorHandling:Mode` | How | Slides |
|----------------------|-----|--------|
| `Middleware` (default) | our `ExceptionHandlingMiddleware`: one try/catch around the rest of the pipeline | 10-11 |
| `BuiltIn` | `app.UseExceptionHandler()` + `GlobalExceptionHandler : IExceptionHandler` | 7 |

Both call the same `ErrorResponder`, and every error test runs against both modes. Differences worth knowing: the built-in middleware writes its own Error log entry too (so you may see one failure twice), and it resets the response before the handler runs: check in a browser that the CORS headers still arrive on a 500 before you choose it.
