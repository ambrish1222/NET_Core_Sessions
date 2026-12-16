# Feedback, next steps and wrap-up (Session 20, slides 20-23)

## Feedback discussion (slide 20)

Answer each in two or three sentences; the trainer uses them to improve the course.

1. What was easiest to understand?
2. What was most difficult?
3. Which topic needs more practice? (Tick: dependency injection / async / EF Core and SQL / JWT and policies / testing / Angular integration / deployment)
4. Which part of the Task API would you refactor? (Candidates from this project: `Program.cs` into extension methods; owner-scoped reads; a refresh-token flow; separate projects per layer.)
5. What would you like to learn next? (Suggested areas: advanced SQL, performance, distributed systems, cloud deployment, observability, CI/CD.)

## What to learn next (slide 21), in a sensible order

| Step | Topic | Build it on this project |
|------|-------|--------------------------|
| 1 | Advanced C# and modern language features | Records for DTOs, pattern matching, primary constructors, `required` members |
| 2 | ASP.NET Core advanced middleware | Write an idempotency or request-timing middleware; endpoint filters; output caching |
| 3 | Advanced EF Core and SQL performance | Read the generated SQL, execution plans, covering indexes, compiled queries, keyset paging |
| 4 | Redis / caching | Cache the paged task list; invalidate on write; measure before and after |
| 5 | OpenTelemetry and distributed tracing | Replace the home-made trace id by W3C trace context; export to a collector |
| 6 | Docker and containers | The `Dockerfile` and `docker-compose.yml` here are the starting point |
| 7 | CI/CD pipelines | `.github/workflows/ci.yml`: finish the deploy step for your host |
| 8 | Azure / AWS deployment | App Service or Container Apps, Key Vault, managed SQL |
| 9 | Microservices | Only after a monolith that hurts: split on a business boundary, not a layer |
| 10 | System design | Capacity, consistency, failure modes: the "10x traffic" question, formally |

**Your next goal (slide 23):** build another real-world API **independently**, from requirements to a production-ready solution:
write the requirements first, choose the layers, configure environments, add tests, write the README, deploy it, smoke test it.

## Final takeaways (slide 22)

- Build APIs in clear layers; keep controllers thin.
- Put business rules in the application/domain layer.
- Use EF Core carefully and understand the SQL it generates.
- Secure the API at the server.
- Test important behaviour automatically.
- Log enough to troubleshoot without leaking sensitive data.
- Treat deployment and configuration as part of engineering, not an afterthought.

## The path you completed (slide 23)

C# fundamentals -> ASP.NET Core -> REST APIs -> SQL Server -> EF Core -> Security -> Testing -> Documentation -> Integration -> Deployment.
