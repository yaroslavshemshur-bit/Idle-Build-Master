@echo off
setlocal
cd /d "%~dp0"
echo 5 - Amber Grove, 6 - Snowy Valley, 7 - Sunstone Valley, 8 - Ancient Ruins
set "loc=%~1"
set "encounter=%~2"
if not defined loc set /p "loc=Location [5-8, default 5]: "
if not defined encounter set /p "encounter=Encounter [group/boss, default group]: "
if not defined loc set "loc=5"
if not defined encounter set "encounter=group"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0View-EnemyArt.ps1" -Location "%loc%" -Encounter "%encounter%"
if errorlevel 1 pause
