#!/usr/bin/env bash
# Session 20 | slide 13 | Checks the CORS fix of Task 4 the way a browser would: with a preflight request.
#
#   ./assessment/task4-cors/verify.sh [apiUrl] [frontendOrigin]
#   ./assessment/task4-cors/verify.sh http://localhost:5080 http://localhost:4200
#
# PASS needs all four: the intended origin is allowed, an unknown origin is not, the answer is not "*", and the
# configuration did not become "allow everything" (an unrestricted wildcard is the unsafe shortcut the task warns about).
set -uo pipefail
API="${1:-http://localhost:5080}"; API="${API%/}"
ORIGIN="${2:-http://localhost:4200}"
FAIL=0

preflight() {   # prints the Access-Control-Allow-Origin value for the given Origin (empty if absent)
  curl -s -m 15 -o /dev/null -D - -X OPTIONS "$API/api/tasks" \
    -H "Origin: $1" -H 'Access-Control-Request-Method: GET' -H 'Access-Control-Request-Headers: authorization' \
    | tr -d '\r' | grep -i '^access-control-allow-origin:' | sed 's/^[^:]*: *//'
}
check() { if [[ "$2" == "ok" ]]; then printf '  PASS  %s\n' "$1"; else printf '  FAIL  %s\n' "$1"; FAIL=1; fi; }

curl -s -m 10 -o /dev/null "$API/health/live" || { echo "The API is not reachable at $API"; exit 2; }

allowed="$(preflight "$ORIGIN")"
[[ "$allowed" == "$ORIGIN" ]] && check "the frontend origin $ORIGIN is allowed" ok || check "the frontend origin $ORIGIN is allowed (got '${allowed:-no header}')" bad

other="$(preflight 'https://evil.example.com')"
[[ -z "$other" ]] && check "an unknown origin is refused" ok || check "an unknown origin is refused (got '$other')" bad

[[ "$allowed" != "*" && "$other" != "*" ]] && check "the answer is an exact origin, not a wildcard" ok || check "the answer is an exact origin, not a wildcard" bad

wrong="$(preflight 'http://localhost:4201')"
[[ -z "$wrong" ]] && check "the old wrong origin http://localhost:4201 is no longer allowed" ok || check "the old wrong origin http://localhost:4201 is no longer allowed (it still is)" bad

[[ $FAIL -eq 0 ]] && echo "Task 4 solved." || echo "Task 4 not solved yet."
exit $FAIL
