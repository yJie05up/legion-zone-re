$ErrorActionPreference="Stop"
$c=Get-CimClass -Namespace root/wmi -ClassName LENOVO_GAMEZONE_DATA
Write-Output "CLASS QUALS"
foreach($q in $c.CimClassQualifiers){ Write-Output ("  "+$q.Name+" = "+$q.Value) }
foreach($m in $c.CimClassMethods){
  if($m.Name -in @("GetThermalMode","GetSmartFanMode","GetPowerChargeMode","SetSmartFanMode","GetSmartFanSetting","GetIntelligentSubMode","SetIntelligentSubMode")){
    Write-Output ("METHOD "+$m.Name+" return="+$m.ReturnType+" q="+($m.Qualifiers.Name -join ","))
    foreach($p in $m.Parameters){ Write-Output ("  PARAM "+$p.Name+" type="+$p.CimType+" flavor="+$p.Flags+" q="+($p.Qualifiers.Name -join ",")) }
  }
}