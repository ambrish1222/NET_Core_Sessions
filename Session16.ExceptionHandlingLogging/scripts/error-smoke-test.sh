#!/usr/bin/env bash
# Session 16 | Exercise 3 (slide 25) | Forces failures in a RUNNING API and checks the error contract.
# Usage:  ./scripts/error-smoke-test.sh [base-url]        (default http://localhost:5080)
# Needs: bash, curl. Start the API in Development first (dotnet run): the /debug/fail endpoints exist only there.
#
# Afterwards, find the log entry of the 500 in the API's console output with the trace id this script prints:
#   Mac/Linux:  grep "<traceId>" <your log file>        PowerShell:  Select-String "<traceId>" <your log file>

BASE="${1:-http://localhost:5080}"
PASS=0; FAIL=0
check() { if [ "$2" = "$3" ]; then PASS=$((PASS+1)); echo "PASS  $1 ($3)"; else FAIL=$((FAIL+1)); echo "FAIL  $1 (expected $2, got $3)"; fi; }
ok()    { if [ "$2" = "0" ]; then PASS=$((PASS+1)); echo "PASS  $1"; else FAIL=$((FAIL+1)); echo "FAIL  $1"; fi; }

HEADERS=$(mktemp); BODY=$(mktemp); trap 'rm -f "$HEADERS" "$BODY"' EXIT
call() { curl -s -D "$HEADERS" -o "$BODY" -w '%{http_code}' "$BASE$1"; }

echo "--- Unexpected failure: GET /debug/fail (Exercise 1 + 3) ---"
CODE=$(call /debug/fail)
if [ "$CODE" = "404" ]; then
  echo "The failure endpoints are not mapped. Run in Development with Diagnostics:EnableFailureEndpoints=true."; exit 2
fi
check "status is 500" 500 "$CODE"
grep -qi '^content-type: application/problem+json' "$HEADERS"; ok "content type is application/problem+json" $?
TRACE=$(grep -o '"traceId":"[^"]*"' "$BODY" | head -1 | sed 's/"traceId":"//; s/"$//')
[ -n "$TRACE" ]; ok "body has a traceId ($TRACE)" $?
HEADER_TRACE=$(grep -i '^x-trace-id:' "$HEADERS" | tr -d '\r' | sed 's/^[^:]*: *//')
[ "$TRACE" = "$HEADER_TRACE" ]; ok "X-Trace-Id header equals the traceId in the body" $?
for LEAK in 'hunter2' 'Server=' 'prod-sql' 'InvalidOperationException' 'StackTrace' '   at ' '.cs:line'; do
  grep -qF -- "$LEAK" "$BODY"; [ $? -ne 0 ]; ok "response does not contain '$LEAK'" $?
done
echo "      body: $(head -c 400 "$BODY")"
echo "      NOW: search the API log for  $TRACE  - you should find an Error entry WITH the exception and the fake secret."
echo "           (The secret may be in the log: logs are protected. It must never be in the response.)"

echo "--- Expected errors have the same shape (slides 8, 19) ---"
check "business error -> 400" 400 "$(call '/debug/fail?kind=business')"
grep -q '"detail":"Simulated business rule' "$BODY"; ok "400 carries OUR message" $?
check "forbidden -> 403" 403 "$(call '/debug/fail?kind=forbidden')"
check "conflict -> 409" 409 "$(call '/debug/fail?kind=conflict')"
check "unknown route -> 404" 404 "$(call /api/does-not-exist)"
grep -qi '^content-type: application/problem+json' "$HEADERS"; ok "404 is problem+json too" $?
check "no token -> 401" 401 "$(call /api/tasks)"
grep -qi '^content-type: application/problem+json' "$HEADERS"; ok "401 is problem+json too" $?

echo "--- Health (slide 21) ---"
check "/health/live" 200 "$(call /health/live)"
check "/health/ready (needs the database)" 200 "$(call /health/ready)"

echo; echo "Passed: $PASS   Failed: $FAIL"
[ "$FAIL" -eq 0 ]
