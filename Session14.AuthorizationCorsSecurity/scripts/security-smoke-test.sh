#!/usr/bin/env bash
# Session 14 | slides 3, 12-13, 16-19, 22 | 401 / 403 / 200 matrix + CORS preflight + security headers + rate limit.
# Usage:  ./scripts/security-smoke-test.sh [base-url] [allowed-origin] [blocked-origin]
#   defaults: http://localhost:5080  http://localhost:4200  http://evil.example
# Needs: bash, curl. Start the API in Development first (dotnet run) so the demo users are seeded:
#   asha / Admin@123 (Admin)   rohan / Manager@123 (Manager)   meera / User@1234 (User)
# The login endpoint allows 5 attempts per minute per IP. This script uses 3 logins for tokens and then
# deliberately exceeds the limit, so WAIT 60 SECONDS before running it a second time.

BASE="${1:-http://localhost:5080}"
ALLOWED="${2:-http://localhost:4200}"
BLOCKED="${3:-http://evil.example}"
PASS=0; FAIL=0

status() {   # status <token or ""> <method> <path> [json body] -> HTTP status code
  local token="$1" method="$2" path="$3" body="${4:-}"
  local args=(-s -o /dev/null -w '%{http_code}' -X "$method")
  [ -n "$token" ] && args+=(-H "Authorization: Bearer $token")
  [ -n "$body" ]  && args+=(-H 'Content-Type: application/json' -d "$body")
  curl "${args[@]}" "$BASE$path"
}
check() {    # check <description> <expected> <actual>
  if [ "$2" = "$3" ]; then PASS=$((PASS+1)); echo "PASS  $1 ($3)"
  else FAIL=$((FAIL+1)); echo "FAIL  $1 (expected $2, got $3)"; fi
}
check_true() {  # check_true <description> <0 if ok>
  if [ "$2" = "0" ]; then PASS=$((PASS+1)); echo "PASS  $1"; else FAIL=$((FAIL+1)); echo "FAIL  $1"; fi
}
login_token() {
  curl -s -X POST -H 'Content-Type: application/json' \
    -d "{\"username\":\"$1\",\"password\":\"$2\"}" "$BASE/api/auth/login" \
    | grep -o '"accessToken":"[^"]*"' | head -1 | sed 's/"accessToken":"//; s/"$//'
}

ADMIN=$(login_token asha 'Admin@123')
MANAGER=$(login_token rohan 'Manager@123')
USER=$(login_token meera 'User@1234')
if [ -z "$ADMIN" ] || [ -z "$MANAGER" ] || [ -z "$USER" ]; then
  echo "Could not log in as the demo users."
  echo "Check: API running in Development? database migrated? or the login limit (5/min) was hit - wait 60 seconds."
  exit 2
fi

echo "--- Authentication: 401 (slide 3) ---"
check "GET tasks without a token"            401 "$(status '' GET /api/tasks)"
check "GET tasks with a garbage token"       401 "$(status 'not.a.token' GET /api/tasks)"
check "GET tasks as a normal user"           200 "$(status "$USER" GET /api/tasks)"
check "health check stays public"            200 "$(status '' GET /health/db)"

echo "--- Authorization by policy: 403 (slides 6-11) ---"
CREATED=$(curl -s -X POST -H "Authorization: Bearer $USER" -H 'Content-Type: application/json' \
  -d '{"title":"created by meera (security smoke test)","priority":"Low"}' "$BASE/api/tasks")
