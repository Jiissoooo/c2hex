@echo off
rem c2hex 命令行包装器：把参数传给 app\c2hex.exe
set "HERE=%~dp0"
if not exist "%HERE%app\c2hex.exe" (
    echo 未找到 "%HERE%app\c2hex.exe"
    exit /b 3
)
"%HERE%app\c2hex.exe" %*
exit /b %errorlevel%
