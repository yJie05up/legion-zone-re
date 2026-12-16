Add-Type -AssemblyName System.Management
foreach($suffix in @("","=@")){try{$path="root\wmi:LENOVO_GAMEZONE_DATA$suffix"; $o=New-Object System.Management.ManagementObject($path); Write-Output ("OPEN "+$path+" -> "+$o.Path.Path+" Data="+$o["Data"])}catch{$e=$_.Exception; while($e.InnerException){$e=$e.InnerException}; Write-Output ("OPEN "+$path+" ERR "+$e.HResult+" "+$e.Message.Split("`n")[0])}}
$s=Get-CimInstance -ClassName Win32_ComputerSystem | Select-Object -ExpandProperty Name; Write-Output ("HOST="+$s+" USER="+[Environment]::UserName+" DOMAIN="+[Environment]::UserDomainName)
Get-PrincipalGroup -ErrorAction SilentlyContinue | Out-Null
$p=whoami /user /fo csv | ConvertFrom-Csv | Select-Object -First 1; $p | Format-List | Out-String | Write-Output