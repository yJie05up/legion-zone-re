$ErrorActionPreference="Stop"
$out="F:\vibe-coding\legion-zone-re\elev_probe_launch.txt"
try {
 $p=Start-Process -FilePath "powershell.exe" -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File F:\vibe-coding\legion-zone-re\elev_probe.ps1" -Verb RunAs -PassThru -WindowStyle Hidden
 ("started pid="+$p.Id) | Set-Content -Encoding UTF8 $out
 if($p.WaitForExit(25000)){ ("exit="+$p.ExitCode) | Add-Content -Encoding UTF8 $out } else { "still-running" | Add-Content -Encoding UTF8 $out }
} catch { ("ERROR "+$_.Exception.Message) | Set-Content -Encoding UTF8 $out }