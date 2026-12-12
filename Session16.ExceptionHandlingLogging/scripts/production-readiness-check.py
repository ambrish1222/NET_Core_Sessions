#!/usr/bin/env python3
"""Session 16 | Exercise 2 (slide 24), homework (slide 27) and the checklist (slide 22).

Reads the SOURCE CODE and configuration (regular expressions, not a compiler) and reports:
  1. LOG CALLS      string interpolation instead of {Placeholders}; passwords/tokens/secrets as log arguments; Console.WriteLine.
  2. LEAK SCAN      code that can put exception text, stack traces or developer pages into a response.
  3. CHECKLIST      the slide 22 checklist: PASS / FAIL for what code can prove, MANUAL for what only a human can judge.

It helps you look; it does not replace looking. A runtime check of the same ideas is in the test project
(LoggingBehaviourTests, ErrorHandlingTests).

Usage:  python3 scripts/production-readiness-check.py [--markdown] [project-folder]
Exit code 1 when a log/leak finding is not in scripts/production-readiness.allow, or a checklist item FAILS.
"""
import json
import os
import re
import sys

SKIP_DIRS = {"bin", "obj", ".git", ".vs", "Migrations", "node_modules", "TestResults"}
args = [a for a in sys.argv[1:] if not a.startswith("--")]
MARKDOWN = "--markdown" in sys.argv
ROOT = os.path.abspath(args[0]) if args else os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = os.path.join(ROOT, "src")
TESTS = os.path.join(ROOT, "tests")


def walk(base, *exts):
    for folder, dirs, names in os.walk(base):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        for name in names:
            if name.endswith(exts):
                yield os.path.join(folder, name)


