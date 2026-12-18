@echo off
setlocal

set "TARGET=%LOCALAPPDATA%\Programs\CCTV-Tiler"

echo This removes CCTV Tiler and its shortcuts.
echo Settings in "%%APPDATA%%\CCTV-Tiler" are kept.
set /p "ANSWER=Uninstall CCTV Tiler? [y/N] "
if /i not "%ANSWER%"=="y" (
    echo Cancelled.
    exit /b 0
)

taskkill /im CctvTiler.exe /f >nul 2>&1

powershell -NoProfile -ExecutionPolicy Bypass -Command "$sh=New-Object -ComObject WScript.Shell; foreach($dir in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Startup'))){ if($dir){ $lnk=Join-Path $dir 'CCTV Tiler.lnk'; if(Test-Path -LiteralPath $lnk){ Remove-Item -LiteralPath $lnk -Force } } }"

if exist "%TARGET%" rmdir /s /q "%TARGET%"

echo Uninstalled. Settings kept in "%APPDATA%\CCTV-Tiler".
exit /b 0
