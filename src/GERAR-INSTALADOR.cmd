@echo off
setlocal
cd /d "%~dp0"
call GERAR-EXE.cmd --ci
if errorlevel 1 goto failed
set "ISCC="
for /f "delims=" %%I in ('where ISCC.exe 2^>nul') do if not defined ISCC set "ISCC=%%I"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC (
 echo Inno Setup 6 nao encontrado. Instale pelo site oficial https://jrsoftware.org/isdl.php
 goto failed
)
"%ISCC%" "SMELT-Setup.iss"
if errorlevel 1 goto failed
if not exist "release\SMELT-Setup.exe" goto failed
 echo Instalador criado em release\SMELT-Setup.exe
if /i not "%~1"=="--ci" explorer "%~dp0release"
exit /b 0
:failed
 echo Nao foi possivel gerar o instalador.
if /i not "%~1"=="--ci" pause
exit /b 1
