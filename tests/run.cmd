@echo off
setlocal
cd /d "%~dp0"
if not exist bin mkdir bin
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /out:bin\FixtureGame.exe fixtures\Game.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /optimize+ /main:SmeltLauncher.Checks /out:bin\Checks.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ..\src\*.cs *.cs
if errorlevel 1 exit /b 1
bin\Checks.exe
exit /b %errorlevel%
