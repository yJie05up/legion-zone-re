$ErrorActionPreference="Continue"
$log="F:\vibe-coding\legion-zone-re\elev_probe.txt"
$lines=New-Object System.Collections.ArrayList
[void]$lines.Add("time="+(Get-Date).ToString("o"))
[void]$lines.Add("whoami="+(whoami))
try {
 $x=Get-CimInstance -Namespace root/wmi -ClassName LENOVO_GAMEZONE_DATA -ErrorAction Stop
 [void]$lines.Add("INSTANCE OK")
 foreach($p in $x.CimInstanceProperties){ [void]$lines.Add("  prop "+$p.Name+" = "+$p.Value) }
 foreach($m in @("GetThermalMode","GetSmartFanMode","GetPowerChargeMode","GetSmartFanSetting","GetIntelligentSubMode")){
   try { $r=Invoke-CimMethod -InputObject $x -MethodName $m -ErrorAction Stop; [void]$lines.Add($m+" => ret="+$r.ReturnValue+" Data="+$r.Data) } catch { [void]$lines.Add($m+" ERR "+$_.Exception.Message+" HResult="+$_.Exception.HResult) }
 }
 try { $r=Invoke-CimMethod -InputObject $x -MethodName GetThermalMode -Arguments @{Data=[uint32]0} -ErrorAction Stop; [void]$lines.Add("GetThermalMode with Data arg => ret="+$r.ReturnValue+" Data="+$r.Data) } catch { [void]$lines.Add("GetThermalMode with Data arg ERR "+$_.Exception.Message+" HResult="+$_.Exception.HResult) }
} catch { [void]$lines.Add("INSTANCE ERR "+$_.Exception.Message+" HResult="+$_.Exception.HResult) }
try {
 $c=Get-CimClass -Namespace root/wmi -ClassName LENOVO_GAMEZONE_DATA
 try { $r=Invoke-CimMethod -InputObject $c -MethodName GetThermalMode -ErrorAction Stop; [void]$lines.Add("class invoke => ret="+$r.ReturnValue+" Data="+$r.Data) } catch { [void]$lines.Add("class invoke ERR "+$_.Exception.Message+" HResult="+$_.Exception.HResult) }
} catch { [void]$lines.Add("class ERR "+$_.Exception.Message) }
[IO.File]::WriteAllLines($log,$lines,[Text.Encoding]::UTF8)