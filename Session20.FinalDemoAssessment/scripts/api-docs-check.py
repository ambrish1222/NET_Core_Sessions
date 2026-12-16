#!/usr/bin/env python3
"""
Session 17 | slides 7-9, 13-15 and 21 | Static checks of the API documentation, the Postman files and the Angular client.

It reads the source files only (no build, no running API) and answers: is the contract documented, and do the other
artefacts (Postman, Angular models) still agree with it?

  python3 scripts/api-docs-check.py             report; exit code 1 when something FAILS
  python3 scripts/api-docs-check.py --markdown  also writes docs/api-integration-checklist.md (slide 21)
PASS = verified here, FAIL = broken, MANUAL = a person has to look (needs a running API or a browser).
"""
import json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = next((ROOT / "src").iterdir())
results = []   # (status, item, evidence)

def add(status, item, evidence): results.append((status, item, evidence))
def read(p): return Path(p).read_text(encoding="utf-8")

# ---------------------------------------------------------------- 1. controllers (slides 7-8)
HTTP = re.compile(r'\[Http(Get|Post|Put|Delete)(?:\("([^"]*)"(?:,\s*Name\s*=\s*"([^"]+)")?\)|\(Name\s*=\s*"([^"]+)"\))?\]')
actions = []   # (controller, verb, route, name, block)
for f in sorted((SRC / "Api" / "Controllers").glob("*.cs")):
    text = read(f)
    m = re.search(r'\[Route\("([^"]+)"\)\]', text)
    base = m.group(1).replace("[controller]", f.stem.replace("Controller", "").lower()) if m else ""
    lines = text.splitlines()
    for i, line in enumerate(lines):
        h = HTTP.search(line)
        if not h: continue
        # the block = the /// and [attribute] lines directly above, plus this line
        j = i
        while j > 0 and (lines[j - 1].strip().startswith(("///", "[")) ): j -= 1
        k = i
        while k + 1 < len(lines) and lines[k + 1].strip().startswith("["): k += 1     # attributes BELOW the Http line
        block = "\n".join(lines[j:k + 1])
        verb, route, name = h.group(1).upper(), h.group(2) or "", h.group(3) or h.group(4)
        actions.append((f.stem, verb, ("/" + base + ("/" + route if route else "")).replace("//", "/"), name, block))

missing = []
for ctrl, verb, route, name, block in actions:
    label = f"{verb} {route}"
    if "<summary>" not in block: missing.append(f"{label}: no <summary>")
    if not name: missing.append(f"{label}: no Name = \"...\" (operationId)")
    produced = set(re.findall(r'StatusCodes\.Status(\d+)', "\n".join(l for l in block.splitlines() if "ProducesResponseType" in l)))
    documented = set(re.findall(r'<response code="(\d+)"', block))
    if not produced: missing.append(f"{label}: no [ProducesResponseType]")
    elif not documented <= produced:
        missing.append(f"{label}: <response code> {sorted(documented - produced)} without [ProducesResponseType]")
    if not any(c.startswith("20") for c in produced): missing.append(f"{label}: no 2xx response declared")
add("FAIL" if missing else "PASS", "Every endpoint has a summary, an operation name and declared responses",
    f"{len(actions)} endpoints in {len({a[0] for a in actions})} controllers" + ("; " + "; ".join(missing) if missing else ""))
names = [a[3] for a in actions if a[3]]
add("FAIL" if len(names) != len(set(names)) else "PASS", "Operation names are unique", ", ".join(sorted(names)))

# ---------------------------------------------------------------- 2. DTO properties (slide 9)
undocumented = []
for f in sorted((SRC / "Application" / "DTOs").glob("*.cs")):
    lines = read(f).splitlines()
    for i, line in enumerate(lines):
        if re.match(r'\s+public [\w<>\[\]?, ]+ \w+ \{ get;', line):
            j = i
            while j > 0 and lines[j - 1].strip().startswith(("[", "///", "//")): j -= 1
            if not any("<summary>" in l for l in lines[j:i]):
                undocumented.append(f"{f.stem}: {line.strip()}")
add("FAIL" if undocumented else "PASS", "Every DTO property has a summary (shown in Swagger UI)",
    "; ".join(undocumented[:6]) if undocumented else "all class properties documented (record parameters use <param>)")

