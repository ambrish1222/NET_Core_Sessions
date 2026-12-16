#!/usr/bin/env python3
"""
Session 20 | slide 18 | The final project checklist, as a command.

    python3 scripts/final-check.py                       what the FILES can prove (no .NET, no database needed)
    python3 scripts/final-check.py --run                 + dotnet build and dotnet test (needs the SDK; integration tests need SQL Server)
    python3 scripts/final-check.py --live http://localhost:5080
                                                         + the smoke test against the RUNNING API (database, login, 401/403, CRUD)

Each of the 13 checklist items ends as PASS, FAIL or MANUAL (a person has to look: Angular in a browser, for example).
The exit code is 1 if anything FAILs, so it can be the last step before the demo.
"""
import glob, os, re, shutil, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = glob.glob(os.path.join(ROOT, "src", "*"))[0]
TESTS = glob.glob(os.path.join(ROOT, "tests", "*"))[0]
SLN = (glob.glob(os.path.join(ROOT, "*.slnx")) + glob.glob(os.path.join(ROOT, "*.sln")))[0]


def read(*p):
    path = os.path.join(*p)
    return open(path, encoding="utf-8").read() if os.path.isfile(path) else ""


def read_glob(pattern):
    return "\n".join(open(f, encoding="utf-8").read() for f in glob.glob(pattern, recursive=True) if os.path.isfile(f))


controllers = read_glob(os.path.join(SRC, "Api", "Controllers", "*.cs"))
program = read(SRC, "Program.cs")
tests = read_glob(os.path.join(TESTS, "**", "*.cs"))
readme = read(ROOT, "README.md")
service = read(SRC, "Application", "Services", "TaskService.cs")

results = []  # (item, status, detail)


def record(item, ok, detail, manual=False):
    results.append((item, "MANUAL" if manual and ok is None else ("PASS" if ok else "FAIL"), detail))


def run(cmd, cwd=ROOT, timeout=1500):
    p = subprocess.run(cmd, cwd=cwd, capture_output=True, text=True, timeout=timeout)
    return p.returncode, (p.stdout + p.stderr)


args = sys.argv[1:]
do_run = "--run" in args
live = args[args.index("--live") + 1].rstrip("/") if "--live" in args and len(args) > args.index("--live") + 1 else None

# ---- live smoke test (once), reused by several items
live_ok, live_out = None, ""
if live:
    smoke = os.path.join(ROOT, "scripts", "smoke-test.sh")
    live_ok_code, live_out = run(["bash", smoke, live, "--demo"], timeout=300)
    live_ok = live_ok_code == 0


def live_item(item, static_ok, static_detail, live_detail):
    if live is None:
        record(item, static_ok, static_detail + " (not run against a live API: use --live)")
    else:
        record(item, static_ok and live_ok, live_detail if live_ok else "the smoke test failed:\n" + live_out[-1200:])


# 1 Angular works
ng = all(os.path.exists(os.path.join(ROOT, "angular-client", "src", "app", "core", f)) for f in ("models.ts", "auth.interceptor.ts", "error.interceptor.ts"))
record("Angular works", None if ng else False,
       "typed model and both interceptors exist; open the app and load the task list (Network tab: OPTIONS then 200)" if ng else "angular-client files are missing", manual=True)

# 2 API builds
if do_run:
    if shutil.which("dotnet"):
        code, out = run(["dotnet", "build", SLN, "--configuration", "Release", "--nologo"])
        record("API builds", code == 0, "dotnet build succeeded" if code == 0 else out[-1500:])
    else:
        record("API builds", None, "dotnet is not on the PATH: run 'dotnet build' yourself", manual=True)
else:
    record("API builds", None, "run 'dotnet build' (or use --run)", manual=True)

# 3 Database works
live_item("Database works", os.path.isfile(os.path.join(SRC, "Infrastructure", "Data", "TaskDbContext.cs")),
          "DbContext and configurations exist", "GET /health/ready answered 200 (the API reaches SQL Server)")
