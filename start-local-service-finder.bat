@echo off
setlocal

rem Find the ASP.NET project next to this launcher file.
set "PROJECT_DIR=%~dp0LocalServiceFinder.Server"
set "PROJECT_FILE=%PROJECT_DIR%\LocalServiceFinder.Server.csproj"
set "DOTNET_EXE="

rem Prefer dotnet on PATH, then check common 32-bit and 64-bit install folders.
where dotnet >nul 2>nul
if not errorlevel 1 set "DOTNET_EXE=dotnet"

if not defined DOTNET_EXE if exist "%ProgramFiles(x86)%\dotnet\dotnet.exe" set "DOTNET_EXE=%ProgramFiles(x86)%\dotnet\dotnet.exe"
if not defined DOTNET_EXE if exist "%ProgramFiles%\dotnet\dotnet.exe" set "DOTNET_EXE=%ProgramFiles%\dotnet\dotnet.exe"

rem Stop with a useful message if .NET is missing.
if not defined DOTNET_EXE (
    echo .NET SDK not found. Install the .NET 8 SDK, then try again.
    pause
    exit /b 1
)

rem Confirm the project exists before trying to launch it.
if not exist "%PROJECT_FILE%" (
    echo Project file not found: "%PROJECT_FILE%"
    pause
    exit /b 1
)

rem Start the web server on port 5000 and open its homepage in the browser.
set "ASPNETCORE_URLS=http://localhost:5000"
start "Local Service Finder" "%DOTNET_EXE%" run --project "%PROJECT_FILE%" --no-launch-profile
timeout /t 5 /nobreak >nul
start "" "http://localhost:5000"