def rel(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def read(path):
    with open(path, encoding="utf-8", errors="replace") as handle:
        return handle.read()


def strip_strings(code):
    """Replace the content of string literals with nothing, so words INSIDE message text are not mistaken for identifiers."""
    code = re.sub(r'\$?@?"(?:[^"\\]|\\.)*"', '""', code)
    return re.sub(r"'(?:[^'\\]|\\.)'", "''", code)


def call_text(text, start):
    """From the '(' at `start`, return the text up to the matching ')'."""
    depth, i, in_str = 0, start, False
    while i < len(text):
        ch = text[i]
        if in_str:
            if ch == "\\":
                i += 1
            elif ch == '"':
                in_str = False
        elif ch == '"':
            in_str = True
        elif ch == "(":
            depth += 1
        elif ch == ")":
            depth -= 1
            if depth == 0:
                return text[start:i + 1]
        i += 1
    return text[start:]


# ------------------------------------------------------------------------------------------------------------
# allow list
# ------------------------------------------------------------------------------------------------------------
allow = []
allow_file = os.path.join(ROOT, "scripts", "production-readiness.allow")
if os.path.exists(allow_file):
    for raw in read(allow_file).splitlines():
        raw = raw.strip()
        if not raw or raw.startswith("#"):
            continue
        if "|" in raw:
            pattern, reason = [p.strip() for p in raw.split("|", 1)]
            allow.append((pattern, reason))


def allowed(path, line_text):
    for pattern, reason in allow:
        if re.search(pattern, path) or re.search(pattern, line_text):
            return reason
    return None


# ------------------------------------------------------------------------------------------------------------
# 1. log calls
# ------------------------------------------------------------------------------------------------------------
LOG_CALL = re.compile(r'\b_?(?:logger|log)\.(?:Log(?:Trace|Debug|Information|Warning|Error|Critical)|Log)\s*\(')
SENSITIVE_IDENT = re.compile(r'(?i)\b\w*(?:password|passwd|secret|token|authorization|bearer|apikey|connectionstring|passwordhash|signingkey)\w*\b')
LOGGING_OK_IDENT = re.compile(r'(?i)^(?:traceid|tokenid|tokenservice)$')

log_findings = []   # (file, line, label, snippet, allowed_reason)
log_calls = 0
files_with_logger = set()

for path in walk(SRC, ".cs"):
    text = read(path)
    if re.search(r'ILogger<', text):
        files_with_logger.add(rel(path))
    for match in LOG_CALL.finditer(text):
        log_calls += 1
        start = match.end() - 1
        call = call_text(text, start)
        line = text[:match.start()].count("\n") + 1
        first_line = text.splitlines()[line - 1].strip()
        no_strings = strip_strings(call)

        if re.search(r'\$"|\$@"', call):
            log_findings.append((rel(path), line, "string interpolation in a log call (use {Placeholders})", first_line))
        if re.search(r'"\s*\+|\+\s*"', call):
            log_findings.append((rel(path), line, "string concatenation in a log call (use {Placeholders})", first_line))
        for ident in SENSITIVE_IDENT.findall(no_strings):
            if not LOGGING_OK_IDENT.match(ident):
                log_findings.append((rel(path), line, f"sensitive-looking argument '{ident}'", first_line))
                break
        if re.search(r'\.ToString\(\)', no_strings) and re.search(r'(?i)(ex|exception|request|headers)\b', no_strings):
            log_findings.append((rel(path), line, "ToString() of an exception/request/headers in a log call (pass the exception object instead)", first_line))

for path in walk(SRC, ".cs"):
    for number, line in enumerate(read(path).splitlines(), 1):
        if re.search(r'\bConsole\.Write(?:Line)?\s*\(', line) and not line.strip().startswith("//"):
            log_findings.append((rel(path), number, "Console.WriteLine instead of ILogger", line.strip()))

# ------------------------------------------------------------------------------------------------------------
# 2. leak scan
# ------------------------------------------------------------------------------------------------------------
LEAK_PATTERNS = [
    ("developer exception page (prints stack traces and source)", re.compile(r'UseDeveloperExceptionPage')),
    ("sensitive data logging switched on (writes parameter values)", re.compile(r'EnableSensitiveDataLogging')),
    ("detailed EF errors switched on", re.compile(r'EnableDetailedErrors')),
    ("stack trace used in code", re.compile(r'\.StackTrace\b')),
    ("exception text written into a response", re.compile(r'(?:WriteAsJsonAsync|Problem|BadRequest|StatusCode|Json|Ok|Content)\s*\(.*\b(?:ex|exception|e)\.(?:Message|ToString\(\))')),
    ("exception message put into response data", re.compile(r'Extensions\[[^\]]+\]\s*=\s*\w*\.?\w*(?:ex|exception)\.(?:Message|ToString)')),
    ("Detail = ex.Message", re.compile(r'Detail\s*=\s*\w+\.Message')),
]

leak_findings = []
for path in walk(SRC, ".cs"):
    for number, line in enumerate(read(path).splitlines(), 1):
        stripped = line.strip()
        if stripped.startswith("//") or stripped.startswith("///"):
            continue
        for label, pattern in LEAK_PATTERNS:
            if pattern.search(line):
                leak_findings.append((rel(path), number, label, stripped))
                break

# ------------------------------------------------------------------------------------------------------------
# 3. checklist
# ------------------------------------------------------------------------------------------------------------
def code_only(text):
    """Source without // comments, so a comment that MENTIONS UseDeveloperExceptionPage() is not mistaken for a call."""
    return "\n".join(re.sub(r'//.*$', '', line) for line in text.splitlines())


def src_text(*names):
    return "\n".join(code_only(read(p)) for p in walk(SRC, ".cs") if any(n in p.replace(os.sep, "/") for n in names))


program = ""
for candidate in walk(SRC, "Program.cs"):
    program = read(candidate)
all_src = src_text("")
controllers = src_text("/Controllers/")
dtos = src_text("/DTOs/")

app_settings = {}
for path in walk(SRC, ".json"):
    name = os.path.basename(path)
    if name.startswith("appsettings"):
        try:
            app_settings[name] = json.loads(read(path))
        except ValueError:
            app_settings[name] = {}


def setting(file, *keys):
    node = app_settings.get(file, {})
    for key in keys:
        if not isinstance(node, dict) or key not in node:
            return None
        node = node[key]
    return node


test_methods = sum(len(re.findall(r'^\s*\[(?:SqlServer)?(?:Fact|Theory)\b', read(p), re.M)) for p in walk(TESTS, ".cs"))
validation_attrs = len(re.findall(r'\[(?:Required|Range|MaxLength|StringLength|MinLength|RegularExpression|EnumDataType)\b', dtos))

checks = []   # (item, status, evidence)


def check(item, ok, evidence, manual=False):
    checks.append((item, "MANUAL" if manual else ("PASS" if ok else "FAIL"), evidence))


check("Authentication and authorization",
      "AddJwtBearer" in program and "AddAuthorization" in program and "[Authorize" in controllers,
      "JWT bearer, policies in Program.cs, [Authorize] on controllers (Sessions 13-14)")
check("Input validation", validation_attrs >= 10, f"{validation_attrs} validation attributes on the request DTOs (Session 14)")
check("Global exception handling",
      ("ExceptionHandlingMiddleware" in program or "UseExceptionHandler" in program) and not re.search(r'\bcatch\s*[\({]', controllers),
      "ExceptionHandlingMiddleware / UseExceptionHandler in Program.cs; no catch block in any controller (slide 5)")
check("Consistent error responses", "AddProblemDetails" in program and "ProblemResponse" in all_src,
      "ProblemDetails for 400/401/403/404/409/429/500 with a traceId (slides 8-9)")
check("Structured logging",
      not any("interpolation" in f[2] or "concatenation" in f[2] for f in log_findings) and len(files_with_logger) >= 4,
      f"{log_calls} log calls, none with interpolation; ILogger<T> in {len(files_with_logger)} classes (slides 12-16)")
check("Trace / correlation id", "RequestContextMiddleware" in program and "traceId" in all_src,
      "X-Trace-Id header, {TraceId} log scope, traceId in every problem response (slide 17)")
check("No secrets in source control",
      setting("appsettings.json", "Jwt", "Key") is None and setting("appsettings.Production.json", "Jwt", "Key") is None
      and not re.search(r'(?i)password\s*=\s*[^;"\s]+', json.dumps({k: v for k, v in app_settings.items() if k not in ("appsettings.Development.json", "appsettings.Testing.json")})),
      "no Jwt:Key and no password in appsettings.json / appsettings.Production.json (the dev and test keys are throw-away values)")
check("HTTPS", "UseHttpsRedirection" in program and "UseHsts" in program, "redirection + HSTS outside Development (Session 14)")
check("Correct CORS", "AllowAnyOrigin" not in all_src and "WithOrigins(" in program, "explicit origins from configuration (Session 14)")
check("Developer exception page is never used", "UseDeveloperExceptionPage" not in all_src, "slide 21")
check("Production does not return exception details",
      setting("appsettings.json", "ErrorHandling", "IncludeExceptionDetails") is False
      and setting("appsettings.Production.json", "ErrorHandling", "IncludeExceptionDetails") is False
      and "IsDevelopment()" in src_text("ErrorResponder"),
      "IncludeExceptionDetails is false, and it is honoured only in Development anyway")
check("Failure-practice endpoints are off in production",
      setting("appsettings.json", "Diagnostics", "EnableFailureEndpoints") is False
      and setting("appsettings.Production.json", "Diagnostics", "EnableFailureEndpoints") is False,
      "/debug/fail exists only in Development with the flag on")
level = setting("appsettings.Production.json", "Logging", "LogLevel", "Default")
check("Sensible production log levels", level in ("Information", "Warning", "Error"),
      f"Logging:LogLevel:Default is {level!r} in appsettings.Production.json (never Debug/Trace; slide 21)")
check("Logs are structured (JSON) in production",
      setting("appsettings.Production.json", "Logging", "Console", "FormatterName") == "json",
      "console JSON formatter with scopes, so {TraceId} is a searchable field (slide 16)")
check("Database connection resilience", "EnableRetryOnFailure" in program and "CreateExecutionStrategy" in all_src,
      "retry on transient errors; the transaction runs inside an execution strategy (slide 21)")
check("Health endpoints for monitoring", "MapHealthChecks(\"/health/live\"" in program and "/health/ready" in program,
      "/health/live and /health/ready (slide 21)")
check("Automated tests", test_methods >= 50, f"{test_methods} test methods in tests/ (Session 15 + 16)")
has_migrations = any(os.path.isdir(os.path.join(folder, "Migrations")) for folder, _d, _n in os.walk(SRC))
check("Database migrations / deployment process", False,
      "migrations folder is " + ("present" if has_migrations else "not committed (students generate it with dotnet ef)") +
      "; the deployment process itself needs a human decision", manual=True)
check("Monitoring and alerting", False,
      "health endpoints and structured logs exist; WHO is alerted, on what, and where logs are shipped is an operations decision", manual=True)

# ------------------------------------------------------------------------------------------------------------
# apply allow list and print
# ------------------------------------------------------------------------------------------------------------
def classify(findings):
    open_, accepted = [], []
    for f in findings:
        reason = allowed(f[0], f[3])
        (accepted if reason else open_).append(f + (reason,))
    return open_, accepted


log_open, log_ok = classify(log_findings)
leak_open, leak_ok = classify(leak_findings)
failed = [c for c in checks if c[1] == "FAIL"]

if MARKDOWN:
    print("| Slide 22 checklist item | Status | Evidence |")
    print("|-------------------------|--------|----------|")
    for item, status, evidence in checks:
        print(f"| {item} | **{status}** | {evidence} |")
    sys.exit(0)

print("=" * 78)
print(f"1. LOG CALLS   ({log_calls} calls in {len(files_with_logger)} classes)")
print("=" * 78)
for file, line, label, snippet, *reason in [f + (None,) for f in log_open] + [f for f in log_ok]:
    status = f"accepted: {reason[0]}" if reason and reason[0] else "REVIEW"
    print(f"{file}:{line}  {label}  -> {status}\n      {snippet[:110]}")
if not log_findings:
    print("nothing found")

print("\n" + "=" * 78)
print("2. LEAK SCAN   (exception text, stack traces, developer pages)")
print("=" * 78)
for file, line, label, snippet, *reason in [f + (None,) for f in leak_open] + [f for f in leak_ok]:
    status = f"accepted: {reason[0]}" if reason and reason[0] else "REVIEW"
    print(f"{file}:{line}  {label}  -> {status}\n      {snippet[:110]}")
if not leak_findings:
    print("nothing found")

print("\n" + "=" * 78)
print("3. PRODUCTION READINESS CHECKLIST (slide 22)")
print("=" * 78)
for item, status, evidence in checks:
    print(f"{status:<7}{item}\n       {evidence}")

problems = len(log_open) + len(leak_open) + len(failed)
print(f"\nResult: {sum(1 for c in checks if c[1]=='PASS')} pass, {len(failed)} fail, {sum(1 for c in checks if c[1]=='MANUAL')} manual; "
      f"{len(log_open) + len(leak_open)} finding(s) to review.")
sys.exit(1 if problems else 0)
