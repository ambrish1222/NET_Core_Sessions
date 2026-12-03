#!/usr/bin/env bash
# Session 13 | slides 22 and 27 | Checks the 401 / 403 / 200 matrix against a running API.
# Usage:  ./scripts/auth-smoke-test.sh [base-url]        (default http://localhost:5080)
# Needs: bash, curl. Start the API in Development first (dotnet run) so the demo users are seeded:
#   asha / Admin@123 (Admin)    rohan / Manager@123 (Manager)    meera / User@1234 (User)
# The EXPIRED-token scenario needs a restart with a tiny lifetime, so it is manual (see README).

BASE="${1:-http://localhost:5080}"
PASS=0; FAIL=0

status() {   # status <token or ""> <method> <path> [json body]  -> prints the HTTP status code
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

login_token() {   # login_token <username> <password> -> prints the access token (empty if login failed)
  curl -s -X POST -H 'Content-Type: application/json' \
    -d "{\"username\":\"$1\",\"password\":\"$2\"}" "$BASE/api/auth/login" \
    | grep -o '"accessToken":"[^"]*"' | head -1 | sed 's/"accessToken":"//; s/"$//'
}

ADMIN=$(login_token asha 'Admin@123')
USER=$(login_token meera 'User@1234')
[ -n "$ADMIN" ] && [ -n "$USER" ] || { echo "Could not log in as the demo users. Is the API running in Development, with the database migrated?"; exit 2; }

echo "--- Login (slide 7) ---"
check "login with a wrong password"       401 "$(status '' POST /api/auth/login '{"username":"asha","password":"nope"}')"
check "login with an unknown user"        401 "$(status '' POST /api/auth/login '{"username":"ghost","password":"whatever1"}')"
check "login with missing fields"         400 "$(status '' POST /api/auth/login '{"username":""}')"

echo "--- Authentication: 401 means 'I do not know who you are' (slides 22, 24) ---"
check "GET tasks without a token"         401 "$(status '' GET /api/tasks)"
check "GET tasks with a garbage token"    401 "$(status 'not.a.token' GET /api/tasks)"
SIG="${ADMIN##*.}"; FIRST="${SIG:0:1}"; NEWFIRST="A"; [ "$FIRST" = "A" ] && NEWFIRST="B"
TAMPERED="${ADMIN%.*}.${NEWFIRST}${SIG:1}"
check "GET tasks with a tampered signature" 401 "$(status "$TAMPERED" GET /api/tasks)"
check "GET tasks with a valid token"      200 "$(status "$ADMIN" GET /api/tasks)"
check "GET /api/auth/me with a valid token" 200 "$(status "$USER" GET /api/auth/me)"
check "GET /api/auth/me without a token"  401 "$(status '' GET /api/auth/me)"
check "health check stays public"         200 "$(status '' GET /health/db)"

echo "--- Authorization: 403 means 'I know you, but no' (slides 18, 22, 25) ---"
CREATED=$(curl -s -X POST -H "Authorization: Bearer $USER" -H 'Content-Type: application/json' \
  -d '{"title":"created by meera (smoke test)","priority":"Low"}' "$BASE/api/tasks")
ID=$(echo "$CREATED" | grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*')
if [ -n "$ID" ]; then PASS=$((PASS+1)); echo "PASS  normal user creates a task for themselves (id $ID)"
else FAIL=$((FAIL+1)); echo "FAIL  normal user creates a task (response: $CREATED)"; ID=0; fi

check "normal user DELETE (needs Admin)"  403 "$(status "$USER" DELETE "/api/tasks/$ID")"
check "no token DELETE"                   401 "$(status '' DELETE "/api/tasks/$ID")"
check "normal user updates OWN task"      204 "$(status "$USER" PUT "/api/tasks/$ID" '{"title":"meera edited it","priority":"Low","status":"InProgress"}')"
check "normal user creates a user (Admin policy)" 403 "$(status "$USER" POST /api/users '{"name":"X","username":"x_smoke","password":"Password1"}')"

# The first task in the seeded data belongs to asha, so meera must not be able to change it.
FIRST_ID=$(curl -s -H "Authorization: Bearer $ADMIN" "$BASE/api/tasks?pageSize=1" | grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*')
check "normal user updates SOMEONE ELSE'S task" 403 "$(status "$USER" PUT "/api/tasks/$FIRST_ID" '{"title":"hijack","priority":"Low","status":"Pending"}')"

check "Admin DELETE"                      204 "$(status "$ADMIN" DELETE "/api/tasks/$ID")"
check "Admin DELETE again (already gone)" 404 "$(status "$ADMIN" DELETE "/api/tasks/$ID")"
check "Admin creates a user"              201 "$(status "$ADMIN" POST /api/users "{\"name\":\"Smoke $$\",\"username\":\"smoke_$$\",\"password\":\"Password1\"}")"

echo; echo "Passed: $PASS   Failed: $FAIL"
[ "$FAIL" -eq 0 ]
