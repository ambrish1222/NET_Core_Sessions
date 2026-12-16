#!/usr/bin/env bash
# Session 18 | slides 5, 17 and 19 | Smoke test: "is the deployed API alive and does the main path work?"
#
#   ./scripts/smoke-test.sh http://localhost:5080              after every deployment
#   ./scripts/smoke-test.sh http://localhost:5080 --demo       + the extra checks for demo day (Swagger, CORS)
#
# Needs bash and curl only. Exit code 0 = everything passed, 1 = something failed (a pipeline stops on it).
#
# Accounts (environment variables). The defaults are the SEEDED DEMO USERS of Development/Staging, which are published
# in the README. In production those users do not exist (and must not): create two dedicated smoke-test accounts, one
# normal user and one holder of the tasks.delete permission, and pass their credentials from your secret store:
#   SMOKE_USER / SMOKE_PASSWORD               a normal user      (default meera / User@1234)
#   SMOKE_ADMIN_USER / SMOKE_ADMIN_PASSWORD   may delete tasks   (default asha / Admin@123)
#   SMOKE_ORIGIN                              the frontend origin for the CORS check (default http://localhost:4200)
#
# Slide 17 checklist -> step: reachable (1) | database (2) | authentication (3, 4) | GET (5) | create/update/delete
# (6, 7, 9) | authorization (8) | no unexpected 5xx (counted at the end). "Expected logs appear" and "Angular can reach
# the deployed API" are manual: the script reminds you.
set -uo pipefail

BASE_URL="${1:-}"
MODE="${2:-}"
if [[ -z "$BASE_URL" ]]; then
  echo "Usage: $0 <baseUrl> [--demo]   e.g. $0 http://localhost:5080" >&2
  exit 2
fi
BASE_URL="${BASE_URL%/}"

USER_NAME="${SMOKE_USER:-meera}";        USER_PASS="${SMOKE_PASSWORD:-User@1234}"
ADMIN_NAME="${SMOKE_ADMIN_USER:-asha}";  ADMIN_PASS="${SMOKE_ADMIN_PASSWORD:-Admin@123}"
ORIGIN="${SMOKE_ORIGIN:-http://localhost:4200}"

PASS=0; FAIL=0; SERVER_ERRORS=0
LAST_STATUS=""; LAST_BODY=""

ok()   { PASS=$((PASS+1)); printf '  \033[32mPASS\033[0m  %s\n' "$1"; }
bad()  { FAIL=$((FAIL+1)); printf '  \033[31mFAIL\033[0m  %s\n' "$1"; }
info() { printf '  \033[33mNOTE\033[0m  %s\n' "$1"; }

# call METHOD PATH [TOKEN] [JSON]  ->  sets LAST_STATUS and LAST_BODY
call() {
  local method="$1" path="$2" token="${3:-}" body="${4:-}"
  local args=(-s -m 20 -o /tmp/smoke_body.$$ -w '%{http_code}' -X "$method" "$BASE_URL$path")
  [[ -n "$token" ]] && args+=(-H "Authorization: Bearer $token")
  [[ -n "$body"  ]] && args+=(-H 'Content-Type: application/json' -d "$body")
  LAST_STATUS="$(curl "${args[@]}" 2>/dev/null || true)"
  [[ -z "$LAST_STATUS" ]] && LAST_STATUS="000"
  LAST_BODY="$(cat /tmp/smoke_body.$$ 2>/dev/null || true)"
  rm -f /tmp/smoke_body.$$
  [[ "$LAST_STATUS" =~ ^5 ]] && SERVER_ERRORS=$((SERVER_ERRORS+1))
  return 0
}

# expect "description" EXPECTED_STATUS
expect() {
  if [[ "$LAST_STATUS" == "$2" ]]; then ok "$1 -> $LAST_STATUS"
  else bad "$1 -> expected $2, got $LAST_STATUS ${LAST_BODY:0:160}"; fi
}

json_string() { printf '%s' "$LAST_BODY" | sed -n "s/.*\"$1\" *: *\"\\([^\"]*\\)\".*/\\1/p" | head -n1; }
json_number() { printf '%s' "$LAST_BODY" | sed -n "s/.*\"$1\" *: *\\([0-9][0-9]*\\).*/\\1/p" | head -n1; }

echo "Smoke test against $BASE_URL"

echo "1-2  Reachable and database connected"
call GET /health/live;  expect "GET /health/live (the process answers)" 200
call GET /health/ready; expect "GET /health/ready (the database answers)" 200

