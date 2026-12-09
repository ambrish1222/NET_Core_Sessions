#!/usr/bin/env python3
"""Session 14 | Exercise 3 (slide 23) | A small, honest security review of THIS project's source code.

What it does
  1. Endpoint matrix : every controller action and minimal-API endpoint, with the authorization that protects it.
  2. Secret scan     : hard-coded passwords, keys and tokens in .cs / .json / .yml / .http files (values are masked).
  3. Logging scan    : code that could write Authorization headers, tokens or passwords to a log.
  4. Config checks   : AllowAnyOrigin, disabled token validation, HTTPS/HSTS, middleware order.

What it is NOT: a replacement for a real review or a security scanner. It reads text with regular expressions,
so it can miss things and flag harmless ones. Treat it as a checklist helper, then READ the code.

Usage:  python3 scripts/security-review.py [--markdown] [project-folder]
Exit code 1 when an endpoint looks unprotected, a check fails, or a secret is found that is not in scripts/security-review.allow.
"""
import os
import re
import sys

SKIP_DIRS = {"bin", "obj", ".git", ".vs", "Migrations", "node_modules"}
args = [a for a in sys.argv[1:] if not a.startswith("--")]
MARKDOWN = "--markdown" in sys.argv
ROOT = os.path.abspath(args[0]) if args else os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))


def files(*exts):
    for folder, dirs, names in os.walk(ROOT):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        for name in names:
            if name.endswith(exts):
                yield os.path.join(folder, name)


def rel(path):
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def read(path):
    with open(path, encoding="utf-8", errors="replace") as handle:
        return handle.read()


def mask(value):
    value = value.strip()
    return (value[:3] + "***") if len(value) > 3 else "***"


# --------------------------------------------------------------------------------------------------------------
# 1. Endpoint matrix
# --------------------------------------------------------------------------------------------------------------
ATTR = re.compile(r'^\s*\[\s*(Http(?:Get|Post|Put|Delete|Patch)|Route|Authorize|AllowAnonymous|EnableRateLimiting)\b(?:\((.*)\))?\s*\]\s*$')
CLASS = re.compile(r'public\s+(?:sealed\s+)?class\s+(\w+)Controller\b')
ACTION = re.compile(r'public\s+(?:async\s+)?[\w<>\[\]?,.\s]+?\s+(\w+)\s*\(')


def describe_authorize(raw):
    if not raw:
        return "authenticated"
    parts = []
    roles = re.search(r'Roles\s*=\s*([^,)]+)', raw)
    policy = re.search(r'Policy\s*=\s*([^,)]+)', raw)
    if roles:
        parts.append("role " + roles.group(1).strip().split(".")[-1].strip('"'))
    if policy:
        parts.append("policy " + policy.group(1).strip().split(".")[-1].strip('"'))
    return " + ".join(parts) if parts else "authenticated"


def first_string(raw):
    match = re.search(r'"([^"]*)"', raw or "")
    return match.group(1) if match else ""


endpoints = []   # (verb, path, access, extras, source)

for path in files("Controller.cs"):
    lines = read(path).splitlines()
    pending = []
    class_attrs, controller = [], None
    for number, line in enumerate(lines, 1):
        stripped = line.strip()
        attr = ATTR.match(line)
        if attr:
            pending.append((attr.group(1), attr.group(2) or ""))
            continue
        klass = CLASS.search(line)
        if klass:
            controller, class_attrs, pending = klass.group(1), pending, []
            continue
        if controller and pending and ACTION.search(stripped) and "(" in stripped:
            verbs = [(n, a) for n, a in pending if n.startswith("Http")]
            if verbs:
                verb = verbs[0][0][4:].upper()
                template = first_string(verbs[0][1])
                route = next((first_string(a) for n, a in class_attrs if n == "Route"), "")
                route = route.replace("[controller]", controller.lower())
                full = "/" + "/".join(p for p in (route.strip("/"), template.strip("/")) if p)

                names = [n for n, _ in pending]
                class_auth = [describe_authorize(a) for n, a in class_attrs if n == "Authorize"]
                method_auth = [describe_authorize(a) for n, a in pending if n == "Authorize"]
                class_anon = any(n == "AllowAnonymous" for n, _ in class_attrs)

                if "AllowAnonymous" in names or (class_anon and not method_auth):
                    access = "PUBLIC (AllowAnonymous)"
                elif class_auth or method_auth:
                    # Both the class rule and the method rule must pass; "authenticated" is implied by any other rule.
                    rules = [r for r in class_auth + method_auth if r != "authenticated"]
                    access = " + ".join(rules) if rules else "authenticated"
                    if rules:
                        access = "authenticated + " + access
                else:
                    access = "UNPROTECTED"
                extras = "rate limited" if "EnableRateLimiting" in names else ""
                endpoints.append((verb, full, access, extras, f"{rel(path)}:{number}"))
            pending = []
            continue
        if stripped and not stripped.startswith("//") and not stripped.startswith("///"):
            pending = [] if not stripped.startswith("[") else pending

