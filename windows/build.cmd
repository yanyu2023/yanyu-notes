@echo off
setlocal
cd /d "%~dp0"

chcp 65001 >nul

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Could not find the .NET Framework C# compiler.
  pause
  exit /b 1
)

if not exist app.ico powershell -NoProfile -ExecutionPolicy Bypass -File make-icon.ps1

set ICON=/win32icon:app.ico
if not exist app.ico set ICON=

"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /out:烟雨便签.exe /win32manifest:app.manifest %ICON% /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll StickyNote.cs

if errorlevel 1 (
  echo.
  echo Build failed.
  pause
  exit /b 1
)

echo Built 烟雨便签.exe