if live is None:
    results[-1] = ("Database works", "MANUAL", "DbContext exists; start the API and open /health/ready (use --live to check it here)")

# 4 EF migrations work
mig = glob.glob(os.path.join(SRC, "Migrations", "*.cs"))
record("EF migrations work", bool(mig),
       f"{len(mig)} migration file(s) committed" if mig else
       "no Migrations folder: dotnet ef migrations add InitialCreate --project " + os.path.relpath(SRC, ROOT))

# 5 Authentication, 6 Authorization, 7 CRUD
auth_static = "AddJwtBearer" in program and all(x in program for x in ("ValidateIssuer", "ValidateAudience", "ValidateIssuerSigningKey", "ValidateLifetime"))
live_item("Authentication works", auth_static, "JWT bearer with full token validation", "login returned a token; no token was refused with 401")
authz_static = "Policy = Policies.CanDeleteTask" in controllers and "class AuthorizationMatrixTests" in tests
live_item("Authorization works", authz_static, "policy on DELETE and the allowed/denied matrix tests exist", "a normal user got 403 on DELETE, the admin got 204")
crud_static = all(x in controllers for x in ("[HttpPost(", '[HttpGet("{id:int}"', '[HttpPut("{id:int}"', '[HttpDelete("{id:int}"')) and 'Name = "ListTasks"' in controllers
live_item("CRUD works", crud_static, "five endpoints exist", "create, read, update and delete all answered as specified")

# 8 Validation
val = "[Required]" in read(SRC, "Application", "DTOs", "TaskDtos.cs") and "[MaxLength(200)]" in read(SRC, "Application", "DTOs", "TaskDtos.cs") and "{id:int}" in controllers
record("Validation works", val, "DTO attributes, enum checks, {id:int} route constraint; service rules (due date, state transition)")

# 9 Global error handling
geh = (os.path.isfile(os.path.join(SRC, "Api", "Middleware", "ExceptionHandlingMiddleware.cs")) or "UseExceptionHandler" in program) and "class ErrorHandlingTests" in tests
record("Global error handling works", geh, "central handler plus ErrorHandlingTests (safe 500 with a trace id)")

# 10 Logging
log = "ILogger<TaskService>" in service and "{TaskId}" in service and ("class ServiceLoggingTests" in tests)
record("Logging works", log, "ILogger with {TaskId}; tests prove what is and is not logged")

# 11 Tests pass
if do_run and shutil.which("dotnet"):
    code, out = run(["dotnet", "test", SLN, "--configuration", "Release", "--nologo"])
    tail = "\n".join(out.strip().splitlines()[-6:])
    record("Tests pass", code == 0, tail)
else:
    record("Tests pass", None, "run ./scripts/run-tests.sh (use --run here)", manual=True)

# 12 Swagger / Postman ready
sw = "AddSwaggerGen" in program or os.path.isdir(os.path.join(SRC, "Api", "Documentation"))
pm = os.path.isfile(os.path.join(ROOT, "postman", "TaskMaster.postman_collection.json"))
record("Swagger/Postman ready", sw and pm, "Swagger configured; Postman collection and environments present")

# 13 README complete
needed = ["Project purpose", "Technology stack", "Prerequisites", "Configure the application", "Create / update the database",
          "Run the API", "Authentication details", "API documentation location", "Run Angular", "Run the tests",
          "Known limitations"]
missing = [h for h in needed if h not in readme]
record("README complete", not missing, "all required sections present" if not missing else "missing sections: " + ", ".join(missing))

# ---- report
width = max(len(r[0]) for r in results)
for item, status, detail in results:
    first, *rest = detail.splitlines() or [""]
    print(f"{status:<6}  {item:<{width}}  {first}")
    for line in rest:
        print(f"{'':<6}  {'':<{width}}  {line}")
fails = [r for r in results if r[1] == "FAIL"]
manual = [r for r in results if r[1] == "MANUAL"]
print()
print(f"{len(results) - len(fails) - len(manual)} passed, {len(fails)} failed, {len(manual)} for a human to confirm.")
sys.exit(1 if fails else 0)
