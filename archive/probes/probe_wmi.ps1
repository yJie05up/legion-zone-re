$ErrorActionPreference="Continue"
foreach($ns in @("root/wmi","root/cimv2","root/Lenovo","root/LenovoWMI")){
 Write-Output "--- NS $ns ---"
 try { $cs=Get-CimClass -Namespace $ns -ErrorAction Stop | Where-Object { $_.CimClassName -match "LENOVO|GAMEZONE|POWER|LEGION" } | Select-Object -ExpandProperty CimClassName; $cs | Sort-Object | Select-Object -First 80 } catch { Write-Output "ERR: $($_.Exception.Message)" }
}
Write-Output "--- CLASS DETAIL ---"
foreach($ns in @("root/wmi","root/cimv2")){ try { $c=Get-CimClass -Namespace $ns -ClassName LENOVO_GAMEZONE_DATA -ErrorAction Stop; Write-Output "$ns $($c.CimClassName)"; foreach($m in $c.CimClassMethods){ Write-Output ("METHOD "+$m.Name+" return="+$m.ReturnType); foreach($p in $m.Parameters){ Write-Output ("  PARAM "+$p.Name+" type="+$p.CimType+" qualifiers="+($p.Qualifiers.Name -join ",")) } } } catch { Write-Output "$ns no class: $($_.Exception.Message)" } }