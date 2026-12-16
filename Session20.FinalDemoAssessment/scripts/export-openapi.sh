#!/usr/bin/env bash
# Session 17 | slides 4-5 | Saves the OpenAPI document of a RUNNING API to docs/openapi.json, so it can be reviewed in a
# pull request, diffed between versions, or imported into Postman (Import > the file) or a client generator.
#   ./scripts/export-openapi.sh [baseUrl]        default: http://localhost:5080
set -euo pipefail
cd "$(dirname "$0")/.."
BASE_URL="${1:-http://localhost:5080}"
mkdir -p docs
curl --fail --silent --show-error "$BASE_URL/swagger/v1/swagger.json" -o docs/openapi.json
python3 -c "import json; d=json.load(open('docs/openapi.json')); print('Saved docs/openapi.json:', len(d['paths']), 'paths,', len(d['components']['schemas']), 'schemas')"
