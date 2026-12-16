param([string]$Tag='smoke1',[int]$WaitMs=30000)
$dir='F:\vibe-coding\legion-zone-re'
$out=Join-Path $dir ('gui-smoke-'+$Tag+'.txt')
$receipt=Join-Path $dir ('gui-smoke-launch-'+$Tag+'.txt')
Remove-Item $out -ErrorAction SilentlyContinue
Remove-Item $receipt -ErrorAction SilentlyContinue
try {
 $p=Start-Process -FilePath (Join-Path $dir 'LegionModeGuiSmoke.exe') -ArgumentList @('--smoke-log',$out) -Verb RunAs -PassThru -ErrorAction Stop
 Set-Content -Path $receipt -Value ('pid=' + $p.Id + ' started=' + (Get-Date -Format o)) -Encoding ASCII
 if($p.WaitForExit($WaitMs)){ Add-Content -Path $receipt -Value ('exited=True exitCode=' + $p.ExitCode) -Encoding ASCII } else { Add-Content -Path $receipt -Value 'exited=False still-running' -Encoding ASCII }
} catch {
 Add-Content -Path $receipt -Value ('launch-error=' + $_.Exception.Message) -Encoding ASCII
} 