@echo off
rem Builds build\SmorgasbordPerfFixes.dll from src\PerfFixes.cs.
rem Needs the .NET SDK (for its C# compiler) and 7 Days to Die V3.4.
rem Usage: build.cmd "path\to\7 Days To Die"
setlocal
cd /d "%~dp0"
set "GAME=%~1"
if "%GAME%"=="" set "GAME=%ProgramFiles(x86)%\Steam\steamapps\common\7 Days To Die"
set "M=%GAME%\7DaysToDie_Data\Managed"
if not exist "%M%\Assembly-CSharp.dll" goto nogame
set "CSC="
for /d %%S in ("%ProgramFiles%\dotnet\sdk\*") do if exist "%%S\Roslyn\bincore\csc.dll" set "CSC=%%S\Roslyn\bincore\csc.dll"
if not defined CSC goto nosdk
if not exist build mkdir build
dotnet "%CSC%" -noconfig -nologo -nostdlib -target:library -langversion:7.3 -optimize+ -deterministic -out:build\SmorgasbordPerfFixes.dll ^
 -r:"%M%\mscorlib.dll" -r:"%M%\netstandard.dll" -r:"%M%\System.dll" -r:"%M%\System.Core.dll" ^
 -r:"%M%\Assembly-CSharp.dll" -r:"%M%\Assembly-CSharp-firstpass.dll" -r:"%M%\LogLibrary.dll" ^
 -r:"%M%\UnityEngine.dll" -r:"%M%\UnityEngine.CoreModule.dll" -r:"%M%\UnityEngine.AnimationModule.dll" ^
 -r:"%M%\UnityEngine.ParticleSystemModule.dll" -r:"%M%\UnityEngine.AudioModule.dll" -r:"%M%\UnityEngine.InputLegacyModule.dll" ^
 src\PerfFixes.cs -r:"%GAME%\Mods\0_TFP_Harmony\0Harmony.dll"
if errorlevel 1 exit /b 1
echo Built build\SmorgasbordPerfFixes.dll
powershell -NoProfile -Command "(Get-FileHash 'build\SmorgasbordPerfFixes.dll' -Algorithm SHA256).Hash"
exit /b 0
:nogame
echo 7 Days to Die not found at "%GAME%"
echo Usage: build.cmd "path\to\7 Days To Die"
exit /b 1
:nosdk
echo .NET SDK not found (https://dotnet.microsoft.com/download)
exit /b 1