@echo off
rem Builds dist\RacingByEar.exe, a single file that runs on any 64 bit Windows 10 or 11 PC.
cd /d "%~dp0"
dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
if errorlevel 1 (echo The build failed. & exit /b 1)
rem Build settings can silence the voices, so make the finished program prove it can talk.
start "" /wait dist\RacingByEar.exe --check "%TEMP%\racing-check.txt"
if errorlevel 1 (type "%TEMP%\racing-check.txt" & echo The announcers are not working in the finished program. & exit /b 1)
echo Done, and the announcers work. The game is dist\RacingByEar.exe
