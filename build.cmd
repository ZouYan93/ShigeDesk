@echo off
rem SPDX-License-Identifier: GPL-3.0-only
setlocal
chcp 65001 >nul
cd /d "%~dp0"
if not exist release mkdir release
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo .NET Framework 4.8 x64 is required.
    exit /b 1
)
where gcc.exe >nul 2>&1 || (echo Add MinGW-w64 gcc and g++ to PATH. & exit /b 1)
where g++.exe >nul 2>&1 || (echo Add MinGW-w64 gcc and g++ to PATH. & exit /b 1)
set "COMMON=/nologo /utf8output /codepage:65001 /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /platform:x64 /optimize+ /win32manifest:src\app.manifest /win32icon:src\app.ico"
g++.exe -std=c++17 -m64 -O2 -shared -s -static -o release\ShigeShell.dll src\FolderView.cpp -luuid -lole32 -lshell32 -luser32 -lgdi32 || exit /b 1
gcc.exe -m64 -Os -mwindows -s -o release\ShigeIconRestore.exe src\Restore.c -lshell32 -luser32 || exit /b 1
"%CSC%" %COMMON% /target:winexe "/out:release\拾格.exe" src\*.cs || exit /b 1
echo Built ShigeDesk in release\
if /i "%~1"=="windows" goto windows
if /i not "%~1"=="test" exit /b 0
"%CSC%" %COMMON% /target:exe /main:Shige.Check /out:release\ShigeCheck.exe src\*.cs verify\Check.cs || exit /b 1
release\ShigeCheck.exe
exit /b %errorlevel%

:windows
"%CSC%" %COMMON% /target:exe /main:Shige.ClickTest /out:release\ShigeWindowCheck.exe src\*.cs verify\WindowCheck.cs || exit /b 1
release\ShigeWindowCheck.exe
exit /b %errorlevel%
