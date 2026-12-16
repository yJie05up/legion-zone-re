$ErrorActionPreference="Continue"
whoami /groups | findstr /i "S-1-16-8192 S-1-16-12288 S-1-5-32-544"
whoami /priv | findstr /i "SeDebug SeLoadDriver SeTakeOwnership"
Write-Output "--- WMI script API ---"
try{$w=New-Object -ComObject WbemScripting.SWbemLocator; $s=$w.ConnectServer(".", "root\wmi"); $c=$s.Get("LENOVO_GAMEZONE_DATA"); Write-Output ("got "+$c.Path_.Path); $m=$c.Methods_.Item("GetThermalMode"); $p=$m.InParameters.SpawnInstance_(); $out=$c.ExecMethod_("GetThermalMode",$p); Write-Output ("ret="+$out.ReturnValue+" Data="+$out.Data+" Err="+$out.Data)}catch{Write-Output ("ERR "+$_.Exception.HResult+" "+$_.Exception.Message)}
Write-Output "--- manifest ---"
$xp=[xml](Get-Content -Raw "C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033\Legionzone.exe.manifest" -ErrorAction SilentlyContinue); if($xp){$xp.assembly.trustInfo.security.requestedExecutionLevel | Format-List | Out-String | Write-Output} else {Write-Output "manifest no separate"}