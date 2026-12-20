@echo off
rem 用 Windows 自带的 .NET Framework 编译器(csc.exe)重新编译 c2hex
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo 找不到 .NET Framework 4 的 csc.exe，无法编译。
    exit /b 1
)
set "ROOT=%~dp0"
if not exist "%ROOT%app" mkdir "%ROOT%app"

"%CSC%" /nologo /optimize+ /target:exe /out:"%ROOT%app\c2hex.exe" ^
  "%ROOT%src\SourceText.cs" "%ROOT%src\HexFile.cs" "%ROOT%src\KeilCompat.cs" ^
  "%ROOT%src\Builder.cs" "%ROOT%src\Cli.cs" "%ROOT%src\Program.cs"
if errorlevel 1 exit /b 1

"%CSC%" /nologo /optimize+ /target:winexe /out:"%ROOT%app\c2hex-gui.exe" ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  "%ROOT%src\SourceText.cs" "%ROOT%src\HexFile.cs" "%ROOT%src\KeilCompat.cs" ^
  "%ROOT%src\Builder.cs" "%ROOT%src\GuiProgram.cs" "%ROOT%src\MainForm.cs"
if errorlevel 1 exit /b 1

echo 编译完成: app\c2hex.exe 和 app\c2hex-gui.exe
