@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
pushd "%ROOT%" || exit /b 1

set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "WPF_DIR=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
set "FX_DIR=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
set "MI_DLL=C:\Windows\Microsoft.NET\assembly\GAC_MSIL\Microsoft.Management.Infrastructure\v4.0_1.0.0.0__31bf3856ad364e35\Microsoft.Management.Infrastructure.dll"

"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 ^
  /r:System.Management.dll ^
  /r:"%MI_DLL%" ^
  /out:LegionMode.exe ^
  src\NativeInterop.cs src\LegionCore.cs src\LegionHardware.cs src\LegionSettings.cs src\LegionModeCli.cs
if errorlevel 1 (
  popd
  exit /b 1
)

set "ICON_OPT="
if exist "%ROOT%\assets\legion-mode.ico" set "ICON_OPT=/win32icon:assets\legion-mode.ico"

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /win32manifest:LegionModeGui.manifest %ICON_OPT% ^
  /r:"%WPF_DIR%\PresentationCore.dll" ^
  /r:"%WPF_DIR%\PresentationFramework.dll" ^
  /r:"%WPF_DIR%\WindowsBase.dll" ^
  /r:"%FX_DIR%\System.Xaml.dll" ^
  /r:System.Management.dll ^
  /r:"%MI_DLL%" ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  /out:LegionModeGui.exe ^
  src\NativeInterop.cs src\LegionCore.cs src\LegionHardware.cs src\LegionSettings.cs ^
  src\ThemeEngine.cs src\VectorIcons.cs src\AppIconFactory.cs src\MainWindow.cs src\OsdWindow.cs src\TrayController.cs src\Program.cs
set "ERR=%errorlevel%"
popd
exit /b %ERR%
