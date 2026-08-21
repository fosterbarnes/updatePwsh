@echo off
setlocal
set "repoRoot=%~dp0.."
set "executable=%repoRoot%\publish\build\x64\updatePwsh.exe"

if not exist "%executable%" (
    echo Missing published executable:
    echo "%executable%"
    pause
    exit /b 1
)

:run
echo === running updatePwsh... ===
start "updatePwsh" /wait "%executable%" %*
if errorlevel 1 (
    echo.
    echo updatePwsh failed with exit code %errorlevel%.
    pause
    exit /b %errorlevel%
)

choice /c RQ /n /m "Press R to restart or Q to quit: "
if errorlevel 2 exit /b 0
goto run
