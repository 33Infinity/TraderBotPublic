Write-Host "Running Technical Indicator Validation Tests..." -ForegroundColor Green
Write-Host ""

Set-Location Tests

Write-Host "Restoring packages..." -ForegroundColor Yellow
dotnet restore
if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to restore packages" -ForegroundColor Red
    Read-Host "Press Enter to continue"
    exit 1
}

Write-Host ""
Write-Host "Running tests..." -ForegroundColor Yellow
dotnet test --verbosity normal
if ($LASTEXITCODE -ne 0) {
    Write-Host "Some tests failed" -ForegroundColor Red
    Read-Host "Press Enter to continue"
    exit 1
}

Write-Host ""
Write-Host "All tests passed successfully!" -ForegroundColor Green
Write-Host ""
Write-Host "Test Summary:" -ForegroundColor Cyan
Write-Host "- TechnicalIndicatorTests: Unit tests for all indicators"
Write-Host "- IndicatorValidationTests: Validation with known values"
Write-Host "- FeatureRequestBuilder integration tests"
Write-Host ""
Read-Host "Press Enter to continue"


