@echo off
setlocal
cd /d "%~dp0"

set "EXE=dist\CctvTiler.exe"
if not exist "%EXE%" (
    call build.bat
    if errorlevel 1 exit /b 1
)

set "TARGET=%LOCALAPPDATA%\Programs\CCTV-Tiler"
if not exist "%TARGET%" mkdir "%TARGET%"

taskkill /im CctvTiler.exe /f >nul 2>&1

copy /y "%EXE%" "%TARGET%\CctvTiler.exe" >nul
if errorlevel 1 (
    echo ERROR: could not copy CctvTiler.exe to "%TARGET%".
    exit /b 1
)
copy /y "cctv-tiler.ico" "%TARGET%\cctv-tiler.ico" >nul

if exist "..\LICENSE" copy /y "..\LICENSE" "%TARGET%\LICENSE.txt" >nul
if exist "README.md" copy /y "README.md" "%TARGET%\README.md" >nul

powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $target=Join-Path $env:LOCALAPPDATA 'Programs\CCTV-Tiler'; $exe=Join-Path $target 'CctvTiler.exe'; $ico=Join-Path $target 'cctv-tiler.ico'; $sh=New-Object -ComObject WScript.Shell; foreach($dir in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Startup'))){ if($dir){ $lnk=$sh.CreateShortcut((Join-Path $dir 'CCTV Tiler.lnk')); $lnk.TargetPath=$exe; $lnk.WorkingDirectory=$target; $lnk.IconLocation=($ico + ',0'); $lnk.Description='CCTV window tiler for Windows'; $lnk.Save() } }"
if errorlevel 1 (
    echo WARNING: could not create all shortcuts. You can still start "%TARGET%\CctvTiler.exe".
)

echo Installed to "%TARGET%".
echo Starting CCTV Tiler...
start "" "%TARGET%\CctvTiler.exe"
exit /b 0
