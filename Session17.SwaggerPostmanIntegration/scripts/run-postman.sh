#!/usr/bin/env bash
# Session 17 | slides 13-17 | Runs the Postman collection from the command line with Newman (needs Node.js).
# The same checks that the Postman app runs, but scriptable: a build server can run it and fail on a red test.
#   ./scripts/run-postman.sh                      local API at http://localhost:5080
#   ./scripts/run-postman.sh test                 uses the Test/UAT environment file (fill in baseUrl and credentials first!)
set -euo pipefail
cd "$(dirname "$0")/../postman"
ENV="${1:-local}"
case "$ENV" in
  local) ENV_FILE="TaskMaster.Local.postman_environment.json" ;;
  test)  ENV_FILE="TaskMaster.Test.postman_environment.json" ;;
  *) echo "Unknown environment '$ENV' (use local or test). There is deliberately no production file: slide 15." >&2; exit 2 ;;
esac
# The login requests are limited to 5 per minute per client; the collection uses 4. Wait a minute between two runs.
npx --yes newman@6 run TaskMaster.postman_collection.json -e "$ENV_FILE"
