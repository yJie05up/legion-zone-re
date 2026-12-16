param([Parameter(Mandatory=$true)][string]$Mode,[string]$Tag=$Mode,[int]$WaitMs=20000)
$dir='F:\vibe-coding\legion-zone-re'
$out=Join-Path $dir ('run-'+$Tag+'.txt')
$receipt=Join-Path $dir ('launch-'+$Tag+'.txt')
Remove-Item $out -ErrorAction SilentlyContinue
try {
 $p=Start-Process -FilePath (Join-Path $dir 'LegionMode.exe') -ArgumentList @($Mode,'--log',$out) -Verb RunAs -PassThru -WindowStyle Hidden -ErrorAction Stop
 Set-Content -Path $receipt -Value ('pid=' + $p.Id + ' started=' + (Get-Date -Format o)) -Encoding ASCII
 if($p.WaitForExit($WaitMs)){ Add-Content -Path $receipt -Value ('exited=True exitCode=' + $p.ExitCode) -Encoding ASCII } else { Add-Content -Path $receipt -Value 'exited=False still-running' -Encoding ASCII }
} catch {
 Add-Content -Path $receipt -Value ('launch-error=' + $_.Exception.Message) -Encoding ASCII
}