@echo off
setlocal
title Build Battery Check
rem Builds BatteryCheck.exe from BatteryCheck.cs with the C# compiler that ships with Windows.
rem Nothing to install. Keep BatteryCheck.cs, BatteryCheck.ico and this file in the same folder.

set "HERE=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if exist "%CSC%" goto :build
echo Could not find the C# compiler that normally ships with Windows:
echo   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
echo.
pause
exit /b 1

:build
if exist "%HERE%BatteryCheck.cs" goto :compile
echo BatteryCheck.cs is missing - it must be in the same folder as this file.
pause
exit /b 1

:compile
echo Building BatteryCheck.exe ...
echo.
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /out:"%HERE%BatteryCheck.exe" /win32icon:"%HERE%BatteryCheck.ico" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "%HERE%BatteryCheck.cs"
if errorlevel 1 goto :failed

echo.
echo Done: %HERE%BatteryCheck.exe
echo.
choice /c YN /n /m "Start Battery Check now? [Y/N] "
if errorlevel 2 goto :end
start "" "%HERE%BatteryCheck.exe"
goto :end

:failed
echo.
echo The build failed. If Battery Check is currently running, exit it first
echo (right-click its tray icon, Exit) and run this file again.
echo Otherwise copy the messages above and send them to whoever gave you this tool.
echo.
pause
exit /b 1

:end
endlocal
exit /b 0
