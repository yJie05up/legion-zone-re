$ErrorActionPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'
Write-Output '=== APPX ==='
Get-AppxPackage -Name '*Legion*' | Select-Object Name,PackageFullName,Version,InstallLocation | ConvertTo-Json -Depth 3
Get-AppxPackage -Name '*Lenovo*' | Select-Object Name,PackageFullName,Version,InstallLocation | ConvertTo-Json -Depth 3
Write-Output '=== UNINSTALL ==='
$paths = @('HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*','HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*')
Get-ItemProperty $paths | Where-Object { $_.DisplayName -match 'Legion|Lenovo|Vantage' } | Select-Object DisplayName,DisplayVersion,InstallLocation,UninstallString | ConvertTo-Json -Depth 3
Write-Output '=== SERVICES ==='
Get-Service | Where-Object { $_.Name -match 'Legion|Lenovo|Vantage' -or $_.DisplayName -match 'Legion|Lenovo|Vantage' } | Select-Object Status,Name,DisplayName | ConvertTo-Json -Depth 3
Write-Output '=== PROCESSES ==='
Get-CimInstance Win32_Process | Where-Object { $_.Name -match 'Legion|Lenovo|Vantage' -or $_.ExecutablePath -match 'Legion|Lenovo|Vantage' } | Select-Object ProcessId,Name,ExecutablePath,CommandLine | ConvertTo-Json -Depth 3
Write-Output '=== SYSTEM ==='
Get-CimInstance Win32_ComputerSystem | Select-Object Manufacturer,Model | ConvertTo-Json -Depth 2
Get-CimInstance Win32_BIOS | Select-Object SMBIOSBIOSVersion,ReleaseDate | ConvertTo-Json -Depth 2
Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion | ConvertTo-Json -Depth 2
Write-Output '=== END ==='