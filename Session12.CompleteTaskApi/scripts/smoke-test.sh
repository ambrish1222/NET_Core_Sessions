#!/usr/bin/env bash
# Session 12 | slide 22 | The API testing checklist as a script.
# Usage:  ./scripts/smoke-test.sh [base-url]      (default http://localhost:5080)
# Needs: bash, curl. Start the API first (dotnet run) against a database with scripts/sample-data.sql loaded.
# It creates and deletes its own task, but it does NOT replace checking the rows in SQL Server by hand.

BASE="${1:-http://localhost:5080}"
PASS=0; FAIL=0

# check <description> <expected status> <method> <path> [json body]
check() {
  local desc="$1" expected="$2" method="$3" path="$4" body="${5:-}"
  local actual
  if [ -n "$body" ]; then
    actual=$(curl -s -o /dev/null -w '%{http_code}' -X "$method" -H 'Content-Type: application/json' -d "$body" "$BASE$path")
  else
    actual=$(curl -s -o /dev/null -w '%{http_code}' -X "$method" "$BASE$path")
  fi
  if [ "$actual" = "$expected" ]; then PASS=$((PASS+1)); echo "PASS  $desc ($actual)"
  else FAIL=$((FAIL+1)); echo "FAIL  $desc (expected $expected, got $actual)"; fi
}

check "GET all"                   200 GET    /api/tasks
check "GET existing id"           200 GET    /api/tasks/1
check "GET missing id"            404 GET    /api/tasks/99999

# Create a task and remember its id for the PUT/DELETE checks
RESPONSE=$(curl -s -X POST -H 'Content-Type: application/json' \
  -d '{"title":"smoke test task","priority":"High"}' "$BASE/api/tasks")
ID=$(echo "$RESPONSE" | grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*')
if [ -n "$ID" ]; then PASS=$((PASS+1)); echo "PASS  POST valid (created id $ID)"
else FAIL=$((FAIL+1)); echo "FAIL  POST valid (no id in response: $RESPONSE)"; ID=0; fi

check "POST invalid (empty title)" 400 POST   /api/tasks '{"title":"","priority":"High"}'
check "POST unknown UserId"        400 POST   /api/tasks '{"title":"x","userId":99999}'
check "PUT existing"               204 PUT    "/api/tasks/$ID" '{"title":"smoke updated","priority":"Low","status":"InProgress"}'
check "PUT missing"                404 PUT    /api/tasks/99999 '{"title":"x","priority":"Low","status":"Pending"}'
check "DELETE existing"            204 DELETE "/api/tasks/$ID"
check "DELETE missing"             404 DELETE "/api/tasks/$ID"
check "GET tasks of missing user"  404 GET    /api/users/99999/tasks
check "List: pageSize too big"     400 GET    '/api/tasks?pageSize=1000'
check "List: filter + sort + page" 200 GET    '/api/tasks?status=Pending&sortBy=DueDate&pageNumber=1&pageSize=5'

echo; echo "Passed: $PASS   Failed: $FAIL"
[ "$FAIL" -eq 0 ]
