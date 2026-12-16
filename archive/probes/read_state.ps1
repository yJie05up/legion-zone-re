$ErrorActionPreference="Continue"
Write-Output ("PS="+$PSVersionTable.PSVersion+" 64BIT="+[Environment]::Is64BitProcess)
$cs=Get-CimInstance Win32_ComputerSystem; $b=Get-CimInstance Win32_Battery | Select-Object -First 1
Write-Output ("DEVICE="+$cs.Manufacturer+" | "+$cs.Model+" BATTERY="+($b.BatteryStatus)+" ESTCHARGE="+($b.EstimatedChargeRemaining))
$ns="root/wmi"
$objs=@(Get-CimInstance -Namespace $ns -ClassName LENOVO_GAMEZONE_DATA -ErrorAction Stop)
Write-Output ("INSTANCES="+$objs.Count)
foreach($o in $objs){
 foreach($name in @("GetThermalMode","GetSmartFanMode","GetPowerChargeMode","GetSupportThermalMode","GetFanStopFunctionStatus","GetODStatus","GetGSyncStatus")){
  try{$r=Invoke-CimMethod -InputObject $o -MethodName $name -ErrorAction Stop; $d=$r.Data; if($null -eq $d){$props=($r.PSObject.Properties | ForEach-Object { $_.Name+"="+$_.Value }) -join ","; Write-Output ($name+" => "+$props)}else{Write-Output ($name+" => "+$d+" (0x"+([uint32]$d).ToString("X8")+")")}}catch{Write-Output ($name+" ERR "+$_.Exception.Message)}
 }
}