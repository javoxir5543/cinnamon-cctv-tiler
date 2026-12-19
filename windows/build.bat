@echo off
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo ERROR: .NET Framework 4.x compiler ^(csc.exe^) was not found.
    echo Install .NET Framework 4.0 or newer. Windows 7 needs it separately;
    echo Windows 8, 8.1, 10 and 11 include .NET Framework 4.x by default.
    exit /b 1
)

if not exist "dist" mkdir "dist"

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /debug- ^
  /out:"dist\CctvTiler.exe" ^
  /win32icon:"cctv-tiler.ico" ^
  /win32manifest:"app.manifest" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /resource:..\po\uz.po,cctv-tiler.uz.po ^
  /resource:..\po\ru.po,cctv-tiler.ru.po ^
  /resource:cctv-tiler.ico,cctv-tiler.ico ^
  Program.cs TilerCore.cs Localization.cs Win32.cs PreviewManager.cs TilingEngine.cs Ui.cs NewPresetDialog.cs MainForm.cs

if errorlevel 1 (
    echo Build failed.
    exit /b 1
)

echo Built "%CD%\dist\CctvTiler.exe"
exit /b 0
