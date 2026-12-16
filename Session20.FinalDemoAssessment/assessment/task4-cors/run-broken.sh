#!/usr/bin/env bash
# Session 20 | slide 13 | Practical assessment, Task 4: start the API with a CORS mistake and find it.
#
#   ./assessment/task4-cors/run-broken.sh        (trainer: run this BEFORE the student sits down)
#
# The API starts in Development on http://localhost:5080 with ONE wrong detail in its configuration (the student is not told
# which). Then open the Angular app (or cors-demo/index.html served from http://localhost:4200): every call fails in the browser.
# The student diagnoses it, fixes the configuration safely, restarts, and proves it with verify.sh.
set -euo pipefail
cd "$(dirname "$0")/../.."

export ASPNETCORE_ENVIRONMENT=Development
# The mistake: the frontend runs on port 4200, the API was told 4201. Environment variables override appsettings.Development.json.
export Cors__AllowedOrigins__0="http://localhost:4201"

echo "API starting with a deliberately wrong CORS origin. Fix it, restart, then run: ./assessment/task4-cors/verify.sh"
dotnet run --project src/TaskMaster.Api.Session20 --launch-profile http
