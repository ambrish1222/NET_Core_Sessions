#!/usr/bin/env python3
"""
Session 19 | slide 25 | Capstone gap analysis, automated where a file can answer the question.

    python3 scripts/capstone-check.py          (needs only Python 3; no .NET, no database)

Prints "complete" or "needs work" for the ten areas of the slide, each with the evidence it looked for. It reads files,
so it can say "the 401 test EXISTS", never "the 401 test PASSES": for that, run ./scripts/run-tests.sh.
Exit code 1 if any area needs work, so it can be a pipeline step.
"""
import glob, json, os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = glob.glob(os.path.join(ROOT, "src", "*"))[0]
TESTS = glob.glob(os.path.join(ROOT, "tests", "*"))[0]


def read(*parts):
    path = os.path.join(*parts)
    return open(path, encoding="utf-8").read() if os.path.isfile(path) else ""


def read_glob(pattern):
    return "\n".join(open(p, encoding="utf-8").read() for p in glob.glob(pattern, recursive=True) if os.path.isfile(p))


def exists(*parts):
    return os.path.exists(os.path.join(*parts))


controllers = read_glob(os.path.join(SRC, "Api", "Controllers", "*.cs"))
program = read(SRC, "Program.cs")
service = read(SRC, "Application", "Services", "TaskService.cs")
entity = read(SRC, "Domain", "Entities", "TaskItem.cs")
dtos = read(SRC, "Application", "DTOs", "TaskDtos.cs")
tests = read_glob(os.path.join(TESTS, "**", "*.cs"))
readme = read(ROOT, "README.md")
postman = read(ROOT, "postman", "TaskMaster.postman_collection.json")

areas = []


def area(name, checks):
    """checks: list of (description, bool). The area is complete when every check holds."""
    areas.append((name, checks))


area("Architecture", [
    ("Domain / Application / Infrastructure / Api folders", all(exists(SRC, d) for d in ("Domain", "Application", "Infrastructure", "Api"))),
    ("a test enforces the dependency direction (ArchitectureRulesTests)", "class ArchitectureRulesTests" in tests),
    ("controllers do not use the DbContext", "DbContext" not in controllers),
])
area("Database", [
    ("DbContext with entity configurations", exists(SRC, "Infrastructure", "Data", "TaskDbContext.cs") and exists(SRC, "Infrastructure", "Data", "Configurations")),
    ("relationship Tasks -> Users configured", "HasForeignKey" in read_glob(os.path.join(SRC, "Infrastructure", "Data", "Configurations", "*.cs"))),
    ("an index for the list query", "HasIndex" in read_glob(os.path.join(SRC, "Infrastructure", "Data", "Configurations", "*.cs"))),
    ("a Migrations folder is committed", exists(SRC, "Migrations")),
])
area("CRUD", [
    (f"{verb} endpoint", pattern in controllers) for verb, pattern in
    (("POST", "[HttpPost(Name"), ("GET list", '[HttpGet(Name = "ListTasks")'), ("GET by id", '[HttpGet("{id:int}"'),
     ("PUT", '[HttpPut("{id:int}"'), ("DELETE", '[HttpDelete("{id:int}"'))
] + [
    ("controllers return DTOs, not entities", "TaskItem" not in controllers),
    ("list is paginated", "PageSize" in dtos and "[Range(1, 50)]" in dtos),
    ("the entity has the capstone fields (Description, UpdatedAt, CreatedBy)",
     all(f in entity for f in ("Description", "UpdatedAt", "CreatedByUserId"))),
])
area("Authentication", [
    ("login endpoint", "login" in read_glob(os.path.join(SRC, "Api", "Controllers", "AuthController.cs")).lower()),
    ("JWT bearer configured", "AddJwtBearer" in program),
    ("issuer, audience, signature and lifetime validated", all(x in program for x in ("ValidateIssuer", "ValidateAudience", "ValidateIssuerSigningKey", "ValidateLifetime"))),
    ("controllers are [Authorize]d", "[Authorize]" in controllers),
    ("the creator comes from the token, not the request", "CreatedByUserId = _currentUser.UserId" in service),
])
area("Authorization", [
    ("policy on DELETE", 'Policy = Policies.CanDeleteTask' in controllers),
    ("ownership rule in the service (403)", "ForbiddenException" in service),
    ("allowed AND denied scenarios tested", "class AuthorizationMatrixTests" in tests),
])
area("Validation", [
    ("[Required] and [MaxLength] on the title", "[Required]" in dtos and "[MaxLength(200)]" in dtos),
    ("status and priority limited to the enum values", "EnumDataType" in dtos),
    ("malformed identifiers rejected by route constraint ({id:int})", "{id:int}" in controllers),
    ("business rules in the service (due date, state transition)", "Due date cannot be in the past" in service and "cannot be moved back" in service),
    ("validation failures are one consistent 400", "ProblemDetails" in read_glob(os.path.join(SRC, "Api", "Errors", "*.cs"))),
])
area("Error handling", [
    ("global handler", exists(SRC, "Api", "Middleware", "ExceptionHandlingMiddleware.cs") or "UseExceptionHandler" in program),
    ("trace id on every response", "X-Trace-Id" in read_glob(os.path.join(SRC, "Api", "Middleware", "*.cs"))),
    ("no try/catch in controllers", not re.search(r"\bcatch\s*[({]", re.sub(r"//.*", "", controllers))),
    ("tests for the error contract", "class ErrorHandlingTests" in tests),
])
area("Logging", [
    ("ILogger in the service", "ILogger<TaskService>" in service),
    ("TaskId in the messages", "{TaskId}" in service),
    ("a test proves secrets are not logged", "class ServiceLoggingTests" in tests or "class LoggingBehaviourTests" in tests),
])
area("Tests", [
    ("unit tests for the service", exists(TESTS, "Unit", "TaskServiceTests.cs")),
    ("integration tests for the endpoints", exists(TESTS, "Integration", "TasksApiTests.cs")),
    ("authentication / authorization tests", exists(TESTS, "Integration", "AuthenticationTests.cs") and exists(TESTS, "Integration", "AuthorizationMatrixTests.cs")),
    ("negative cases (validation failures)", "Throws" in read(TESTS, "Unit", "TaskServiceTests.cs")),
])
area("Angular integration", [
    ("API service with a typed model", exists(ROOT, "angular-client", "src", "app", "core", "models.ts")),
    ("token interceptor", exists(ROOT, "angular-client", "src", "app", "core", "auth.interceptor.ts")),
    ("error interceptor", exists(ROOT, "angular-client", "src", "app", "core", "error.interceptor.ts")),
    ("CORS configured for the frontend origin", "AllowedOrigins" in program and "WithOrigins" in program),
])
area("Swagger / Postman / README", [
    ("Swagger configured", "AddSwaggerGen" in program or exists(SRC, "Api", "Documentation")),
    ("Postman collection", "item" in postman),
    ("README documents run, test and configuration", all(h in readme for h in ("Run the API", "Run the tests", "Configure"))),
])

# ------------------------------------------------------------------ report
needs_work = 0
for name, checks in areas:
    done = all(ok for _, ok in checks)
    needs_work += 0 if done else 1
    print(f"{'complete' if done else 'NEEDS WORK':<11}  {name}")
    for text, ok in checks:
        if not ok or "-v" in sys.argv:
            print(f"             {'ok  ' if ok else 'MISSING'}  {text}")

print()
print(f"{len(areas) - needs_work} of {len(areas)} areas complete. (Run with -v to list every check; run ./scripts/run-tests.sh to see the tests PASS.)")
sys.exit(1 if needs_work else 0)
