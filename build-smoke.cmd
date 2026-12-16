@echo off
cd /d F:\vibe-coding\legion-zone-re
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /define:GUI_SMOKE /win32manifest:LegionModeGui.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /out:LegionModeGuiSmoke.exe LegionModeGui.cs
exit /b %errorlevel%
