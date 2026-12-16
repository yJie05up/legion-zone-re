$ErrorActionPreference="SilentlyContinue"
Write-Output "--- PIPES ---"
[IO.Directory]::GetFiles("\\.\pipe\") | Where-Object {$_ -match "[Ll]egion|[Ll][Zz]|pwmi|WS[A-Z]|Lenovo|Thermal|IPC"} | Sort-Object | ForEach-Object {$_}
Write-Output "--- TCP ---"
Get-NetTCPConnection -State Listen | Where-Object {$_.OwningProcess -eq 6448 -or $_.LocalPort -gt 1024} | Select-Object LocalAddress,LocalPort,OwningProcess | Sort-Object LocalPort | Format-Table -AutoSize | Out-String | Write-Output
Write-Output "--- CHILDREN/HANDS ---"
Get-CimInstance Win32_Process -Filter "ParentProcessId=6448" | Select-Object ProcessId,Name,ExecutablePath | Format-Table -AutoSize | Out-String | Write-Output
Get-CimInstance Win32_Process -Filter "ProcessId=6448" | Select-Object ProcessId,ParentProcessId,ExecutablePath,CommandLine | Format-List | Out-String | Write-Output