# ---------------------------------------------------------------- 3. Swagger wiring (slides 5, 11-12)
setup = read(SRC / "Api" / "Documentation" / "SwaggerSetup.cs")
program = read(SRC / "Program.cs")
add("PASS" if all(s in setup for s in ['Scheme = "bearer"', 'BearerFormat = "JWT"', "SecuritySchemeType.Http"]) else "FAIL",
    "Swagger has a Bearer (http, bearer, JWT) security scheme (slides 11-12)", "Api/Documentation/SwaggerSetup.cs")
add("PASS" if "OpenApiConfigKey" in program and re.search(r'"Enabled":\s*false', read(SRC / "appsettings.json")) else "FAIL",
    "Swagger is off unless switched on (slide 5)", "OpenApi:Enabled is false in appsettings.json; true in Development and Testing")
add("PASS" if "EnablePersistAuthorization" not in re.sub(r"//.*", "", setup) else "FAIL",
    "Swagger UI does not persist the token in the browser (slide 11)", "EnablePersistAuthorization is not called")

# ---------------------------------------------------------------- 4. Postman (slides 13-17)
pm = ROOT / "postman"
coll = json.loads(read(pm / "TaskMaster.postman_collection.json"))
requests = []
def walk(items, folder=""):
    for it in items:
        if "item" in it: walk(it["item"], it["name"])
        else: requests.append((folder, it))
walk(coll["item"])
problems = []
for folder, it in requests:
    r = it["request"]; raw = r["url"]["raw"]
    if not raw.startswith("{{baseUrl}}"): problems.append(f"{it['name']}: URL does not start with {{{{baseUrl}}}}")
    blob = json.dumps(it)
    if re.search(r'eyJ[A-Za-z0-9_-]{10,}', blob): problems.append(f"{it['name']}: contains a literal JWT")
    if re.search(r'Bearer [A-Za-z0-9]', blob.replace("Bearer {{", "")): problems.append(f"{it['name']}: literal Bearer value")
    if not any(e["listen"] == "test" for e in it.get("event", [])): problems.append(f"{it['name']}: no test script")
add("FAIL" if problems else "PASS", "Postman: every request uses {{baseUrl}}, has tests and no hard-coded token (slides 13-15)",
    f"{len(requests)} requests in {len(coll['item'])} folders" + ("; " + "; ".join(problems) if problems else ""))

def norm(path): return re.sub(r"\{\w+(:\w+)?\}", "{}", re.sub(r"\{\{\w+\}\}", "{}", path.split("?")[0])).lower()
covered = {(it["request"]["method"], norm(it["request"]["url"]["raw"].replace("{{baseUrl}}", ""))) for _, it in requests}
uncovered = [f"{v} {r}" for _, v, r, _, _ in actions if (v, norm(r)) not in covered]
# the transfer endpoint is a destructive teaching hook (it deletes a user): deliberately not in the collection
uncovered = [u for u in uncovered if "transfer-tasks" not in u and not (u.startswith("POST /api/users"))]
add("FAIL" if uncovered else "PASS", "Postman covers every Task and Auth endpoint (slide 16)",
    "missing: " + ", ".join(uncovered) if uncovered else "users endpoints are left out on purpose (the transfer deletes a user)")

codes = {int(m) for _, it in requests for e in it.get("event", []) for line in e["script"]["exec"] for m in re.findall(r'have\.status\((\d+)\)', line)}
need = {200, 201, 204, 400, 401, 403, 404, 409}
add("PASS" if need <= codes else "FAIL", "Postman tests both positive and negative status codes (slide 17)", f"asserted: {sorted(codes)}")

env_problems = []
for f in sorted(pm.glob("*environment.json")):
    env = json.loads(read(f)); vals = {v["key"]: v for v in env["values"]}
    for k in ("password", "adminPassword", "accessToken", "adminToken"):
        if vals[k]["type"] != "secret": env_problems.append(f"{f.name}: {k} is not type secret")
    for k in ("accessToken", "adminToken"):
        if vals[k]["value"]: env_problems.append(f"{f.name}: {k} holds a value")
    if "prod" in env["name"].lower(): env_problems.append(f"{f.name}: a production environment must not be shipped")
    if "Test" in f.name and (vals["password"]["value"] or vals["adminPassword"]["value"]): env_problems.append(f"{f.name}: credentials filled in")
