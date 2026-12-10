@echo off
rem Builds build\SmorgasbordPerfFixes.dll from src\PerfFixes.cs, and build\SmorgasbordPerfFixes.Gears.dll (the page in
rem the game's Mods menu) from src\PerfFixesGears.cs when GearsAPI.dll is found.
rem Needs the .NET SDK (for its C# compiler) and 7 Days to Die V3.4.
rem Usage: build.cmd "path\to\7 Days To Die" ["path\to\GearsAPI.dll"]
rem Without the second path GearsAPI.dll is looked for in the game's Mods folder.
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
set "GEARS=%~2"
if "%GEARS%"=="" for /r "%GAME%\Mods" %%G in (GearsAPI.dll) do if exist "%%G" set "GEARS=%%G"
if "%GEARS%"=="" goto nogears
if not exist "%GEARS%" goto nogears
dotnet "%CSC%" -noconfig -nologo -nostdlib -target:library -langversion:7.3 -optimize+ -deterministic -out:build\SmorgasbordPerfFixes.Gears.dll ^
 -r:"%M%\mscorlib.dll" -r:"%M%\netstandard.dll" -r:"%M%\System.dll" -r:"%M%\System.Core.dll" -r:"%M%\System.Xml.Linq.dll" ^
 -r:"%M%\Assembly-CSharp.dll" -r:"%M%\LogLibrary.dll" -r:"%M%\UnityEngine.dll" -r:"%M%\UnityEngine.CoreModule.dll" ^
 -r:"%GEARS%" -r:build\SmorgasbordPerfFixes.dll src\PerfFixesGears.cs
if errorlevel 1 exit /b 1
echo Built build\SmorgasbordPerfFixes.Gears.dll
powershell -NoProfile -Command "(Get-FileHash 'build\SmorgasbordPerfFixes.Gears.dll' -Algorithm SHA256).Hash"
exit /b 0
:nogears
echo GearsAPI.dll not found: the Mods menu page (SmorgasbordPerfFixes.Gears.dll) was not built; settings.ini works without it
exit /b 0
:nogame
echo 7 Days to Die not found at "%GAME%"
echo Usage: build.cmd "path\to\7 Days To Die" ["path\to\GearsAPI.dll"]
exit /b 1
:nosdk
echo .NET SDK not found (https://dotnet.microsoft.com/download)
exit /b 1
