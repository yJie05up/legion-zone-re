param([Parameter(Mandatory=$true)][string]$Mode,[string]$Tag=$Mode)
$dir='F:\vibe-coding\legion-zone-re'
$out=Join-Path $dir ('run-'+$Tag+'.txt')
$err=Join-Path $dir ('run-'+$Tag+'.err')
Remove-Item $out,$err -ErrorAction SilentlyContinue
$p=Start-Process -FilePath (Join-Path $dir 'LegionMode.exe') -ArgumentList @($Mode,'--log',$out) -Verb RunAs -PassThru -WindowStyle Hidden -Wait
Write-Output ('EXIT=' + $p.ExitCode)
if(Test-Path $out){Get-Content $out -Encoding UTF8}
if(Test-Path $err){Get-Content $err -Encoding UTF8}