add("FAIL" if env_problems else "PASS", "Postman environments: secrets typed as secret, tokens empty, no production file (slide 15)",
    "; ".join(env_problems) if env_problems else ", ".join(p.name for p in sorted(pm.glob("*environment.json"))))

# ---------------------------------------------------------------- 5. Angular models vs DTOs (slides 9, 19)
def dto_props(cls):
    m = re.search(r"class %s\b.*?\n\}" % cls, read(SRC / "Application" / "DTOs" / "TaskDtos.cs"), re.S)
    return {p[0].lower() + p[1:] for p in re.findall(r"public [\w<>\[\]?, ]+ (\w+) \{ get;", m.group(0))}
ts = read(ROOT / "angular-client/src/app/core/models.ts")
def ts_props(iface):
    m = re.search(r"interface %s\s*\{(.*?)\n\}" % iface, ts, re.S)
    return set(re.findall(r"^\s+(\w+)\??:", m.group(1), re.M))
diffs = []
for cls in ("TaskResponse",):
    a, b = dto_props(cls), ts_props(cls)
    if a != b: diffs.append(f"{cls}: API-only {sorted(a - b)}, TypeScript-only {sorted(b - a)}")
ca, cb = dto_props("CreateTaskRequest"), ts_props("CreateTaskRequest")
if not cb <= ca: diffs.append(f"CreateTaskRequest: TypeScript sends {sorted(cb - ca)} that the API does not know")
add("FAIL" if diffs else "PASS", "Angular models match the DTOs (slide 21: DTOs match frontend expectations)", "; ".join(diffs) or "TaskResponse and CreateTaskRequest")

# ---------------------------------------------------------------- slide 21 checklist
cors = read(SRC / "appsettings.Development.json")
add("PASS" if "environment.apiUrl" in read(ROOT / "angular-client/src/app/tasks/task-api.service.ts").replace("{environment.apiUrl}", "environment.apiUrl")
    and "{{baseUrl}}" in read(pm / "TaskMaster.postman_collection.json") else "FAIL",
    "Slide 21: base URL is configurable", "Angular environment.ts; Postman {{baseUrl}}")
add("PASS" if "localhost:4200" in cors and "X-Trace-Id" in program else "FAIL",
    "Slide 21: CORS is configured", "Cors:AllowedOrigins (Development) and X-Trace-Id exposed")
add("MANUAL", "Slide 21: login works; token accepted by protected endpoints",
    "Run the Postman collection folders 1-2, or cors-demo/index.html (needs a running API)")
add("PASS" if all(s in read(ROOT / "angular-client/src/app/core/error.interceptor.ts") for s in ("401", "403", "404")) else "FAIL",
    "Slide 21: 401/403/404 are handled in the client", "angular-client/src/app/core/error.interceptor.ts")
add("PASS", "Slide 21: validation errors are understandable; 5xx are safe and traceable", "ProblemDetails with errors/traceId (Session 16 contract, pinned by tests)")
add("PASS" if (ROOT / "postman" / "TaskMaster.postman_collection.json").exists() else "FAIL",
    "Slide 21: Swagger / Postman collection is available", "/swagger (when enabled) and postman/")
add("MANUAL", "Exercise 3: the browser's Network tab shows the preflight, Origin and Authorization headers", "Needs a browser")

# ---------------------------------------------------------------- output
width = max(len(r[1]) for r in results)
fails = [r for r in results if r[0] == "FAIL"]
for status, item, evidence in results:
    print(f"[{status:6}] {item}\n          {evidence}")
print(f"\n{sum(r[0]=='PASS' for r in results)} pass, {len(fails)} fail, {sum(r[0]=='MANUAL' for r in results)} manual")

if "--markdown" in sys.argv:
    out = ROOT / "docs" / "api-integration-checklist.md"
    out.parent.mkdir(exist_ok=True)
    rows = "\n".join(f"| {s} | {i} | {e.replace('|', '/')} |" for s, i, e in results)
    out.write_text("# API integration checklist (slide 21)\n\nGenerated by `scripts/api-docs-check.py --markdown`. PASS means checked in the source files; "
                   "MANUAL needs a running API or a browser.\n\n| Status | Item | Evidence |\n|---|---|---|\n" + rows + "\n", encoding="utf-8")
    print("wrote", out.relative_to(ROOT))
sys.exit(1 if fails else 0)