ID=$(echo "$CREATED" | grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*')
[ -n "$ID" ] && check_true "normal user creates a task (id $ID)" 0 || { check_true "normal user creates a task ($CREATED)" 1; ID=0; }

check "User   DELETE (needs permission tasks.delete)"  403 "$(status "$USER" DELETE "/api/tasks/$ID")"
check "Manager DELETE (no tasks.delete by default)"    403 "$(status "$MANAGER" DELETE "/api/tasks/$ID")"
check "No token DELETE"                                401 "$(status '' DELETE "/api/tasks/$ID")"
check "Manager updates SOMEONE ELSE'S task (tasks.update.any)" 204 "$(status "$MANAGER" PUT "/api/tasks/$ID" '{"title":"edited by the manager","priority":"Low","status":"InProgress"}')"
FIRST_ID=$(curl -s -H "Authorization: Bearer $ADMIN" "$BASE/api/tasks?pageSize=1" | grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*')
check "User updates SOMEONE ELSE'S task"               403 "$(status "$USER" PUT "/api/tasks/$FIRST_ID" '{"title":"hijack","priority":"Low","status":"Pending"}')"
check "User creates a user (needs users.manage)"       403 "$(status "$USER" POST /api/users '{"name":"X","username":"x_smoke","password":"Password1"}')"
check "Manager creates a user (no users.manage)"       403 "$(status "$MANAGER" POST /api/users '{"name":"X","username":"x_smoke","password":"Password1"}')"
check "Manager transfers tasks (AdminOnly policy)"     403 "$(status "$MANAGER" POST /api/users/1/transfer-tasks/2)"
check "Admin creates a user"                           201 "$(status "$ADMIN" POST /api/users "{\"name\":\"Smoke $$\",\"username\":\"smoke_$$\",\"password\":\"Password1\"}")"
check "Admin DELETE"                                   204 "$(status "$ADMIN" DELETE "/api/tasks/$ID")"

echo "--- Input validation (slide 18) ---"
check "username with spaces and symbols"     400 "$(status "$ADMIN" POST /api/users '{"name":"X","username":"bad name!","password":"Password1"}')"
check "task with userId 0"                   400 "$(status "$ADMIN" POST /api/tasks '{"title":"x","priority":"Low","userId":0}')"
BIG=$(head -c 150000 /dev/zero | tr '\0' 'a')
check "body larger than 100 KB"              413 "$(status "$ADMIN" POST /api/tasks "{\"title\":\"$BIG\"}")"

echo "--- CORS (slides 11-13, 22) ---"
preflight() {  # preflight <origin> -> prints the response headers
  curl -s -D - -o /dev/null -X OPTIONS "$BASE/api/tasks" \
    -H "Origin: $1" -H 'Access-Control-Request-Method: POST' \
    -H 'Access-Control-Request-Headers: authorization,content-type'
}
HEADERS=$(preflight "$ALLOWED" | tr -d '\r')
echo "$HEADERS" | grep -qi "^access-control-allow-origin: $ALLOWED$"; check_true "preflight from $ALLOWED is allowed" $?
echo "$HEADERS" | grep -qi '^access-control-allow-headers:.*authorization'; check_true "preflight allows the Authorization header" $?
echo "$HEADERS" | grep -qi '^access-control-allow-credentials'; [ $? -ne 0 ]; check_true "credentials are NOT allowed (bearer tokens need none)" $?
HEADERS=$(preflight "$BLOCKED" | tr -d '\r')
echo "$HEADERS" | grep -qi '^access-control-allow-origin'; [ $? -ne 0 ]; check_true "preflight from $BLOCKED gets NO allow-origin header" $?
echo "(CORS is enforced by the BROWSER. curl can still call the API from anywhere; the API just stops sending permission.)"

echo "--- Security headers (slide 16) ---"
HEADERS=$(curl -s -D - -o /dev/null "$BASE/api/tasks" | tr -d '\r')
echo "$HEADERS" | grep -qi '^x-content-type-options: nosniff'; check_true "X-Content-Type-Options: nosniff" $?
echo "$HEADERS" | grep -qi '^x-frame-options: DENY';           check_true "X-Frame-Options: DENY" $?
echo "$HEADERS" | grep -qi '^referrer-policy: no-referrer';    check_true "Referrer-Policy: no-referrer" $?
echo "$HEADERS" | grep -qi '^server:'; [ $? -ne 0 ];           check_true "no Server header" $?

echo "--- Rate limiting (slide 17) --- (5 logins/minute/IP; 3 already used above)"
GOT429=0; RETRY=""
for i in 1 2 3 4 5 6 7; do
  CODE=$(curl -s -o /dev/null -D /tmp/s14_rl_headers.$$ -w '%{http_code}' -X POST -H 'Content-Type: application/json' \
    -d '{"username":"asha","password":"wrong-password"}' "$BASE/api/auth/login")
  if [ "$CODE" = "429" ]; then GOT429=1; RETRY=$(grep -i '^retry-after' /tmp/s14_rl_headers.$$ | tr -d '\r'); break; fi
done
rm -f /tmp/s14_rl_headers.$$
[ $GOT429 -eq 1 ]; check_true "a 429 appears after too many logins (attempt $i)" $?
[ -n "$RETRY" ] && echo "      $RETRY"

echo; echo "Passed: $PASS   Failed: $FAIL"
echo "Wait 60 seconds before running this script again (login rate limit)."
[ "$FAIL" -eq 0 ]