echo "3-4  Authentication"
call POST /api/auth/login "" "{\"username\":\"$USER_NAME\",\"password\":\"$USER_PASS\"}"
expect "POST /api/auth/login as $USER_NAME" 200
USER_TOKEN="$(json_string accessToken)"
[[ -z "$USER_TOKEN" ]] && bad "no accessToken in the login response; the steps that need a token are skipped"

call GET "/api/tasks"; expect "GET /api/tasks without a token (must be refused)" 401

if [[ -n "$USER_TOKEN" ]]; then
  echo "5-9  Tasks: read, create, update, authorization, delete"
  call GET "/api/tasks?pageSize=5" "$USER_TOKEN"; expect "GET /api/tasks with a token" 200

  call POST /api/tasks "$USER_TOKEN" '{"title":"Smoke test task (safe to delete)","priority":"Low"}'
  expect "POST /api/tasks (create)" 201
  TASK_ID="$(json_number id)"

  if [[ -n "$TASK_ID" ]]; then
    call PUT "/api/tasks/$TASK_ID" "$USER_TOKEN" '{"title":"Smoke test task (updated)","status":"InProgress","priority":"Low"}'
    expect "PUT /api/tasks/$TASK_ID (update own task)" 204

    call DELETE "/api/tasks/$TASK_ID" "$USER_TOKEN"
    expect "DELETE /api/tasks/$TASK_ID as a normal user (must be forbidden)" 403

    call POST /api/auth/login "" "{\"username\":\"$ADMIN_NAME\",\"password\":\"$ADMIN_PASS\"}"
    ADMIN_TOKEN="$(json_string accessToken)"
    if [[ "$LAST_STATUS" == "200" && -n "$ADMIN_TOKEN" ]]; then
      ok "POST /api/auth/login as $ADMIN_NAME -> 200"
      call DELETE "/api/tasks/$TASK_ID" "$ADMIN_TOKEN"; expect "DELETE /api/tasks/$TASK_ID as $ADMIN_NAME (cleanup)" 204
      call GET "/api/tasks/$TASK_ID" "$ADMIN_TOKEN";    expect "GET /api/tasks/$TASK_ID after the delete" 404
    else
      bad "login as $ADMIN_NAME -> $LAST_STATUS; the smoke task $TASK_ID was NOT deleted, remove it by hand"
    fi
  else
    bad "no task id in the create response; update/delete steps skipped"
  fi
fi

if [[ "$MODE" == "--demo" ]]; then
  echo "Demo day extras (slides 5, 18, 19)"
  call GET /swagger/v1/swagger.json
  if [[ "$LAST_STATUS" == "200" ]]; then ok "Swagger/OpenAPI document is available"
  else info "Swagger is not available here ($LAST_STATUS). Correct for Production (OpenApi:Enabled=false); fix it if you plan to demo Swagger on this URL."; fi

  # A browser sends this OPTIONS request before every call that has an Authorization header (Session 17, slide 20).
  allowed="$(curl -s -m 20 -o /dev/null -D - -X OPTIONS "$BASE_URL/api/tasks" \
      -H "Origin: $ORIGIN" -H 'Access-Control-Request-Method: GET' -H 'Access-Control-Request-Headers: authorization' \
      | tr -d '\r' | grep -i '^access-control-allow-origin:' | sed 's/^[^:]*: *//')"
  if [[ "$allowed" == "$ORIGIN" ]]; then ok "CORS preflight allows the frontend origin $ORIGIN"
  else bad "CORS preflight for $ORIGIN got Access-Control-Allow-Origin='$allowed' (check Cors__AllowedOrigins__0)"; fi

  other="$(curl -s -m 20 -o /dev/null -D - -X OPTIONS "$BASE_URL/api/tasks" \
      -H 'Origin: https://evil.example.com' -H 'Access-Control-Request-Method: GET' \
      | tr -d '\r' | grep -i '^access-control-allow-origin:' || true)"
  if [[ -z "$other" ]]; then ok "CORS preflight refuses an origin that is not on the list"
  else bad "CORS answered an unknown origin: $other"; fi
fi

echo "10   No unexpected 5xx"
if [[ "$SERVER_ERRORS" -eq 0 ]]; then ok "no 5xx response during the smoke test"
else bad "$SERVER_ERRORS response(s) were 5xx: read the API log and use the traceId / X-Trace-Id"; fi

echo
echo "Manual checks the script cannot do (slide 17): the log shows the requests above (one line per request, with the"
echo "same traceId); the Angular app (or cors-demo/index.html) loads data from this API URL."
echo "Result: $PASS passed, $FAIL failed."
[[ "$FAIL" -eq 0 ]]
