@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Compilador .NET Framework nao encontrado. Instale ou ative o .NET Framework 4.8.
  if /i not "%~1"=="--ci" pause
  exit /b 1
)
if not exist "dist" mkdir "dist"
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:SMELT.ico /out:"dist\SMELT-Launcher.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll *.cs
if errorlevel 1 (
  echo Erro na compilacao.
  if /i not "%~1"=="--ci" pause
  exit /b 1
)
echo EXE criado em dist\SMELT-Launcher.exe
if /i "%~1"=="--ci" exit /b 0
start "" "%~dp0dist\SMELT-Launcher.exe"
