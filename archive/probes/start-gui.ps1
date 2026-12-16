$dir='F:\vibe-coding\legion-zone-re'
$receipt=Join-Path $dir 'gui-launch.txt'
try {
 $p=Start-Process -FilePath (Join-Path $dir 'LegionModeGui.exe') -Verb RunAs -PassThru -ErrorAction Stop
 Set-Content -Path $receipt -Value ('pid=' + $p.Id + ' started=' + (Get-Date -Format o)) -Encoding ASCII
 if($p.WaitForExit(90000)){ Add-Content -Path $receipt -Value ('exited=True exitCode=' + $p.ExitCode) -Encoding ASCII } else { Add-Content -Path $receipt -Value 'exited=False still-running' -Encoding ASCII }
} catch { Add-Content -Path $receipt -Value ('launch-error=' + $_.Exception.Message) -Encoding ASCII }