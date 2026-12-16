$ErrorActionPreference="Stop"
$out="F:\vibe-coding\legion-zone-re\launch_result.txt"
try {
  $p=Start-Process -FilePath "F:\vibe-coding\legion-zone-re\read_once.exe" -Verb RunAs -PassThru
  ("started pid="+$p.Id+" hasExited="+$p.HasExited) | Set-Content -Encoding UTF8 $out
  if($p.WaitForExit(8000)){ ("exit="+$p.ExitCode) | Add-Content -Encoding UTF8 $out } else { "still-runnning" | Add-Content -Encoding UTF8 $out }
} catch { ("ERROR "+$_.Exception.GetType().FullName+" "+$_.Exception.Message+" HResult="+$_.Exception.HResult) | Set-Content -Encoding UTF8 $out }