# Minimal APIs in Program.cs
program = os.path.join(ROOT, "Program.cs")
if os.path.exists(program):
    text = read(program)
    for match in re.finditer(r'app\.Map(Get|Post|Put|Delete|Patch)\(\s*"([^"]+)"', text):
        tail = text[match.end(): match.end() + 900]
        statement = tail.split("\napp.", 1)[0]
        protected = ".RequireAuthorization" in statement
        line_no = text[: match.start()].count("\n") + 1
        endpoints.append((match.group(1).upper(), match.group(2),
                          "authenticated" if protected else "PUBLIC (minimal API, no RequireAuthorization)",
                          "", f"Program.cs:{line_no}"))

unprotected = [e for e in endpoints if e[2] == "UNPROTECTED"]
public_eps = [e for e in endpoints if e[2].startswith("PUBLIC")]

# --------------------------------------------------------------------------------------------------------------
# 2. Secret scan
# --------------------------------------------------------------------------------------------------------------
allow = []
allow_file = os.path.join(ROOT, "scripts", "security-review.allow")
if os.path.exists(allow_file):
    for raw in read(allow_file).splitlines():
        raw = raw.split("#", 1)[0].strip() if not raw.strip().startswith("#") else ""
        if "|" in raw:
            pattern, reason = [p.strip() for p in raw.split("|", 1)]
            allow.append((pattern, reason))
        elif raw:
            allow.append((raw, "allowed"))

SECRET_PATTERNS = [
    ("password in connection string / setting", re.compile(r'(?i)\b(?:password|pwd)\s*=\s*([^;"\'\s]{3,})')),
    ("secret-like JSON value", re.compile(r'(?i)"(?:\w*password|\w*secret|\w*apikey|\w*api_key|key|token)"\s*:\s*"([^"]{6,})"')),
    ("secret-like C# assignment", re.compile(r'(?i)\b\w*(?:password|secret|apikey|signingkey)\w*\s*=\s*"([^"{$][^"]{3,})"')),
    ("password hashed from a literal", re.compile(r'\.Hash\(\s*"([^"]+)"\s*\)')),
    ("compose password", re.compile(r'(?i)_PASSWORD\s*:\s*"?([^"\s]+)"?')),
    ("JWT-looking token", re.compile(r'(eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]*)')),
]

findings = []
for path in files(".cs", ".json", ".yml", ".yaml", ".http", ".sh", ".config"):
    for number, line in enumerate(read(path).splitlines(), 1):
        if "{{" in line or line.strip().startswith(("//", "#", "///")):
            continue
        for label, pattern in SECRET_PATTERNS:
            match = pattern.search(line)
            if match:
                reason = next((why for pat, why in allow if re.search(pat, rel(path))), None)
                findings.append((rel(path), number, label, mask(match.group(1)), reason))
                break

unexpected_secrets = [f for f in findings if f[4] is None]

# --------------------------------------------------------------------------------------------------------------
# 3. Logging scan
# --------------------------------------------------------------------------------------------------------------
LOG_PATTERNS = [
    ("reads the Authorization header", re.compile(r'Headers\s*\[\s*"Authorization"\s*\]|Headers\.Authorization|GetTokenAsync')),
    ("logs something token/password-like", re.compile(r'(?i)Log(?:Trace|Debug|Information|Warning|Error|Critical)\s*\(.*\b(?:token|password|authorization|bearer|secret)\b')),
    ("Console output of token/password", re.compile(r'(?i)Console\.Write(?:Line)?\s*\(.*\b(?:token|password|authorization)\b')),
    ("HTTP logging enabled", re.compile(r'AddHttpLogging|UseHttpLogging')),
]
log_findings = []
for path in files(".cs"):
    for number, line in enumerate(read(path).splitlines(), 1):
        if line.strip().startswith(("//", "///")):
            continue
        for label, pattern in LOG_PATTERNS:
            if pattern.search(line):
                log_findings.append((rel(path), number, label))

