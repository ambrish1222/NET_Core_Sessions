# Session 15 | PowerShell version of run-tests.sh.   .\scripts\run-tests.ps1 [unit|integration|<filter>]
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
$mode = if ($args.Count -gt 0) { $args[0] } else { "all" }
$filter = switch ($mode) {
  "all"         { @() }
  "unit"        { @("--filter", "Category=Unit") }
  "integration" { @("--filter", "Category=Integration") }
  default       { @("--filter", $mode) }
}
dotnet test tests/TaskMaster.Api.Session15.Tests --logger "console;verbosity=normal" @filter
