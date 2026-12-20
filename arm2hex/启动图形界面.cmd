@echo off
rem arm2hex 图形界面启动器
set "HERE=%~dp0"
if exist "%HERE%app\arm2hex-gui.exe" (
    start "" "%HERE%app\arm2hex-gui.exe" %*
) else (
    echo 未找到 "%HERE%app\arm2hex-gui.exe"，请先运行 build.cmd
    pause
)