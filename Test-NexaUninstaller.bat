@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 goto missing_dotnet

echo Running Nexa Uninstaller smoke tests...
dotnet run --project "%~dp0tests\NexaUninstaller.SmokeTests\NexaUninstaller.SmokeTests.csproj" --configuration Release
set "TEST_EXIT_CODE=%ERRORLEVEL%"
if not "%TEST_EXIT_CODE%"=="0" goto tests_failed

echo All smoke tests passed.
pause
exit /b 0

:missing_dotnet
echo The .NET 8 SDK is required to run the smoke tests.
pause
exit /b 1

:tests_failed
echo One or more smoke tests failed. Exit code: %TEST_EXIT_CODE%
pause
exit /b %TEST_EXIT_CODE%
