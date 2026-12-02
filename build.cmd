:: Developed by E-HvG
@echo off
rem Builds OpenBench and the sample plugin into .\publish
rem Usage: build.cmd            (Release, framework-dependent)
rem        build.cmd Debug
setlocal
set CONFIG=%1
if "%CONFIG%"=="" set CONFIG=Release
set ROOT=%~dp0
set OUT=%ROOT%publish

echo === Publishing OpenBench (%CONFIG%) to %OUT% ===
dotnet publish "%ROOT%src\OpenBench\OpenBench.csproj" -c %CONFIG% -r win-x64 --self-contained false -o "%OUT%"
if errorlevel 1 goto :fail

echo === Building SamplePlugin into %OUT%\plugins\SamplePlugin ===
dotnet build "%ROOT%src\Plugins\SamplePlugin\SamplePlugin.csproj" -c %CONFIG% -o "%OUT%\plugins\SamplePlugin"
if errorlevel 1 goto :fail

echo.
echo Done. Start it with: "%OUT%\OpenBench.exe"
exit /b 0

:fail
echo.
echo BUILD FAILED
exit /b 1
