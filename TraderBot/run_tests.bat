@echo off
echo Running Technical Indicator Validation Tests...
echo.

cd Tests

echo Restoring packages...
dotnet restore
if %ERRORLEVEL% neq 0 (
    echo Failed to restore packages
    pause
    exit /b 1
)

echo.
echo Running tests...
dotnet test --verbosity normal
if %ERRORLEVEL% neq 0 (
    echo Some tests failed
    pause
    exit /b 1
)

echo.
echo All tests passed successfully!
echo.
echo Test Summary:
echo - TechnicalIndicatorTests: Unit tests for all indicators
echo - IndicatorValidationTests: Validation with known values
echo - FeatureRequestBuilder integration tests
echo.
pause


