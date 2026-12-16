# Session 18 | slides 5, 17 and 19 | Smoke test for Windows PowerShell 5.1 and PowerShell 7. Same steps as smoke-test.sh.
#   .\scripts\smoke-test.ps1 -BaseUrl http://localhost:5080
#   .\scripts\smoke-test.ps1 -BaseUrl http://localhost:5080 -Demo
# Accounts: parameters, or the environment variables SMOKE_USER, SMOKE_PASSWORD, SMOKE_ADMIN_USER, SMOKE_ADMIN_PASSWORD.
# The defaults are the seeded demo users of Development/Staging; production needs dedicated smoke-test accounts.
param(
    [Parameter(Mandatory = $true)][string]$BaseUrl,
    [switch]$Demo,
    [string]$User = $(if ($env:SMOKE_USER) { $env:SMOKE_USER } else { 'meera' }),
    [string]$Password = $(if ($env:SMOKE_PASSWORD) { $env:SMOKE_PASSWORD } else { 'User@1234' }),
    [string]$AdminUser = $(if ($env:SMOKE_ADMIN_USER) { $env:SMOKE_ADMIN_USER } else { 'asha' }),
    [string]$AdminPassword = $(if ($env:SMOKE_ADMIN_PASSWORD) { $env:SMOKE_ADMIN_PASSWORD } else { 'Admin@123' }),
    [string]$Origin = $(if ($env:SMOKE_ORIGIN) { $env:SMOKE_ORIGIN } else { 'http://localhost:4200' })
)

$BaseUrl = $BaseUrl.TrimEnd('/')
$script:Pass = 0; $script:Fail = 0; $script:ServerErrors = 0

function Invoke-Api([string]$Method, [string]$Path, [string]$Token = '', $Body = $null, [hashtable]$Headers = @{}) {
    $h = @{} + $Headers
    if ($Token) { $h['Authorization'] = "Bearer $Token" }
    $params = @{ Uri = "$BaseUrl$Path"; Method = $Method; Headers = $h; UseBasicParsing = $true; TimeoutSec = 20 }
    if ($null -ne $Body) { $params['Body'] = ($Body | ConvertTo-Json -Compress); $params['ContentType'] = 'application/json' }
    try {
        $r = Invoke-WebRequest @params -ErrorAction Stop
        $status = [int]$r.StatusCode; $content = $r.Content; $headers = $r.Headers
    } catch {
        $resp = $_.Exception.Response
        if ($null -eq $resp) { return [pscustomobject]@{ Status = 0; Json = $null; Headers = @{}; Raw = $_.Exception.Message } }
        $status = [int]$resp.StatusCode; $headers = $resp.Headers; $content = ''
        try { $content = (New-Object System.IO.StreamReader($resp.GetResponseStream())).ReadToEnd() } catch { }
    }
    if ($status -ge 500) { $script:ServerErrors++ }
    $json = $null
    if ($content) { try { $json = $content | ConvertFrom-Json } catch { } }
    [pscustomobject]@{ Status = $status; Json = $json; Headers = $headers; Raw = $content }
}

function Expect([string]$What, $Result, [int]$Expected) {
    if ($Result.Status -eq $Expected) { $script:Pass++; Write-Host "  PASS  $What -> $($Result.Status)" -ForegroundColor Green }
    else { $script:Fail++; Write-Host "  FAIL  $What -> expected $Expected, got $($Result.Status) $($Result.Raw)" -ForegroundColor Red }
}

Write-Host "Smoke test against $BaseUrl"
Write-Host '1-2  Reachable and database connected'
Expect 'GET /health/live (the process answers)' (Invoke-Api GET '/health/live') 200
Expect 'GET /health/ready (the database answers)' (Invoke-Api GET '/health/ready') 200

Write-Host '3-4  Authentication'
$login = Invoke-Api POST '/api/auth/login' '' @{ username = $User; password = $Password }
Expect "POST /api/auth/login as $User" $login 200
$token = if ($login.Json) { $login.Json.accessToken } else { $null }
Expect 'GET /api/tasks without a token (must be refused)' (Invoke-Api GET '/api/tasks') 401

if ($token) {
    Write-Host '5-9  Tasks: read, create, update, authorization, delete'
    Expect 'GET /api/tasks with a token' (Invoke-Api GET '/api/tasks?pageSize=5' $token) 200
    $created = Invoke-Api POST '/api/tasks' $token @{ title = 'Smoke test task (safe to delete)'; priority = 'Low' }
    Expect 'POST /api/tasks (create)' $created 201
    $id = if ($created.Json) { $created.Json.id } else { $null }
    if ($id) {
        Expect "PUT /api/tasks/$id (update own task)" (Invoke-Api PUT "/api/tasks/$id" $token @{ title = 'Smoke test task (updated)'; status = 'InProgress'; priority = 'Low' }) 204
        Expect "DELETE /api/tasks/$id as a normal user (must be forbidden)" (Invoke-Api DELETE "/api/tasks/$id" $token) 403
        $admin = Invoke-Api POST '/api/auth/login' '' @{ username = $AdminUser; password = $AdminPassword }
        if ($admin.Status -eq 200 -and $admin.Json.accessToken) {
            $at = $admin.Json.accessToken
            Expect "DELETE /api/tasks/$id as $AdminUser (cleanup)" (Invoke-Api DELETE "/api/tasks/$id" $at) 204
            Expect "GET /api/tasks/$id after the delete" (Invoke-Api GET "/api/tasks/$id" $at) 404
        } else { $script:Fail++; Write-Host "  FAIL  login as $AdminUser -> $($admin.Status); remove smoke task $id by hand" -ForegroundColor Red }
    } else { $script:Fail++; Write-Host '  FAIL  no task id in the create response' -ForegroundColor Red }
}

if ($Demo) {
    Write-Host 'Demo day extras (slides 5, 18, 19)'
    $sw = Invoke-Api GET '/swagger/v1/swagger.json'
    if ($sw.Status -eq 200) { $script:Pass++; Write-Host '  PASS  Swagger/OpenAPI document is available' -ForegroundColor Green }
    else { Write-Host "  NOTE  Swagger is not available here ($($sw.Status)). Correct for Production." -ForegroundColor Yellow }
    $pre = Invoke-Api OPTIONS '/api/tasks' '' $null @{ Origin = $Origin; 'Access-Control-Request-Method' = 'GET'; 'Access-Control-Request-Headers' = 'authorization' }
    $allowed = $pre.Headers['Access-Control-Allow-Origin']
    if ($allowed -eq $Origin) { $script:Pass++; Write-Host "  PASS  CORS preflight allows $Origin" -ForegroundColor Green }
    else { $script:Fail++; Write-Host "  FAIL  CORS preflight for $Origin got '$allowed' (check Cors__AllowedOrigins__0)" -ForegroundColor Red }
}

Write-Host '10   No unexpected 5xx'
if ($script:ServerErrors -eq 0) { $script:Pass++; Write-Host '  PASS  no 5xx response during the smoke test' -ForegroundColor Green }
else { $script:Fail++; Write-Host "  FAIL  $($script:ServerErrors) response(s) were 5xx: read the API log (traceId)" -ForegroundColor Red }

Write-Host ''
Write-Host 'Manual (slide 17): the log shows these requests with one traceId each; the Angular app can load data from this API URL.'
Write-Host "Result: $($script:Pass) passed, $($script:Fail) failed."
if ($script:Fail -gt 0) { exit 1 }
