#!/usr/bin/env bash
# Session 18 | slide 15 | "Apply database migrations using a controlled deployment process."
# Builds an EF Core MIGRATION BUNDLE (one self-contained executable) and runs it against the target database.
# The deployment pipeline does exactly this as its own step, BEFORE the new API version starts, so that:
#   - the API never needs permission to change the schema (its SQL login can be read/write only),
#   - exactly one process migrates (not every instance that starts),
#   - a failed migration stops the deployment instead of producing a half-started API.
#
#   export ConnectionStrings__Default="Server=localhost,1433;Database=TaskMasterDb;User Id=sa;Password=...;TrustServerCertificate=True;"
#   ./scripts/apply-migrations.sh
#
# Prerequisites: the .NET SDK, the EF tool (dotnet tool install --global dotnet-ef), and at least one migration:
#   dotnet ef migrations add InitialCreate --project src/TaskMaster.Api.Session20
set -euo pipefail
cd "$(dirname "$0")/.."

: "${ConnectionStrings__Default:?Set ConnectionStrings__Default to the target database first}"

PROJECT="src/TaskMaster.Api.Session20"
if [[ ! -d "$PROJECT/Migrations" ]]; then
  echo "No Migrations folder in $PROJECT. Create the first migration:" >&2
  echo "  dotnet ef migrations add InitialCreate --project $PROJECT" >&2
  exit 1
fi

mkdir -p artifacts
dotnet ef migrations bundle --project "$PROJECT" --output artifacts/efbundle --force
./artifacts/efbundle --connection "$ConnectionStrings__Default"
echo "Migrations applied."