# --------------------------------------------------------------------------------------------------------------
# 4. Config checks
# --------------------------------------------------------------------------------------------------------------
program_text = read(program) if os.path.exists(program) else ""
all_cs = "\n".join(read(p) for p in files(".cs"))
checks = []


def check(name, ok, detail):
    checks.append((name, ok, detail))


check("No AllowAnyOrigin / wildcard CORS", not re.search(r'AllowAnyOrigin|SetIsOriginAllowed\s*\(\s*_\s*=>\s*true', all_cs),
      "CORS must list exact origins (slide 13)")
check("CORS uses an explicit origin list", "WithOrigins(" in program_text, "policy.WithOrigins(...) found in Program.cs")
check("CORS does not allow any header or method", "AllowAnyHeader" not in all_cs and "AllowAnyMethod" not in all_cs,
      "WithHeaders/WithMethods name only what is needed (slide 22)")
check("Token validation is on", all(flag not in all_cs for flag in
      ("ValidateIssuer = false", "ValidateAudience = false", "ValidateLifetime = false", "ValidateIssuerSigningKey = false")),
      "issuer, audience, lifetime and signature are validated")
check("HTTPS redirection and HSTS", "UseHttpsRedirection" in program_text and "UseHsts" in program_text,
      "slide 14")
check("Rate limiting configured", "AddRateLimiter" in program_text and "UseRateLimiter" in program_text, "slide 17")
check("Security headers middleware used", "SecurityHeadersMiddleware" in program_text, "slide 16")


def position(token):
    return program_text.find(token)


order = [position(t) for t in ("app.UseCors(", "app.UseAuthentication(", "app.UseAuthorization(", "app.MapControllers(")]
check("Middleware order: CORS < Authentication < Authorization < MapControllers",
      all(o >= 0 for o in order) and order == sorted(order), "a preflight request has no token, so CORS must come first")
check("Exception details are not returned to clients", "ex.Message" not in
      "".join(l for l in all_cs.splitlines(True) if "StatusCodes.Status500" in l) and "StackTrace" not in all_cs,
      "500 responses are generic with a traceId")
check("Jwt:Key is not in appsettings.json", not re.search(r'"Key"\s*:', read(os.path.join(ROOT, "appsettings.json")))
      if os.path.exists(os.path.join(ROOT, "appsettings.json")) else True, "the key comes from User Secrets / environment")

failed_checks = [c for c in checks if not c[1]]

# --------------------------------------------------------------------------------------------------------------
# Output
# --------------------------------------------------------------------------------------------------------------
if MARKDOWN:
    print("| Method | Path | Access | Notes |")
    print("|--------|------|--------|-------|")
    for verb, path, access, extras, source in sorted(endpoints, key=lambda e: (e[1], e[0])):
        print(f"| {verb} | `{path}` | {access} | {extras} |")
    sys.exit(0)

print("=" * 78)
print("1. ENDPOINT MATRIX   (slide 19; look for UNPROTECTED and PUBLIC)")
print("=" * 78)
for verb, path, access, extras, source in sorted(endpoints, key=lambda e: (e[1], e[0])):
    flag = "  <-- REVIEW" if access == "UNPROTECTED" else ""
    print(f"{verb:<7}{path:<44}{access}{(' | ' + extras) if extras else ''}{flag}")
print(f"\n{len(endpoints)} endpoints, {len(public_eps)} public, {len(unprotected)} unprotected.")

print("\n" + "=" * 78)
print("2. SECRET SCAN       (values masked; 'allowed' entries come from scripts/security-review.allow)")
print("=" * 78)
for file, number, label, masked, reason in findings:
    status = f"allowed: {reason}" if reason else "REVIEW"
    print(f"{file}:{number}  {label}  [{masked}]  -> {status}")
if not findings:
    print("nothing found")

print("\n" + "=" * 78)
print("3. LOGGING SCAN      (Authorization headers, tokens, passwords)")
print("=" * 78)
for file, number, label in log_findings:
    print(f"{file}:{number}  {label}")
if not log_findings:
    print("nothing found")

print("\n" + "=" * 78)
print("4. CONFIG CHECKS")
print("=" * 78)
for name, ok, detail in checks:
    print(f"{'PASS' if ok else 'FAIL'}  {name}  ({detail})")

problems = len(unprotected) + len(unexpected_secrets) + len(failed_checks) + len(log_findings)
print("\nResult: " + ("nothing to review." if problems == 0 else f"{problems} item(s) to review."))
sys.exit(1 if (unprotected or unexpected_secrets or failed_checks) else 0)
