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

start "updatePwsh force" /wait "%executable%" -force
exit /b %errorlevel%
