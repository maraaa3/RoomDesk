param(
    [switch]$IncludeFirefox,
    [switch]$Headed
)

$ErrorActionPreference = "Stop"

Write-Host "=== RoomDesk Automated Test Runner ===" -ForegroundColor Cyan
if (Test-Path ".\TestResults") { Remove-Item ".\TestResults" -Recurse -Force }
if (Test-Path ".\coverage-report") { Remove-Item ".\coverage-report" -Recurse -Force }

Write-Host "`n[1/4] Building solution..." -ForegroundColor Yellow
dotnet build RoomDesk.slnx
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$results = @()

function Run-Suite($label, $project, $resultsDir, $envVars = @{}) {
    foreach ($k in $envVars.Keys) { Set-Item -Path "Env:$k" -Value $envVars[$k] }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    dotnet test $project --no-build --collect:"XPlat Code Coverage" --results-directory $resultsDir | Out-Host
    $exitCode = $LASTEXITCODE
    $sw.Stop()
    foreach ($k in $envVars.Keys) { Remove-Item -Path "Env:$k" -ErrorAction SilentlyContinue }

    if ($exitCode -ne 0) {
        Write-Host "Suite '$label' failed!" -ForegroundColor Red
        exit $exitCode
    }
    return [PSCustomObject]@{
        Layer    = $label
        Duration = "{0:N2} s" -f $sw.Elapsed.TotalSeconds
    }
}

Write-Host "`n[2/4] Running Unit, Domain & Mock Tests..." -ForegroundColor Yellow
$results += Run-Suite "Unit + Domain + Mocks" "tests/RoomDesk.UnitTests/RoomDesk.UnitTests.csproj" "./TestResults/unit"

Write-Host "`n[3/4] Running API Integration Tests..." -ForegroundColor Yellow
$results += Run-Suite "API Integration" "tests/RoomDesk.IntegrationTests/RoomDesk.IntegrationTests.csproj" "./TestResults/integration"

$e2eEnv = @{ BROWSER = "chromium" }
if ($Headed) {
    $e2eEnv["HEADED"] = "1"
    $e2eEnv["SLOWMO"] = "400"
}

Write-Host "`n[4/4] Running Playwright E2E Tests (Chromium)..." -ForegroundColor Yellow
$results += Run-Suite "E2E Playwright (Chromium)" "tests/RoomDesk.E2ETests/RoomDesk.E2ETests.csproj" "./TestResults/e2e-chromium" $e2eEnv

if ($IncludeFirefox) {
    Write-Host "`n[Extra] Running Playwright E2E Tests (Firefox)..." -ForegroundColor Yellow
    $ffEnv = @{ BROWSER = "firefox" }
    if ($Headed) { $ffEnv["HEADED"] = "1"; $ffEnv["SLOWMO"] = "400" }
    $results += Run-Suite "E2E Playwright (Firefox)" "tests/RoomDesk.E2ETests/RoomDesk.E2ETests.csproj" "./TestResults/e2e-firefox" $ffEnv
}

Write-Host "`n=== Execution Summary ===" -ForegroundColor Green
$results | Format-Table -AutoSize

if (Get-Command reportgenerator -ErrorAction SilentlyContinue) {
    reportgenerator -reports:"./TestResults/**/coverage.cobertura.xml" -targetdir:"./coverage-report" -reporttypes:"Html;TextSummary"
    Write-Host "`nCoverage summary:" -ForegroundColor Cyan
    Get-Content "./coverage-report/Summary.txt"
    Write-Host "`nHTML report saved to: .\coverage-report\index.html" -ForegroundColor Green
} else {
    Write-Host "`nCoverage XML files saved under .\TestResults\. Install ReportGenerator for HTML report:" -ForegroundColor DarkGray
    Write-Host "  dotnet tool install --global dotnet-reportgenerator-globaltool" -ForegroundColor DarkGray
}
