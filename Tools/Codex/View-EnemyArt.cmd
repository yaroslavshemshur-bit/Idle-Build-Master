@echo off
setlocal
cd /d "%~dp0"
set "loc=%~1"
set "scene=%~2"
if not defined loc (
  echo 2 - Iron Quarry, 3 - Raider Pass, 4 - Ash Citadel
  set /p "loc=Location [2/3/4]: "
)
if not defined scene (
  set /p "scene=Encounter [single/group/boss]: "
)
if not defined loc set "loc=2"
if not defined scene set "scene=single"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0View-EnemyArt.ps1" -Location "%loc%" -Encounter "%scene%"
if errorlevel 1 pause
