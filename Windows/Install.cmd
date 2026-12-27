@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo Microsoft .NET Framework 4.x compiler was not found.
 pause
 exit /b 1
)
set "STAGE=%TEMP%\OrbitBuild-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" || exit /b 1
echo Building and checking Orbit Wheel for Windows...
"%CSC%" /nologo /win32icon:OrbitWheel.ico /target:winexe /platform:anycpu /optimize+ /codepage:65001 /out:"%STAGE%\Orbit Wheel.exe" /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Runtime.Serialization.dll,System.Xml.dll,Microsoft.CSharp.dll Program.cs Native.cs Core.cs Engine.cs Render.cs Settings.cs
if errorlevel 1 goto fail
if /i "%~1"=="package" (
 if not exist "..\dist" mkdir "..\dist"
 copy /Y "%STAGE%\Orbit Wheel.exe" "..\dist\Orbit-Wheel-1.0.0-Setup.exe" >nul
 if errorlevel 1 goto fail
 goto done
)
set "MODE=--install"
if /i "%~1"=="rollback" set "MODE=--rollback"
if /i "%~1"=="test" set "MODE=--test"
start "" /wait "%STAGE%\Orbit Wheel.exe" %MODE%
if errorlevel 1 goto fail

:done
del /q "%STAGE%\Orbit Wheel.exe"
rmdir "%STAGE%"
popd
echo Orbit Wheel OK.
exit /b 0
:fail
echo Orbit Wheel could not complete the operation. See the messages above.
if exist "%STAGE%\Orbit Wheel.exe" del /q "%STAGE%\Orbit Wheel.exe"
rmdir "%STAGE%"
popd
pause
exit /b 1
