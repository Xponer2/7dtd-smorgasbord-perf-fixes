@echo off
rem builds PerfFixesProbe.dll with MSVC only (no Windows SDK, no C runtime)
set BIN=C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\VC\Tools\MSVC\14.50.35717\bin\Hostx64\x64
set INCLUDE=C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\VC\Tools\MSVC\14.50.35717\include
cd /d "%~dp0"
"%BIN%\lib.exe" /nologo /def:kernel32.def /machine:x64 /out:kernel32_imp.lib || exit /b 1
"%BIN%\cl.exe" /nologo /O2 /GS- /W3 /c PerfFixesProbe.c || exit /b 1
"%BIN%\link.exe" /nologo /DLL /NOENTRY /NODEFAULTLIB /MACHINE:X64 /OUT:PerfFixesProbe.dll PerfFixesProbe.obj kernel32_imp.lib || exit /b 1
rem the mod loads it as PerfFixesProbe.native next to SmorgasbordPerfFixes.dll (a .dll there would be loaded as a .NET assembly)
copy /y PerfFixesProbe.dll PerfFixesProbe.native >nul || exit /b 1
