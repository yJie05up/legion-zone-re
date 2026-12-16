$ErrorActionPreference='SilentlyContinue'
$ProgressPreference='SilentlyContinue'
Write-Output '=== LZ PROCESSES ==='
Get-CimInstance Win32_Process | Where-Object { $_.Name -match 'Legion|LZ' -or $_.ExecutablePath -like '*\Lenovo\LegionZone\*' } | Select-Object ProcessId,Name,ExecutablePath | ConvertTo-Json -Depth 3
Write-Output '=== SERVICES ==='
Get-CimInstance Win32_Service | Where-Object { $_.PathName -match 'Lenovo|Legion|Vantage' -or $_.Name -match 'Legion|Lenovo|Vantage' } | Select-Object State,Name,DisplayName,StartMode,StartName,PathName | ConvertTo-Json -Depth 3
Write-Output '=== TOP LEVEL ==='
Get-ChildItem -LiteralPath 'C:\Program Files (x86)\Lenovo\LegionZone' -Force | Select-Object Mode,Length,Name,FullName | ConvertTo-Json -Depth 3
Write-Output '=== VERSION DIR ==='
Get-ChildItem -LiteralPath 'C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033' -Force | Select-Object Mode,Length,Name | ConvertTo-Json -Depth 3
Write-Output '=== COUNTS ==='
Get-ChildItem -LiteralPath 'C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033' -Recurse -File -Force | Group-Object Extension | Sort-Object Count -Descending | Select-Object -First 15 Name,Count | ConvertTo-Json -Depth 2
Write-Output '=== BIG FILES ==='
Get-ChildItem -LiteralPath 'C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033' -Recurse -File -Force | Sort-Object Length -Descending | Select-Object -First 30 @{N='MB';E={[math]::Round($_.Length/1MB,2)}},FullName | ConvertTo-Json -Depth 2
Write-Output '=== END ==='