#!/usr/bin/env bash
# Session 16 | slides 6 and 28 | Runs the tests.
#   ./scripts/run-tests.sh            everything (integration tests are SKIPPED, not failed, if SQL Server is unreachable)
#   ./scripts/run-tests.sh unit       unit tests only: no database needed, takes seconds
#   ./scripts/run-tests.sh integration
#   ./scripts/run-tests.sh <anything else>   passed to dotnet test as a --filter, e.g. "FullyQualifiedName~TasksApiTests"
#
# Integration tests need a DEDICATED SQL Server database (its name must contain "Test"; it is deleted and recreated).
#   Windows: LocalDB is used by default.
#   Mac/Linux/Docker:  docker compose up -d
#                      export TASKMASTER_TEST_DB="Server=localhost,1433;Database=TaskDbSession16Tests;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"
set -e
cd "$(dirname "$0")/.."

case "${1:-all}" in
  all)         FILTER=() ;;
  unit)        FILTER=(--filter "Category=Unit") ;;
  integration) FILTER=(--filter "Category=Integration") ;;
  *)           FILTER=(--filter "$1") ;;
esac

dotnet test tests/TaskMaster.Api.Session16.Tests --logger "console;verbosity=normal" "${FILTER[@]}"
