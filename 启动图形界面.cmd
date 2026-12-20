@echo off
rem c2hex 图形界面启动器
set "HERE=%~dp0"
if exist "%HERE%app\c2hex-gui.exe" (
    start "" "%HERE%app\c2hex-gui.exe" %*
) else (
    echo 未找到 "%HERE%app\c2hex-gui.exe"
    pause
)
