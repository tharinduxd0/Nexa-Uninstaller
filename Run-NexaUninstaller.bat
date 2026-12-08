@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 goto missing_dotnet

echo Building and starting Nexa Uninstaller...
dotnet run --project "%~dp0NexaUninstaller.csproj" --configuration Release
set "APP_EXIT_CODE=%ERRORLEVEL%"
if not "%APP_EXIT_CODE%"=="0" goto run_failed

echo Nexa Uninstaller closed successfully.
pause
exit /b 0

:missing_dotnet
echo The .NET 8 SDK is required to build and run Nexa Uninstaller.
echo Install the .NET 8 SDK, then double-click this file again.
pause
exit /b 1

:run_failed
echo Nexa Uninstaller could not start or exited with an error.
echo Exit code: %APP_EXIT_CODE%
pause
exit /b %APP_EXIT_CODE%
