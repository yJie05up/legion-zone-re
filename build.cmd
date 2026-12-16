@echo off
cd /d F:\vibe-coding\legion-zone-re
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
%CSC% /nologo /target:exe /platform:x64 /optimize+ /out:LegionMode.exe LegionMode.cs || exit /b 1
%CSC% /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32manifest:LegionModeGui.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /out:LegionModeGui.exe LegionModeGui.cs || exit /b 1