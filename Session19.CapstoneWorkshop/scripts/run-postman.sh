#!/usr/bin/env bash
# Session 18 | slides 11 and 17 | Runs the Postman collection from the command line with Newman (needs Node.js).
# The same checks that the Postman app runs, but scriptable: a pipeline can run it and fail on a red test.
#   ./scripts/run-postman.sh                  whole collection against the local API (http://localhost:5080)
#   ./scripts/run-postman.sh test             whole collection against Test/UAT (fill in baseUrl and credentials first!)
#   ./scripts/run-postman.sh test smoke       ONLY the post-deployment smoke test (folder 4) against Test/UAT
#   ./scripts/run-postman.sh local smoke      the smoke test against your local API
set -euo pipefail
cd "$(dirname "$0")/../postman"
ENV="${1:-local}"
case "$ENV" in
  local) ENV_FILE="TaskMaster.Local.postman_environment.json" ;;
  test)  ENV_FILE="TaskMaster.Test.postman_environment.json" ;;
  *) echo "Unknown environment '$ENV' (use local or test). There is deliberately no production file: production credentials never go into Postman files." >&2; exit 2 ;;
esac
FOLDER=()
if [[ "${2:-}" == "smoke" ]]; then FOLDER=(--folder "4. Post-deployment smoke test (slide 17)"); fi
# Login is limited to 5 per minute per client; the whole collection uses 6 (wait a minute and re-run, or run the folders
# separately); the smoke folder uses 2.
npx --yes newman@6 run TaskMaster.postman_collection.json -e "$ENV_FILE" ${FOLDER[@]+"${FOLDER[@]}"}
